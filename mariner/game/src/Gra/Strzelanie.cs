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
    public const float DlLufy = 1.05f;        // m od osi obrotu (łoże) do wylotu lufy
    public const float DlLufyWiezy = 1.25f, RozstawLuf = 0.15f;   // wieżyczka: wyloty ±0,15 m od osi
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
        public OmniLight3D Swiatlo = null!;
        public MeshInstance3D Plomien = null!;
        public CpuParticles3D Luski = null!;
        public AudioStreamPlayer3D Huk = null!;
    }

    public readonly Dictionary<string, Stanowisko> St = new();
    readonly List<Pocisk> pociski = new();
    MultiMeshInstance3D smugi = null!;
    Node3D wnetrze = null!;
    StandardMaterial3D matPiany = null!, matIskry = null!;
    AudioStreamWav strzal = null!, strzalOdl = null!;
    readonly Random los = new(5);

    /// <summary>Czy odcinek lotu pocisku trafia samolot (Emily albo nas); true = pocisk znika z iskrami. Szkody liczy tylko host.</summary>
    public Func<W3, W3, int, bool>? Trafienie;
    /// <summary>Pocisk myśliwca trafił nasz samolot (miejsce w świecie, rodzaj broni, początek układu) — dźwięk i odłamki.</summary>
    public event Action<W3, byte, W3>? TrafilNas;
    /// <summary>Wszyscy: czy w tym miejscu stoi okręt (iskry zamiast rozbryzgu).</summary>
    public Func<W3, bool>? JestOkret;
    /// <summary>Lokalny strzelec oddał strzał (odrzut kamery).</summary>
    public event Action? Odrzut;

    public void Zbuduj(Node3D wnetrzeModelu, Geometria geo)
    {
        wnetrze = wnetrzeModelu;
        strzal = Strumien(Synteza.Strzal());
        strzalOdl = Strumien(Synteza.Strzal(22, true));
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, InstanceCount = MaxPociskow, VisibleInstanceCount = 0 };
        mm.Mesh = new BoxMesh
        {
            Size = new Vector3(0.09f, 0.09f, 1f),
            Material = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1f, 0.55f, 0.25f),
                EmissionEnabled = true, Emission = new Color(1f, 0.45f, 0.15f), EmissionEnergyMultiplier = 4,
            },
        };
        smugi = new MultiMeshInstance3D { Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 16000 };
        AddChild(smugi);
        matPiany = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.93f, 0.96f, 1f, 0.85f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, VertexColorUseAsAlbedo = true,
        };
        matIskry = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.8f, 0.35f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, VertexColorUseAsAlbedo = true,
        };
        var matPlom = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = new Color(1f, 0.75f, 0.35f, 0.9f), BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, BlendMode = BaseMaterial3D.BlendModeEnum.Add,
        };
        var matLuski = new StandardMaterial3D { AlbedoColor = new Color(0.78f, 0.6f, 0.25f), Metallic = 0.8f, Roughness = 0.35f };
        int i = 0;
        foreach (var k in Bronie)
        {
            if (!geo.Bron.TryGetValue($"WIEZ_{k}_EL", out var p)) continue;
            bool wieza = Wieza(k);
            var s = new Stanowisko { Klucz = k, Os = new Vector3((float)p[0], (float)p[1], (float)p[2]), Km = wieza ? Km.Wiezyczka(11 + i++) : new Km(11 + i++), Wieza = wieza };
            s.Swiatlo = new OmniLight3D { LightColor = new Color(1f, 0.7f, 0.35f), LightEnergy = 0, OmniRange = 4, ShadowEnabled = false };
            s.Plomien = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.45f, 0.45f), Material = matPlom }, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            s.Luski = new CpuParticles3D
            {
                Emitting = false, Amount = 9, Lifetime = 0.7, LocalCoords = true, OneShot = false,
                Mesh = new CylinderMesh { TopRadius = 0.0065f, BottomRadius = 0.0065f, Height = 0.099f, RadialSegments = 5, Rings = 1, Material = matLuski },
                Direction = new Vector3(0, -1, 0), Spread = 25, InitialVelocityMin = 1.2f, InitialVelocityMax = 2f,
                Gravity = new Vector3(0, -9.8f, 0), AngularVelocityMin = -720, AngularVelocityMax = 720,
            };
            s.Huk = new AudioStreamPlayer3D { Stream = strzal, Bus = Ustawienia.SzynaEfekty, UnitSize = 8, MaxPolyphony = 6, MaxDistance = 3000, Position = s.Os };
            wnetrze.AddChild(s.Swiatlo); wnetrze.AddChild(s.Plomien); wnetrze.AddChild(s.Luski); wnetrze.AddChild(s.Huk);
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
            if (s.Moja) n = s.Km.Krok(dt, ognia);
            else
            {   // seria innego gracza: kadencja z zegara, stan skrzynki przychodzi w zdarzeniach
                n = 0;
                if (ognia && s.Km.Stan == StanKm.Gotowy) { s.Ulamek += dt * Km.Kadencja * s.Km.Lufy; while (s.Ulamek >= 1) { s.Ulamek -= 1; n++; } }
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
                if (s.Wieza) { s.Lufa ^= 1; wl += s.Lufa == 0 ? bok : -bok; }
                var p = new Pocisk { P = modelDoSwiata(wl), V = vSamolotu + dSw * Km.V0, Smuga = nr % Km.CoSmuga == 0, Bron = Array.IndexOf(Bronie, s.Klucz) };
                p.Krok(dt * (i + 0.5) / Math.Max(1, n));   // rozłożenie serii w klatce
                if (pociski.Count < MaxPociskow) pociski.Add(p);
                s.Blysk = 0;
                s.Huk.Stream = zKabiny ? strzal : strzalOdl;
                s.Huk.PitchScale = 0.94f + 0.12f * (float)los.NextDouble();
                s.Huk.Play();
                if (s.Moja) Odrzut?.Invoke();
            }
            s.Blysk += dt;
            bool plomien = s.Blysk < 0.035;
            s.Plomien.Visible = plomien;
            s.Plomien.Position = wylot + kier * 0.18f;
            s.Swiatlo.Position = wylot;
            s.Swiatlo.LightEnergy = plomien ? 2.5f : 0;
            s.Luski.Position = s.Os - kier * 0.25f;
            s.Luski.Emitting = ognia && s.Km.Stan == StanKm.Gotowy && !s.Wieza;   // wieżyczki: łuski do zsypu pod wieżyczką
        }

        // lot pocisków; podkroki, żeby trafić w okręt i wodę (866 m/s = 14 m na klatkę przy 60 fps)
        var mm = smugi.Multimesh;
        int widoczne = 0;
        for (int i = pociski.Count - 1; i >= 0; i--)
        {
            var p = pociski[i];
            var start = p.P;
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
                    if (JestOkret?.Invoke(gdzie) == true) Iskry(gdzie, poczatek); else Rozbryzg(gdzie, poczatek);
                    koniec = true;
                }
                else if (JestOkret?.Invoke(p.P) == true) { Iskry(p.P, poczatek); koniec = true; }
                else if (Trafienie?.Invoke(a, p.P, p.Bron) == true) { Iskry(p.P, poczatek); koniec = true; if (p.Bron >= 100) TrafilNas?.Invoke(p.P, p.Rodzaj, poczatek); }
            }
            if (koniec || p.T > Pocisk.CzasZycia) { pociski.RemoveAt(i); continue; }
            pociski[i] = p;
            if (p.Smuga && p.T < Pocisk.SmugaPali && widoczne < MaxPociskow)
            {   // smuga: odcinek od poprzedniej pozycji (rozmycie ruchu), najwyżej 18 m, grubsza z daleka
                var od = p.P - start;
                double dl = Math.Clamp(od.Dl, 0.5, 18);
                var srodek = SamolotWizual.Wek(p.P - od.Norm() * (dl / 2) - poczatek);
                var z = SamolotWizual.Wek(od.Norm());
                var x = Mathf.Abs(z.Y) < 0.95f ? z.Cross(Vector3.Up).Normalized() : z.Cross(Vector3.Right).Normalized();
                var y = z.Cross(x);
                // grubość ~3 mrad od kamery (smuga świeci i rozlewa się w oku), z bliska najmniej 12 cm
                float gr = (float)Math.Max(1.3, (p.P - kamera).Dl * 0.003 / 0.09);
                mm.SetInstanceTransform(widoczne++, new Transform3D(new Basis(x * gr, y * gr, z * (float)dl), srodek));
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
    void Rozbryzg(W3 gdzie, W3 poczatek)
    {
        if (efektow > 40) return;
        var p = new CpuParticles3D
        {
            Emitting = true, OneShot = true, Amount = 10, Lifetime = 0.9, Explosiveness = 0.95f,
            Mesh = new QuadMesh { Size = new Vector2(0.35f, 0.35f), Material = matPiany },
            Direction = Vector3.Up, Spread = 12, InitialVelocityMin = 4, InitialVelocityMax = 9,
            Gravity = new Vector3(0, -9.8f, 0), ScaleAmountMin = 0.6f, ScaleAmountMax = 1.5f,
            Position = SamolotWizual.Wek(gdzie - poczatek),
        };
        Dodaj(p);
    }

    void Iskry(W3 gdzie, W3 poczatek)
    {
        if (efektow > 40) return;
        var p = new CpuParticles3D
        {
            Emitting = true, OneShot = true, Amount = 8, Lifetime = 0.3, Explosiveness = 1f,
            Mesh = new QuadMesh { Size = new Vector2(0.12f, 0.12f), Material = matIskry },
            Spread = 180, InitialVelocityMin = 5, InitialVelocityMax = 14, Gravity = new Vector3(0, -9.8f, 0),
            Position = SamolotWizual.Wek(gdzie - poczatek),
        };
        Dodaj(p);
    }

    void Dodaj(CpuParticles3D p)
    {
        efektow++;
        AddChild(p);
        p.Finished += () => { efektow--; p.QueueFree(); };
    }

    /// <summary>Pocisk z zewnątrz (ogień Emily rysowany u wszystkich z telemetrii).</summary>
    public void Dodaj(Pocisk p) { if (pociski.Count < MaxPociskow) pociski.Add(p); }

    /// <summary>Przesunięcie pływającego początku: pociski są w świecie (double), smugi rysowane co klatkę — nic do robienia.</summary>
    public int Pociskow => pociski.Count;
    public int Smug { get; private set; }
}
