// Ogień z km .50 (od stanowisk burtowych): serie, smugi w świecie, płomień wylotowy, łuski w kadłubie,
// rozbryzgi na wodzie i iskry na okręcie, dźwięk i odrzut. Każdy komputer rysuje wszystkie serie u siebie:
// strzelec liczy swój km (Sim/Km.cs) i wysyła tylko początek/koniec ognia i stan skrzynki (Siec.Ogien);
// kąty lufy u innych wynikają z pozy strzelca (Gra.AktualizujBron), więc smugi lecą tam samo.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Audio;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Strzelanie : Node3D
{
    /// <summary>Km obsługiwane strzelaniem (klucze jak w Gra.Granice): burtowe pojedyncze, wieżyczki Martin 250 podwójne.</summary>
    public static readonly string[] Bronie = { "WAIST_L", "WAIST_P", "BOW", "DORSAL", "TAIL" };
    public const float DlLufy = 1.01f;        // m od osi obrotu (łoże) do wylotu lufy (KM_BURTOWY.glb)
    public const float DlLufyWiezy = 1.07f, RozstawLuf = 0.22f;   // wieżyczka: wyloty ±0,22 m od osi (KM_M2.glb)
    public static bool Wieza(string k) => !k.StartsWith("WAIST");
    const int MaxPociskow = 600;

    public sealed class Stanowisko
    {
        public string Klucz = "";
        public Vector3 Os;                     // oś obrotu w układzie modelu
        public float Az, El;                   // bieżące kąty lufy (Gra.AktualizujBron)
        public bool Gotowa;                    // właz otwarty, lufa na miejscu
        public bool Przerywacz;                // wieżyczka: lufa w stronę własnego płatowca — ogień wstrzymany
        public bool Wieza;
        public int Lufa;                       // wieżyczka: na przemian lewa/prawa
        public Km Km = new();
        public bool Spust;                     // ogień (lokalny strzelec albo zdarzenie z sieci)
        public bool Moja;                      // ten komputer jest strzelcem tego km
        public double Ulamek;                  // zdalne serie: akumulator kadencji
        public int Nr;                         // zdalne serie: numer naboju (smugi)
        public double Blysk;                   // czas od ostatniego strzału (płomień)
        public Vector2 Drzenie;                // drżenie łoża po ostatnim strzale (rad: azymut, elewacja), tylko obraz
        public Slad Dym = null!;               // dym prochowy z luf, zostaje w powietrzu
        public OmniLight3D Swiatlo = null!;
        public readonly BlyskLufy[] Blyski = new BlyskLufy[2];   // na każdą lufę
        public CpuParticles3D Luski = null!;
        public AudioStreamPlayer3D Huk = null!;
        public AudioStreamPlayer3D Huk2 = null!, Ogon = null!;   // druga lufa wieżyczki; wybrzmienie po serii
        public bool Strzelal;
        public bool Bot;                       // host: km obsługuje bot (Gra/Boty.cs), nie mysz gracza
    }

    // Prawdziwe strzały AN/M2 (nagranie qubodup, freesound 183656, CC0 — pocięte w projekcie B-17, assets/audio/m2/CREDITS.md):
    // od 2026-12-22 tylko jako warstwa trzasku, reszta strzału to synteza (tools/audio/m2_50.py, CREDITS.md). turret = we własnej wieżyczce,
    // ext_near = przy km burtowym (otwarty właz), cab_near = cudza wieżyczka przez kadłub (stłumione, ciszej), ext_far = z daleka; *_tail = wybrzmienie
    AudioStream[] m2Wieza = Array.Empty<AudioStream>(), m2Blisko = Array.Empty<AudioStream>(), m2Kadlub = Array.Empty<AudioStream>(), m2Daleko = Array.Empty<AudioStream>();
    AudioStream[] ogonBlisko = Array.Empty<AudioStream>(), ogonKadlub = Array.Empty<AudioStream>(), ogonDaleko = Array.Empty<AudioStream>();
    /// <summary>Wzmocnienie nagrań .50 (dB). Nagrania są ciche: seria ok. −25 dBFS RMS, szczyt −14; dwa silniki w przelocie
    /// w kabinie ok. −14 dBFS RMS. Przy +13 seria własnej wieżyczki ma ok. −9, burtowy −13. Policzone z plików, nieodsłuchane.</summary>
    const float WzmHuku = 13;

    static AudioStream[] WczytajM2(string nazwa, int ile)
    {
        var l = new List<AudioStream>();
        for (int i = 0; i < ile; i++)
        {
            var sc = $"res://assets/audio/m2/m2_{nazwa}_{i}.ogg";
            if (ResourceLoader.Exists(sc) && GD.Load<AudioStream>(sc) is AudioStream a) l.Add(a);
        }
        return l.ToArray();
    }

    public readonly Dictionary<string, Stanowisko> St = new();
    readonly List<Pocisk> pociski = new();
    MultiMeshInstance3D smugi = null!;
    ShaderMaterial matSmugi = null!;
    // Smugacz (przebudowa 2026-12-22): mały czerwono-pomarańczowy punkt z krótkim, gasnącym ogonem. Lecący od oka albo w oko
    // (tak strzelec widzi własne smugi) jest okrągłym punktem — wcześniej był wtedy przygaszany do 15 % i z miejsca strzelca
    // smug nie było widać wcale. Mieszany z tłem, nie tylko dodawany: na jasnym niebie widać pomarańcz, a nie nic.
    public const string ShaderSmugi = @"shader_type spatial;
render_mode unshaded, blend_premul_alpha, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform float jasnosc = 0.9;
uniform float krycie = 0.8;
varying float kula;
varying float pal;
void vertex() {
    vec3 srodek = MODEL_MATRIX[3].xyz;
    vec3 os = MODEL_MATRIX[2].xyz;                                    // długość smugi, w stronę lotu
    float szer = length(MODEL_MATRIX[0].xyz);
    vec3 d = normalize(srodek - INV_VIEW_MATRIX[3].xyz);
    vec3 bok = cross(normalize(os), d);
    bok = length(bok) > 1e-4 ? normalize(bok) : INV_VIEW_MATRIX[0].xyz;
    vec3 gora = cross(d, bok);                                        // rzut kierunku lotu na ekran
    kula = szer / (szer + length(os - d * dot(os, d)));               // 1 = od czoła albo od tyłu
    pal = INSTANCE_CUSTOM.x;
    vec3 w = srodek + os * (UV.y - 0.5) + gora * szer * (UV.y - 0.5) + bok * szer * (UV.x - 0.5);
    POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(w, 1.0);
}
void fragment() {
    vec2 q = UV * 2.0 - 1.0;
    float ogon = exp(-q.x * q.x * 5.0) * pow(smoothstep(0.0, 0.9, UV.y), 2.0) * (1.0 - smoothstep(0.92, 1.0, UV.y));
    float punkt = exp(-dot(q, q) * 5.0);
    float a = mix(ogon, punkt, smoothstep(0.3, 0.8, kula)) * (1.0 - smoothstep(0.85, 1.0, abs(q.x))) * pal;
    vec3 c = mix(vec3(1.0, 0.13, 0.02), vec3(1.0, 0.42, 0.14), a * a);
    ALBEDO = c * a * jasnosc;
    ALPHA = a * krycie;
}";
    Node3D wnetrze = null!;
    ShaderMaterial matPyl = null!; Gradient grPyl = null!, grRdza = null!;
    AudioStreamWav strzal = null!, strzalOdl = null!;
    readonly Random los = new(5);

    /// <summary>Czy odcinek lotu pocisku trafia samolot (Emily albo nas); true = pocisk znika z iskrami. Szkody liczy tylko host.</summary>
    public Func<W3, W3, int, bool>? Trafienie;
    /// <summary>Ustawia Trafienie: dokładne miejsce na poszyciu. Podkrok lotu ma do 8 m, więc bez tego iskry i dym pojawiały się wewnątrz albo za samolotem.</summary>
    public W3? MiejsceTrafienia;
    /// <summary>Razem z nim: prędkość trafionego Zero (odpryski lecą dalej razem z nim).</summary>
    public W3 PredkoscTrafionego;
    /// <summary>Iskry, blaszki i krople w świecie oraz słupy wody.</summary>
    public readonly Odpryski Odpryski = new() { Name = "Odpryski" };
    public readonly Pluski Pluski = new() { Name = "Pluski" };
    /// <summary>Pocisk myśliwca trafił nasz samolot (miejsce i prędkość pocisku w świecie, rodzaj broni, początek układu) — dźwięk i odłamki.</summary>
    public event Action<W3, W3, byte, W3>? TrafilNas;
    /// <summary>Nasz pocisk trafił (miejsce i początek układu; true = okręt, false = Zero) — dźwięk po czasie lotu dźwięku.</summary>
    public event Action<W3, W3, bool>? TrafilismyWroga;
    /// <summary>Wszyscy: czy w tym miejscu stoi okręt (iskry zamiast rozbryzgu).</summary>
    public Func<W3, bool>? JestOkret;
    /// <summary>Nasz pocisk uderzył w okręt (host: przygniata obsługę dział, Systemy.OstrzalOkretu).</summary>
    public event Action<W3>? OkretOstrzelany;
    /// <summary>Lokalny strzelec oddał strzał (odrzut kamery).</summary>
    public event Action<bool>? Odrzut;   // true = wieżyczka

    public void Zbuduj(Node3D wnetrzeModelu, Geometria geo)
    {
        wnetrze = wnetrzeModelu;
        Czastki.Kotwica!.AddChild(Odpryski); Czastki.Kotwica.AddChild(Pluski);
        strzal = Strumien(Synteza.Strzal());
        strzalOdl = Strumien(Synteza.Strzal(22, true));
        m2Wieza = WczytajM2("turret", 12); m2Blisko = WczytajM2("ext_near", 12); m2Kadlub = WczytajM2("cab_near", 12); m2Daleko = WczytajM2("ext_far", 12);
        ogonBlisko = WczytajM2("ext_near_tail", 3); ogonKadlub = WczytajM2("cab_near_tail", 3); ogonDaleko = WczytajM2("ext_far_tail", 3);
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, InstanceCount = MaxPociskow, VisibleInstanceCount = 0 };
        // smuga: płaski pasek wzdłuż lotu, obracany wokół własnej osi przodem do kamery, miękki na brzegach i końcach,
        // świeci addytywnie. Do 2026-12-15 był to prostopadłościan 9 cm — z boku i z przodu wyglądał jak lecący kwadrat.
        matSmugi = new ShaderMaterial { Shader = new Shader { Code = ShaderSmugi } };
        mm.Mesh = new PlaneMesh { Size = new Vector2(1, 1), Material = matSmugi };
        smugi = new MultiMeshInstance3D { Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 16000 };
        AddChild(smugi);
        matPyl = Czastki.MatDym();
        grPyl = Czastki.Grad((0, new Color(0.6f, 0.58f, 0.55f, 0.5f)), (1, new Color(0.7f, 0.7f, 0.7f, 0)));
        grRdza = Czastki.Grad((0, new Color(0.36f, 0.31f, 0.27f, 0.45f)), (1, new Color(0.45f, 0.42f, 0.4f, 0)));
        var grProch = Czastki.Grad((0, new Color(0.78f, 0.77f, 0.75f, 0)), (0.06f, new Color(0.78f, 0.77f, 0.75f, 0.26f)), (0.4f, new Color(0.82f, 0.82f, 0.82f, 0.15f)), (1, new Color(0.85f, 0.85f, 0.85f, 0)));
        for (int t = 0; t < trafienia.Length; t++) trafienia[t] = new BlyskLufy(Czastki.Kotwica!, 0, 0.9f, 0.05, 0.005f);   // rozmiar, 0,05 s i 5 mrad z daleka: zgadnięte, żeby strzelec widział, że trafia
        for (int t = 0; t < trafieniaStal.Length; t++) trafieniaStal[t] = new BlyskLufy(Czastki.Kotwica!, 0, 0.45f, 0.03, 0.003f);   // o stal: mniejszy i krótszy niż w Zero (zgadnięte)
        var matLuski = new StandardMaterial3D { AlbedoColor = new Color(0.78f, 0.6f, 0.25f), Metallic = 0.8f, Roughness = 0.35f };
        int i = 0;
        foreach (var k in Bronie)
        {
            if (!geo.Bron.TryGetValue($"WIEZ_{k}_EL", out var p)) continue;
            bool wieza = Wieza(k);
            var s = new Stanowisko { Klucz = k, Os = new Vector3((float)p[0], (float)p[1], (float)p[2]), Km = wieza ? Km.Wiezyczka(11 + i++) : new Km(11 + i++), Wieza = wieza };
            s.Swiatlo = new OmniLight3D { LightColor = new Color(1f, 0.7f, 0.35f), LightEnergy = 0, OmniRange = 4.5f, OmniAttenuation = 1.5f, LightSpecular = 0.15f, LightVolumetricFogEnergy = 0, ShadowEnabled = false };
            for (int l = 0; l < 2; l++) s.Blyski[l] = new BlyskLufy(wnetrze, 0.7f, 0.34f);   // .50: ok. 0,7 m (zgadnięte)
            s.Luski = new CpuParticles3D
            {
                Emitting = false, Amount = 9, Lifetime = 0.7, LocalCoords = true, OneShot = false,
                Mesh = new CylinderMesh { TopRadius = 0.0065f, BottomRadius = 0.0065f, Height = 0.099f, RadialSegments = 5, Rings = 1, Material = matLuski },
                Direction = new Vector3(0, -1, 0), Spread = 25, InitialVelocityMin = 1.2f, InitialVelocityMax = 2f,
                Gravity = new Vector3(0, -9.8f, 0), AngularVelocityMin = -720, AngularVelocityMax = 720,
            };
            // dym prochowy: jasny, rzadki kłąb przy wylotach, zostaje w powietrzu za samolotem (gęstość i czas zgadnięte)
            var dym = new CpuParticles3D
            {
                Emitting = false, Amount = 140, Lifetime = 0.9, Spread = 14, InitialVelocityMin = 5, InitialVelocityMax = 14, DampingMin = 10, DampingMax = 18,
                Mesh = new QuadMesh { Size = new Vector2(1.5f, 1.5f), Material = matPyl }, Gravity = new Vector3(0, 0.3f, 0),
                ScaleAmountMin = 0.6f, ScaleAmountMax = 1.1f, ScaleAmountCurve = Czastki.Rosnie(0.2f), ColorRamp = grProch, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            Czastki.Obrot(dym, 40);
            s.Dym = new Slad(dym, true);
            s.Huk = new AudioStreamPlayer3D { Stream = strzal, Bus = Ustawienia.SzynaEfekty, UnitSize = 8, MaxPolyphony = 10, MaxDistance = 3000, Position = s.Os };
            s.Huk.UnitSize = 10;   // strzał trwa ~0,62 s, więc przy 800/min nakłada się 8–9; mniejsza polifonia ucinałaby wybrzmienia
            s.Huk2 = new AudioStreamPlayer3D { Stream = strzal, Bus = Ustawienia.SzynaEfekty, UnitSize = 10, MaxPolyphony = 10, MaxDistance = 3000, Position = s.Os };
            s.Ogon = new AudioStreamPlayer3D { Bus = Ustawienia.SzynaEfekty, UnitSize = 10, MaxDistance = 3000, Position = s.Os };
            // bez tego Godot ucina wszystko do +3 dB i własny km grał ok. 9 dB ciszej niż silniki w kabinie
            s.Huk.MaxDb = s.Huk2.MaxDb = s.Ogon.MaxDb = WzmHuku;
            wnetrze.AddChild(s.Swiatlo); wnetrze.AddChild(s.Luski); wnetrze.AddChild(s.Huk);
            wnetrze.AddChild(s.Huk2); wnetrze.AddChild(s.Ogon);
            St[k] = s;
        }
    }

    static AudioStreamWav Strumien(float[] s) => new()
    {
        Data = Synteza.Pcm16(s), Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Synteza.Fs, Stereo = false,
        LoopMode = AudioStreamWav.LoopModeEnum.Disabled,
    };

    /// <summary>Kierunek lufy w układzie modelu (az 0 = przód, + w lewo; el + w górę).</summary>
    public static Vector3 Kierunek(float az, float el) => new(-Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), -Mathf.Cos(az) * Mathf.Cos(el));
    /// <summary>Jak wyżej, ale wieżyczka ogonowa liczy az od tyłu (jej 0 = do tyłu).</summary>
    public static Vector3 Kierunek(string k, float az, float el) => k == "TAIL"
        ? new(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el)) : Kierunek(az, el);

    /// <summary>Przerywacz ognia wieżyczki (krzywki ograniczające): czy tor od wylotu trafia własny płatowiec (do 40 m).</summary>
    public static bool WlasnyPlatowiec(Vector3 wylot, Vector3 kier)
    {
        for (float d = 0.3f; d < 40; d += d < 6 ? 0.25f : 0.6f)
        {
            var p = wylot + kier * d;
            if (Systemy.WBryle(new W3(p.X, p.Y, p.Z))) return true;
        }
        return false;
    }

    /// <summary>
    /// Co klatkę: kroki km, nowe pociski z wylotu (świat), lot pocisków, trafienia, efekty.
    /// modelDoSwiata: punkt modelu → świat; obrocDoSwiata: kierunek modelu → świat; vSamolotu: prędkość samolotu (świat).
    /// </summary>
    public void Krok(double dt, Func<Vector3, W3> modelDoSwiata, Func<Vector3, W3> obrocDoSwiata, W3 vSamolotu,
                     W3 poczatek, W3 kamera, double czas, bool zKabiny, bool host)
    {
        foreach (var s in St.Values)
        {
            int n;
            var kier = Kierunek(s.Klucz, s.Az, s.El);
            float dlL = s.Wieza ? DlLufyWiezy : DlLufy;
            var wylot = s.Os + kier * dlL;
            s.Przerywacz = s.Wieza && WlasnyPlatowiec(wylot, kier);
            bool ognia = s.Spust && s.Gotowa && !s.Przerywacz;
            s.Blyski[0].Krok(dt); s.Blyski[1].Krok(dt);
            if (s.Moja) n = s.Km.Krok(dt, ognia);
            else
            {   // seria innego gracza: kadencja z zegara, stan skrzynki przychodzi w zdarzeniach
                n = 0;
                if (ognia && s.Km.Stan == StanKm.Gotowy) { s.Ulamek += dt * Km.Kadencja * s.Km.SprawneLufy; while (s.Ulamek >= 1) { s.Ulamek -= 1; n++; } }
                else s.Ulamek = 0.999;
                s.Km.Krok(dt, false);   // tylko chłodzenie i czynności (wymiana skrzynki widoczna u innych)
            }
            var bok = s.Wieza ? kier.Cross(Vector3.Up).Normalized() * RozstawLuf : Vector3.Zero;
            for (int i = 0; i < n; i++)
            {
                int nr = s.Moja ? s.Km.NrNaboju - (n - 1 - i) : ++s.Nr;
                // rozrzut AN-M2 na łożu ręcznym ok. 3 mil (σ ≈ 1,5 mrad), plus drgania łoża
                var rozrzut = new Vector3((float)Gauss(), (float)Gauss(), (float)Gauss()) * 0.0025f;
                var dSw = obrocDoSwiata((kier + rozrzut).Normalized());
                var wl = wylot;
                if (s.Wieza)
                {
                    s.Lufa = s.Moja && i < s.Km.LufyStrzalow.Count ? s.Km.LufyStrzalow[i] : s.Km.Zaciecia[s.Lufa ^ 1] == Zaciecie.Brak ? s.Lufa ^ 1 : s.Lufa;
                    wl += s.Lufa == 0 ? bok : -bok;
                }
                var p = new Pocisk { P = modelDoSwiata(wl), V = vSamolotu + dSw * Km.V0, Smuga = nr % Km.CoSmuga == 0, Bron = Array.IndexOf(Bronie, s.Klucz) };
                p.Krok(dt * (i + 0.5) / Math.Max(1, n));   // rozłożenie serii w klatce
                if (pociski.Count < MaxPociskow) pociski.Add(p);
                s.Blysk = 0;
                s.Blyski[s.Wieza ? s.Lufa : 0].Strzal(wl, kier);
                // perspektywa: z kabiny własny km i burtowe (otwarty właz) z bliska, cudza wieżyczka przez kadłub; z zewnątrz z daleka
                bool wlasna = s.Moja && !s.Bot;   // km bota u hosta brzmi jak cudzy (host nie siedzi w tej wieżyczce)
                var (zestaw, zapas) = !zKabiny ? (m2Daleko, strzalOdl) : wlasna && s.Wieza && m2Wieza.Length > 0 ? (m2Wieza, strzal) : wlasna || !s.Wieza ? (m2Blisko, strzal) : (m2Kadlub, strzalOdl);
                var huk = s.Wieza && s.Lufa == 1 ? s.Huk2 : s.Huk;
                huk.Stream = zestaw.Length > 0 ? zestaw[los.Next(zestaw.Length)] : zapas;
                huk.Position = wl;
                huk.PitchScale = 0.96f + 0.08f * (float)los.NextDouble();
                huk.VolumeDb = WzmHuku - (s.Wieza && s.Lufa == 1 ? 1.5f : 0);
                huk.Play();
                s.Strzelal = true;
                s.Drzenie = new Vector2((float)Gauss(), (float)Gauss()) * (s.Wieza ? 0.0022f : 0.004f);
                if (wlasna) Odrzut?.Invoke(s.Wieza);
            }
            if (s.Strzelal && !ognia)
            {   // koniec serii: wybrzmienie (echo, pogłos kadłuba)
                s.Strzelal = false;
                var ogony = !zKabiny ? ogonDaleko : s.Moja && !s.Bot || !s.Wieza ? ogonBlisko : ogonKadlub;
                if (ogony.Length > 0) { s.Ogon.Stream = ogony[los.Next(ogony.Length)]; s.Ogon.Position = wylot; s.Ogon.VolumeDb = WzmHuku; s.Ogon.Play(); }
            }
            s.Blysk += dt;
            // światło błysku przed wylotem (lampa bez cieni: przy samej lufie świeciła przez kadłub na wnętrze wieżyczki)
            s.Swiatlo.Position = wylot + kier * 0.6f;
            s.Swiatlo.LightEnergy = s.Blysk < 0.03 ? Mathf.Lerp(3f, 1.5f, SwiatPogody()) : 0;
            bool pali = ognia && s.Km.Stan == StanKm.Gotowy;
            s.Dym.P.Emitting = pali;
            if (pali) s.Dym.Krok(wnetrze, wylot + kier * 0.35f, new Vector3(0.12f, 0.08f, 0.12f), kier); else s.Dym.Przerwij();
            s.Luski.Position = s.Os - kier * 0.25f;
            s.Luski.Emitting = pali && !s.Wieza;   // wieżyczki: łuski do zsypu pod wieżyczką
        }

        // lot pocisków; podkroki, żeby trafić w okręt i wodę (866 m/s = 14 m na klatkę przy 60 fps)
        // dzień: nieprzezroczysty pomarańczowy punkt bez poświaty; noc: świeci (> 1 = lekka poświata). Wartości ze zrzutów.
        float dzien = SwiatPogody();
        matSmugi.SetShaderParameter("jasnosc", Mathf.Lerp(1.7f, 0.95f, dzien));
        matSmugi.SetShaderParameter("krycie", Mathf.Lerp(0.3f, 0.85f, dzien));
        BlyskLufy.UstawPore(dzien);
        foreach (var t in trafienia) t.Krok(dt);
        foreach (var t in trafieniaStal) t.Krok(dt);
        Odpryski.Krok(dt, dzien, SamolotWizual.Wek(vSamolotu));   // kamera zewnętrzna też leci z samolotem
         Pluski.Krok(dt, dzien);
        // najmniejsza szerokość liczona w pikselach ekranu: węższa smuga ginęła między pikselami (świecący środek < 1 piksela)
        var kam = GetViewport().GetCamera3D();
        double katPiksela = 2 * Math.Tan(Mathf.DegToRad(kam?.Fov ?? 60f) / 2) / Math.Max(200f, GetViewport().GetVisibleRect().Size.Y);
        double minKat = Math.Max(0.002, 5.5 * katPiksela);
        var mm = smugi.Multimesh;
        int widoczne = 0;
        for (int i = pociski.Count - 1; i >= 0; i--)
        {
            var p = pociski[i];
            int pod = Math.Max(1, (int)Math.Ceiling(p.V.Dl * dt / 8));
            bool koniec = false;
            for (int k = 0; k < pod && !koniec; k++)
            {
                var a = p.P;
                p.Krok(dt / pod);
                double eta = Ocean.Wysokosc(p.P.X, p.P.Z, czas);
                if (p.P.Y <= eta)
                {
                    var gdzie = new W3(p.P.X, eta, p.P.Z);
                    bool okret = p.Bron < ObronaOkretu.BronOkretu && JestOkret?.Invoke(gdzie) == true;   // pociski okrętu startują w jego obrysie
                    if (okret) TrafOkret(gdzie, p, poczatek); else if (p.Rodzaj != (byte)RodzajBroni.Granat127) Rozbryzg(gdzie, p.V, p.Rodzaj, poczatek);
                    koniec = true;
                    double kat = -p.V.Y / Math.Max(1, p.V.Dl);
                    if (!okret && p.Smuga && !p.Odbity && kat < 0.14 && los.NextDouble() < 0.65)
                    {   // rykoszet: płasko wchodzący pocisk (< ok. 8°) odbija się od wody; tylko smugowe (innych nie widać) i tylko obraz
                        p.Odbity = true; koniec = false; p.P = gdzie + new W3(0, 0.1, 0);
                        p.V = new W3(p.V.X, 0, p.V.Z) * (0.35 + 0.25 * los.NextDouble()) + new W3(Gauss() * 12, Math.Abs(p.V.Y) * (0.5 + los.NextDouble()) + 8, Gauss() * 12);
                    }
                }
                else if (p.Odbity) { }
                else if (p.Bron < ObronaOkretu.BronOkretu && JestOkret?.Invoke(p.P) == true) { TrafOkret(p.P, p, poczatek); koniec = true; }
                else if (Trafienie?.Invoke(a, p.P, p.Bron) == true)
                {
                    var gdzie = MiejsceTrafienia ?? p.P; MiejsceTrafienia = null; koniec = true;
                    if (p.Bron >= 100) TrafilNas?.Invoke(gdzie, p.V, p.Rodzaj, poczatek); else { BlyskTrafienia(gdzie, p.V, PredkoscTrafionego, poczatek); TrafilismyWroga?.Invoke(gdzie, poczatek, false); }
                }
            }
            bool granat = p.Rodzaj == (byte)RodzajBroni.Granat127;   // z okrętu: znika przy rozprysku (UsunGranat), najdłuższy lot ok. 9 s
            double pali = granat ? 10 : Pocisk.SmugaPali;
            if (koniec || p.T > (granat ? 10 : Pocisk.CzasZycia)) { pociski.RemoveAt(i); continue; }
            pociski[i] = p;
            if (p.Smuga && p.T < pali && widoczne < MaxPociskow)
            {   // długość jak w oku (ślad z ok. 8 ms lotu, niezależnie od liczby klatek), nie dłuższa niż droga od lufy
                double dl = Math.Min(Math.Clamp(p.V.Dl * 0.008, 1, 7), Math.Max(0.5, p.T * p.V.Dl));
                var kl = p.V.Norm();
                var srodek = SamolotWizual.Wek(p.P - kl * (dl / 2) - poczatek);
                var z = SamolotWizual.Wek(kl);
                var x = Mathf.Abs(z.Y) < 0.95f ? z.Cross(Vector3.Up).Normalized() : z.Cross(Vector3.Right).Normalized();
                var y = z.Cross(x);
                // cały kwadrat 5,5 piksela, świecący środek ok. 2 pikseli przy każdej rozdzielczości i przybliżeniu; z bliska najmniej 4 cm
                float gr = (float)Math.Max(0.04, (p.P - kamera).Dl * minKat) * (p.Rodzaj == (byte)RodzajBroni.Dzialko25 ? 2.2f : granat ? 1.7f : p.Rodzaj == (byte)RodzajBroni.Km132 ? 1.4f : 1);   // smugacz 25 mm świeci mocniej (krotność zgadnięta)
                mm.SetInstanceTransform(widoczne, new Transform3D(new Basis(x * gr, y * gr, z * (float)dl), srodek));
                // rozpala się na pierwszych ~50 m, dogasa pod koniec
                float pal = Mathf.SmoothStep(0.01f, 0.06f, (float)p.T) * (1 - Mathf.SmoothStep(0.8f, 1f, (float)(p.T / pali))) * (granat ? 0.6f : 1);
                mm.SetInstanceCustomData(widoczne++, new Color(pal, 0, 0, 0));
            }
        }
        mm.VisibleInstanceCount = widoczne;
        Smug = widoczne;
    }

    double Gauss()
    {
        double u = 1 - los.NextDouble(), v = los.NextDouble();
        return Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v);
    }

    int efektow;
    void Rozbryzg(W3 gdzie, W3 v, byte rodzaj, W3 poczatek)
    {
        var p = Czastki.Kotwica!.ToLocal(SamolotWizual.Wek(gdzie - poczatek));
        float h = Pluski.Wysokosc(rodzaj);
        var os = Pluski.Plusk(p, SamolotWizual.Wek(v), h);
        float vs = Mathf.Sqrt(2 * 9.81f * h);
        Odpryski.Snop(Odpryski.Kropla, 7, p, os, 0.35f, vs * 0.5f, vs * 1.25f, Vector3.Zero, 0.4f, 0.6f, 1.3f, 0.02f, 0.05f);
    }

    void TrafOkret(W3 gdzie, in Pocisk p, W3 poczatek)
    {
        Iskry(gdzie, p.V, poczatek);
        if (p.Bron >= 100) return;
        OkretOstrzelany?.Invoke(gdzie); TrafilismyWroga?.Invoke(gdzie, poczatek, true);
    }

    /// <summary>Pocisk w grubej stali okrętu, inaczej niż w duralu Zero: krótki, mały błysk, gęsty snop długo lecących iskier odbitych w stronę
    /// strzelca i w górę, kilka rykoszetów, obłoczek odbitej farby i rdzy. Żadnych strzępów blachy ani dymu zapalającego.</summary>
    void Iskry(W3 gdzie, W3 v, W3 poczatek)
    {
        var p = Czastki.Kotwica!.ToLocal(SamolotWizual.Wek(gdzie - poczatek));
        var k = SamolotWizual.Wek(v.Norm());
        var os = new Vector3(-k.X * 0.4f, Mathf.Abs(k.Y) + 0.5f, -k.Z * 0.4f).Normalized();
        trafieniaStal[nrStal++ % trafieniaStal.Length].Strzal(p, Vector3.Up);
        Odpryski.Snop(Odpryski.Iskra, 20, p, os, 0.8f, 8, 55, Vector3.Zero, 3, 0.2f, 0.7f, 0.02f, 0.04f);
        Odpryski.Snop(Odpryski.Iskra, 3, p, (new Vector3(k.X, 0.35f, k.Z)).Normalized(), 0.5f, 60, 190, Vector3.Zero, 1.2f, 0.5f, 1.1f, 0.03f, 0.045f);   // rykoszety
        if (efektow > 30) return;
        Dodaj(new CpuParticles3D
        {
            Emitting = true, OneShot = true, Amount = 5, Lifetime = 0.9, Explosiveness = 0.95f, Spread = 35, Direction = os, InitialVelocityMin = 2, InitialVelocityMax = 6, DampingMin = 5, DampingMax = 9,
            Mesh = new QuadMesh { Size = new Vector2(0.9f, 0.9f), Material = matPyl }, Gravity = new Vector3(0, -0.5f, 0), AnimOffsetMax = 1,
            ScaleAmountCurve = Czastki.Rosnie(0.3f), ColorRamp = grRdza, Position = SamolotWizual.Wek(gdzie - poczatek),
        });
    }

    readonly BlyskLufy[] trafienia = new BlyskLufy[12], trafieniaStal = new BlyskLufy[8];
    int nrTrafienia, nrStal;
    /// <summary>Pocisk .50 zapalający (M8/M20) w płatowcu Zero: krótki błysk i mały obłok, widoczne z kilkuset metrów.</summary>
    void BlyskTrafienia(W3 gdzie, W3 v, W3 vCelu, W3 poczatek)
    {
        var k = Czastki.Kotwica!;
        var p = k.ToLocal(SamolotWizual.Wek(gdzie - poczatek));
        trafienia[nrTrafienia++ % trafienia.Length].Strzal(p, Vector3.Up);
        // snop z blachy wraca w stronę strzelca, a wszystko, co odpadło, leci dalej z prędkością Zero i zostaje w tyle przez opór
        var wlot = SamolotWizual.Wek((v - vCelu).Norm()); var vc = SamolotWizual.Wek(vCelu);
        Odpryski.Snop(Odpryski.Okruch, 4, p, (Vector3.Up * 0.3f - wlot).Normalized(), 1f, 10, 50, vc, 5f, 0.06f, 0.2f, 0.02f, 0.035f);
        Odpryski.Snop(Odpryski.Blaszka, 9, p, -wlot, 0.9f, 3, 20, vc, 2.0f, 0.7f, 1.8f, 0.06f, 0.24f);
        Odpryski.Kleby(6, p, -wlot, 0.8f, 14, vc, 4f, 0.9f, 0.5f, 0.75f, 0.55f);
        if (efektow > 30) return;
        Dodaj(new CpuParticles3D
        {
            Emitting = true, OneShot = true, Amount = 7, Lifetime = 1.1, Explosiveness = 1f, Spread = 14, Direction = vc.LengthSquared() > 1 ? vc.Normalized() : Vector3.Up,
            InitialVelocityMin = vc.Length() * 0.25f, InitialVelocityMax = vc.Length() * 0.8f, DampingMin = 150, DampingMax = 220,   // obłok rozciągnięty wzdłuż lotu, zaraz staje w powietrzu
            Mesh = new QuadMesh { Size = new Vector2(1.8f, 1.8f), Material = matPyl }, Gravity = Vector3.Zero, AnimOffsetMax = 1,
            ScaleAmountCurve = Czastki.Rosnie(0.3f), ColorRamp = grPyl, Position = SamolotWizual.Wek(gdzie - poczatek),
        });
    }

    /// <summary>Samo trafienie w Zero na obrazie (ujęcia, GraUjeciaWalki.cs).</summary>
    public void PokazTrafienie(W3 gdzie, W3 v, W3 vCelu, W3 poczatek) => BlyskTrafienia(gdzie, v, vCelu, poczatek);

    /// <summary>To samo dla trafienia w okręt.</summary>
    public void PokazTrafienieOkretu(W3 gdzie, W3 v, W3 poczatek) => Iskry(gdzie, v, poczatek);

    public void PokazRozbryzg(W3 gdzie, W3 v, byte rodzaj, W3 poczatek) => Rozbryzg(gdzie, v, rodzaj, poczatek);

    void Dodaj(CpuParticles3D p)
    {
        efektow++;
        Czastki.WKotwicy(p, p.Position);   // w powietrzu/na wodzie: zostaje w miejscu świata przy przesunięciu początku
        p.Finished += () => { efektow--; p.QueueFree(); };
    }

    /// <summary>Pocisk z zewnątrz (ogień Emily rysowany u wszystkich z telemetrii).</summary>
    /// <summary>Granat 127 mm pękł w g: znika najbliższy lecący (każdy gracz rysuje własne tory, rozrzut kilka metrów na kilometr).</summary>
    public void UsunGranat(W3 g)
    {
        int naj = -1; double best = 250;
        for (int i = 0; i < pociski.Count; i++)
            if (pociski[i].Rodzaj == (byte)RodzajBroni.Granat127 && (pociski[i].P - g).Dl is double d && d < best) { best = d; naj = i; }
        if (naj >= 0) pociski.RemoveAt(naj);
    }

    public void Dodaj(Pocisk p) { if (pociski.Count < MaxPociskow) pociski.Add(p); }

    /// <summary>Przesunięcie pływającego początku: pociski są w świecie (double), smugi rysowane co klatkę — nic do robienia.</summary>
    public int Pociskow => pociski.Count;
    public int Smug { get; private set; }
    static float SwiatPogody() => Mathf.Clamp(Swiat.DzienTeraz, 0, 1);
}
