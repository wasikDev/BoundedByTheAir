// Stanowisko radarzysty w grze: STATION_RADAR.glb (AN/APS-15, tools/models/radar_aps15.py). Wskaźnik patrzy do tyłu
// (+s, w stronę fotela), skrzynka C-60/AP obrócona do fotela; pivoty: lokalne X = normalna płyty (oś pokręteł),
// lokalne Z = poprzek płyty (oś dźwigienek). Pokrętła w spoczynku = minimum (wskaźnik na 7:30), obrót 270° w prawo. Obrazy PPI i A rysuje shader na krążkach przed szybkami ekranów
// (środki i promienie zmierzone z siatki RADAR_glass).
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    static Ruch Pk(string w) => Rx(w, 0, -270);

    static readonly Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)> WizRadar = UtworzRadar();

    static Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)> UtworzRadar()
    {
        var d = new Dictionary<string, (Ruch[] Ruchy, string Kotwica, float R)>();
        void A(string id, Ruch r, float rad = 0.014f) => d[id] = (new[] { r }, "", rad);
        string[] sw = { "RADAR_ZAS", "RADAR_NAD", "RADAR_ANT", "RADAR_SW_3", "RADAR_TRYB", "RADAR_SW_5" };
        for (int i = 0; i < 6; i++) A(sw[i], Rz($"PIV_SWITCH_{i:00}", -72, 0), 0.011f);   // 0 = w dół, 1 = do góry (spoczynek w modelu)
        A("RADAR_ZAKRES", Rx("PIV_CONTROL_02", 0, -40, -80, -120));
        A("RADAR_WZM", Pk("PIV_CONTROL_03"));
        A("RADAR_JASN", Pk("PIV_CONTROL_04"));
        A("RADAR_OSTR", Pk("PIV_CONTROL_05"));
        A("RADAR_STROJ", Pk("PIV_CONTROL_00"), 0.018f);
        A("RADAR_POCH", Pk("PIV_CONTROL_01"), 0.016f);
        for (int i = 6; i <= 11; i++) A($"RADAR_POKR_{i}", Pk($"PIV_CONTROL_{i:00}"), 0.016f);
        return d;
    }

    // Lampa PPI radaru APS-15 miała luminofor dwuwarstwowy P7: w miejscu wiązki krótki niebiesko-biały błysk,
    // potem długa żółta poświata gasnąca przez cały obrót anteny. Szum morza i trawa odbiornika są „malowane”
    // przez wiązkę: każdy obrót daje nowy wzór, który do następnego przejścia tylko blednie (ziarno = numer obrotu).
    // Ostrość rozmywa plamki i linie, STC tłumi bliskie echa (fale pod samolotem), znaczniki odległości to pierścienie,
    // po wyłączeniu na środku zostaje gasnąca plamka, a na szybce lekki odblask.
    const string ShaderEkranu = @"
shader_type spatial;
render_mode unshaded, cull_disabled;
uniform float tryb = 0.0;          // 0 = PPI, 1 = wskaźnik A
uniform float wlaczony = 0.0;      // jasność 0..1
uniform float nadaje = 0.0;
uniform float wzm = 0.5;
uniform float omiat = 0.0;         // rad, 0 = dziób, w prawo
uniform float obrot = 0.0;         // numer obrotu anteny (ziarno szumu)
uniform float zakres_m = 37040.0;
uniform float wys_m = 500.0;
uniform float poch = 0.0;
uniform float baza_r = 2.0;        // odległość bazy / zakres
uniform float baza_az = 0.0;
uniform float baza_sila = 0.0;
uniform float cel_r = 2.0;          // okręt z misji
uniform float cel_az = 0.0;
uniform float cel_sila = 0.0;
uniform float czas = 0.0;
uniform float rozmycie = 0.0;      // 0 = ostro, 1 = bardzo nieostro
uniform float stc = 0.0;           // tłumienie bliskich ech 0..1
uniform float znaczniki = 0.0;     // jasność pierścieni odległości (0 = wył.)
uniform float znacznik_m = 9260.0; // odstęp pierścieni
uniform float kropka = 0.0;        // plamka po wyłączeniu
uniform float morze = 1.0;         // stan morza (więcej ech od fal)
uniform float otwarty = 0.0;       // otwarty środek: promień dziury (ułamek zakresu), w niej brak ech i szumu morza
uniform float sekt_pol = 3.14159;  // połowa sektora skanowania [rad] (π = pełny obrót)
uniform sampler2D lad_mapa : filter_linear, repeat_enable;   // echa atoli (Wyspy/Atole): u = namiar rzecz./2π, v = odległość/lad_zakres
uniform float lad_zakres = 1.0;    // m: zakres, dla którego policzono mapę ech lądu
uniform float lad_kurs = 0.0;      // rad: kurs samolotu (namiar rzecz. = względny + kurs)
uniform float lad_sila = 0.0;
uniform vec2 lad_przes = vec2(0.0); // przesunięcie samolotu od środka mapy (ułamek lad_zakres, w osiach x wschód, y północ)
float lad(float th, float r) {
    // punkt ekranu → świat względem środka mapy → biegunowe
    float a = th + lad_kurs;
    vec2 q = r * zakres_m / lad_zakres * vec2(sin(a), cos(a)) + lad_przes;
    float rr = length(q);
    if (rr >= 1.0) return 0.0;
    return texture(lad_mapa, vec2(fract(atan(q.x, q.y) / 6.2831853), rr)).r;
}
float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float szum1(float x, float z) { float i = floor(x); float f = fract(x); f = f * f * (3.0 - 2.0 * f); return mix(hash(vec2(i, z)), hash(vec2(i + 1.0, z)), f); }
void fragment() {
    vec2 p = UV * 2.0 - 1.0; p.y = -p.y;
    float r = length(p);
    if (r > 1.0) discard;
    vec3 blysk = vec3(0.72, 0.82, 1.0);     // P7: warstwa krótka
    vec3 posw = vec3(1.0, 0.74, 0.22);      // P7: warstwa długa
    float roz = 1.0 + 2.5 * rozmycie;
    vec3 c = vec3(0.0);
    if (tryb < 0.5) {
        float th = mod(atan(p.x, p.y), 6.2831853);
        float wiek = mod(omiat - th, 6.2831853) / 6.2831853;     // ułamek obrotu od przejścia wiązki
        float skan = obrot - (th > omiat ? 1.0 : 0.0);
        float d = r * zakres_m;
        // komórki biegunowe: impuls ~ 1/160 promienia, wiązka ~ 1,2° (przy nieostrości większe)
        vec2 kom = vec2(floor(r * 160.0 / roz), floor(th * 57.2958 / (1.2 * roz)));
        float n1 = hash(kom + skan * vec2(7.13, 3.71));
        float n2 = hash(floor(kom / vec2(6.0, 4.0)) + skan * vec2(1.7, 9.2));
        float pierscien = smoothstep(wys_m * 0.9, wys_m * 1.15, d);              // brak ech bliżej niż wysokość
        float tlum = 1.0 - 0.92 * stc * exp(-d / 9000.0);                          // STC: bliskie echa słabsze
        float klutter = wzm * (1.1 + 0.4 * morze) * exp(-d / max(wys_m * (7.0 - poch * 0.25), 300.0)) * pierscien
                        * (0.15 + 1.6 * pow(n1, 2.5)) * (0.55 + 0.9 * n2) * tlum;
        float trawa = wzm * 0.10 * pow(hash(kom * 3.1 + skan), 6.0);
        vec2 pb = baza_r * vec2(sin(baza_az), cos(baza_az)), pc = cel_r * vec2(sin(cel_az), cos(cel_az));
        float sb = 0.035 * roz, sc = 0.022 * roz;
        float echo = baza_sila * (exp(-pow(length(p - pb) / sb, 2.0)) + 0.18 * exp(-pow(length(p - pb) / (sb * 3.5), 2.0)));
        echo += cel_sila * tlum * (exp(-pow(length(p - pc) / sc, 2.0)) + 0.18 * exp(-pow(length(p - pc) / (sc * 3.5), 2.0)));
        echo /= roz;
        // atole: wysepki (palmy ~24 m) mocno, przybój na rafie słabo; ziarniste jak klutter
        if (lad_sila > 0.0) echo += lad_sila * tlum * lad(th, r) * (0.55 + 0.7 * n1) * pierscien;
        // pierścienie odległości i znacznik dziobu (elektroniczne, też malowane przez wiązkę)
        float zn = 0.0;
        if (znaczniki > 0.0) {
            float u = d / znacznik_m;
            float od = abs(fract(u + 0.5) - 0.5) * znacznik_m / zakres_m;
            zn = znaczniki * (1.0 - smoothstep(0.0, 0.0035 * roz, od)) * step(0.5, u) * 0.55;
        }
        float dziob = (1.0 - smoothstep(0.0, 0.006 * roz, abs(p.x))) * step(0.0, p.y) * 0.22;
        float wart = klutter + echo + trawa + zn;
        if (otwarty > 0.0) wart *= smoothstep(otwarty, otwarty + 0.02, r);                    // otwarty środek
        if (sekt_pol < 3.1) { float dth = abs(mod(th + 3.1415927, 6.2831853) - 3.1415927); wart *= 1.0 - smoothstep(sekt_pol, sekt_pol + 0.04, dth); }   // poza sektorem nic nie jest malowane
        wart += dziob;
        float fl = exp(-wiek * 160.0);
        float pa = 0.8 * exp(-wiek * 3.2) + 0.2 * exp(-wiek * 0.9);
        float linia = (1.0 - smoothstep(0.0, 0.004 * roz, wiek * r * 6.2831853)) * (0.25 + 0.5 * hash(kom + czas)) * r;
        float glowny = exp(-pow(r / 0.018, 2.0)) * 0.9;     // impuls nadawczy na środku
        c = nadaje * (posw * pa * wart + blysk * fl * (wart * 1.6 + 0.04) + blysk * linia * 0.5 + posw * glowny);
        c += posw * 0.018;                                    // tło świecącego luminoforu
    } else {
        // wskaźnik A: podstawa czasu w poziomie, echa jako piki w górę; powtarzany z częstotliwością impulsów,
        // więc trawa szumu drga, a echa stoją
        float x = UV.x;
        float y = 1.0 - UV.y;
        float x0 = 0.04;
        float dx = max(x - x0, 0.0);
        float dm = dx / 0.96 * zakres_m;
        float tlum = 1.0 - 0.92 * stc * exp(-dm / 9000.0);
        float klatka = floor(czas * 30.0);
        float trawa = nadaje * wzm * (0.05 + 0.10 * exp(-dx * 2.0)) * pow(szum1(x * 260.0, klatka), 3.0);
        float morze_a = nadaje * wzm * 0.45 * exp(-dm / max(wys_m * 7.0, 300.0)) * smoothstep(wys_m * 0.9, wys_m * 1.15, dm) * szum1(x * 120.0, klatka + 0.5) * tlum;
        float sb = 0.02 * roz, sc = 0.012 * roz;
        float ech = nadaje * (baza_sila * 0.5 * exp(-pow((x - x0 - baza_r * 0.96) / sb, 2.0)) + cel_sila * tlum * 0.4 * exp(-pow((x - x0 - cel_r * 0.96) / sc, 2.0)));
        if (lad_sila > 0.0) ech += nadaje * lad_sila * tlum * 0.45 * lad(omiat, dx / 0.96) * (0.6 + 0.6 * szum1(x * 200.0, klatka));
        float bang = nadaje * 0.55 * exp(-pow((x - x0) / 0.008, 2.0));
        float pip = 0.0;
        if (znaczniki > 0.0) {
            float u = dm / znacznik_m;
            pip = -0.06 * znaczniki * (1.0 - smoothstep(0.0, 0.03, abs(fract(u + 0.5) - 0.5) * znacznik_m / zakres_m * 6.0)) * step(0.5, u);
        }
        float podst = 0.30 + trawa + morze_a + ech + bang + pip;
        float grub = 0.006 * roz;
        float odl = abs(y - podst);
        float linia = (1.0 - smoothstep(grub * 0.5, grub * 1.6, odl)) * step(x0 - 0.01, x);
        float poswiata = exp(-odl / 0.05) * 0.12 * step(x0 - 0.01, x);
        c = (blysk * 0.35 + posw * 0.75) * (linia * 0.9 + poswiata) + posw * 0.018;
    }
    c *= wlaczony * (1.0 - 0.35 * pow(r, 4.0));                   // brzegi kineskopu ciemniejsze
    c += blysk * kropka * (exp(-pow(r / 0.03, 2.0)) * 2.0 + exp(-pow(r / 0.12, 2.0)) * 0.15);   // plamka po wyłączeniu
    // szybka: lekki odblask kabiny (stały, niezależny od zasilania)
    float odb = 0.035 * exp(-pow(length(p - vec2(-0.42, 0.48)) / 0.32, 2.0)) + 0.025 * smoothstep(0.86, 1.0, r);
    ALBEDO = c + vec3(0.55, 0.6, 0.62) * odb;
    EMISSION = c * 1.5;
}";

    ShaderMaterial? ekranPpi, ekranA;
    /// <summary>Pozycja i kurs własnego samolotu w świecie (ustawia Gra co klatkę) — echa atoli liczone u każdego gracza.</summary>
    public W3 PozWlasna; public double KursWlasny;
    System.Threading.Tasks.Task<Image>? zadLadu;
    ImageTexture? texLadu;
    W3 ladSrodek, ladZadSrodek; float ladZakres = -1, ladZadZakres; double ladWys, ladZadWys;

    /// <summary>
    /// Echa atoli na PPI i wskaźniku A: biegunowa mapa (256 namiarów × 256 odległości) wokół samolotu dla bieżącego zakresu,
    /// liczona w tle, gdy samolot przesunie się o 4 % zakresu albo zmieni zakres. Wysepka z palmami (~24 m) daje echo do
    /// horyzontu radarowego 4120·(√h + √24) m, przybój na rafie (~2 m) słabe i blisko. Siła: założenie gry.
    /// </summary>
    void EchaLadu(float[] t, StanKabiny k, float zakres, bool beacon, float jakosc, float szStroj)
    {
        if (ekranPpi == null || ekranA == null || !Atole.Wczytane) return;
        if (zadLadu is { IsCompleted: true })
        {
            var img = zadLadu.Result; zadLadu = null;
            if (texLadu == null) texLadu = ImageTexture.CreateFromImage(img); else texLadu.Update(img);
            ladSrodek = ladZadSrodek; ladZakres = ladZadZakres; ladWys = ladZadWys;
            foreach (var m in new[] { ekranPpi, ekranA }) { m.SetShaderParameter("lad_mapa", texLadu); m.SetShaderParameter("lad_zakres", ladZakres); }
        }
        double h = Math.Max(PozWlasna.Y, 3);
        double dx = PozWlasna.X - ladSrodek.X, dz = PozWlasna.Z - ladSrodek.Z;
        if (zadLadu == null && (ladZakres != zakres || Math.Sqrt(dx * dx + dz * dz) > 0.04 * zakres || Math.Abs(h - ladWys) > 0.25 * ladWys + 30))
        {
            ladZadSrodek = PozWlasna; ladZadZakres = zakres; ladZadWys = h;
            var c = PozWlasna;
            zadLadu = System.Threading.Tasks.Task.Run(() => MapaEchLadu(c, zakres, h));
        }
        float sila = beacon || ladZakres <= 0 ? 0
            : jakosc * Mathf.Exp(-Mathf.Pow((k.W[Kabina.I("RADAR_STROJ")] - 0.30f) / szStroj, 2)) * (0.25f + k.W[Kabina.I("RADAR_WZM")]);
        var prz = new Vector2((float)((PozWlasna.X - ladSrodek.X) / Math.Max(ladZakres, 1)), (float)(-(PozWlasna.Z - ladSrodek.Z) / Math.Max(ladZakres, 1)));
        foreach (var m in new[] { ekranPpi, ekranA })
        {
            m.SetShaderParameter("lad_sila", sila);
            m.SetShaderParameter("lad_kurs", (float)KursWlasny);
            m.SetShaderParameter("lad_przes", prz);
        }
    }

    static Image MapaEchLadu(W3 c, float zakres, double h)
    {
        const int N = 256, R = 512;
        double rozm = 2.0 * zakres, krok = rozm / R;
        var ras = Atole.Rasteryzuj(c.X - zakres, c.Z - zakres, krok, R, R);
        var b = new float[N * N];
        double horL = 4120 * (Math.Sqrt(h) + Math.Sqrt(Atole.WysKoron)), horR = 4120 * (Math.Sqrt(h) + Math.Sqrt(2.0));
        double pole = krok * krok;
        for (int j = 0; j < R; j++)
            for (int i = 0; i < R; i++)
            {
                byte r = ras[j * R + i];
                if (r < (byte)RodzajTerenu.Rafa) continue;
                double x = (i + 0.5) * krok - zakres, y = zakres - (j + 0.5) * krok;   // y: północ
                double d = Math.Sqrt(x * x + y * y);
                if (d >= zakres) continue;
                bool lad = r == (byte)RodzajTerenu.Lad;
                if (d > (lad ? horL : horR)) continue;
                // echo ~ pole odbijające; komórka mapy skaluje się z zakresem, więc słabiej przy dużym zakresie
                double e = (lad ? 1.0 : 0.22) * Math.Min(1.0, pole / 2500.0 + 0.35);
                int u = (int)(((Math.Atan2(x, y) / Math.Tau) % 1 + 1) % 1 * N) % N, v = Math.Min(N - 1, (int)(d / zakres * N));
                // wiązka 1,2°: echo rozmyte w namiarze (sąsiednie komórki)
                for (int du = -1; du <= 1; du++)
                {
                    int uu = (u + du + N) % N;
                    b[v * N + uu] = Math.Max(b[v * N + uu], (float)(e * (du == 0 ? 1 : 0.6)));
                }
            }
        var img = Image.CreateEmpty(N, N, false, Image.Format.Rf);
        for (int v = 0; v < N; v++) for (int u = 0; u < N; u++) img.SetPixel(u, v, new Color(b[v * N + u], 0, 0));
        return img;
    }
    OmniLight3D? poswiataEkranu;
    float omiatanie, obrotAnteny, kropkaPpi, wlPoprz, fazaSektora;

    void ZbudujRadar()
    {
        var sh = new Shader { Code = ShaderEkranu };
        ekranPpi = new ShaderMaterial { Shader = sh };
        ekranA = new ShaderMaterial { Shader = sh };
        ekranA.SetShaderParameter("tryb", 1.0f);
        // środki i promienie ekranów z raportu modelu (STATION_RADAR_raport.json); szybki 0,8 mm przed licem płyty (s 4,56), krążek 1,5 mm przed licem
        Dodaj(ekranPpi, new Vector3(-0.665f, 3.20f, 4.5615f), 0.0645f);
        Dodaj(ekranA, new Vector3(-0.50f, 3.27f, 4.5615f), 0.033f);
        // światło ekranu na twarzy i pulpicie radarzysty (bez cieni, mały zasięg)
        poswiataEkranu = new OmniLight3D { Position = new Vector3(-0.64f, 3.21f, 4.70f), LightColor = new Color(1f, 0.75f, 0.35f), OmniRange = 0.9f, LightEnergy = 0, ShadowEnabled = false, LightSpecular = 0.1f };
        AddChild(poswiataEkranu);

        void Dodaj(ShaderMaterial m, Vector3 p, float r)
        {
            var mi = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2 * r, 2 * r) }, MaterialOverride = m, Position = p, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(mi);
        }
    }

    static readonly float[] ZnacznikiMm = { 1, 5, 10, 20 };   // odstęp pierścieni na zakresach 5/20/50/100 Mm

    void PokazRadar(float[] t, StanKabiny k, double dt)
    {
        if (ekranPpi == null || ekranA == null || t.Length < Tel.Ile) return;
        float W(string id) => k.W[Kabina.I(id)];
        float grz = t[Tel.RadarGrzanie];
        bool nad = t[Tel.RadarNadaje] > 0.5f;
        float jasn = W("RADAR_JASN");
        float wl = grz > 0.3f ? Mathf.Clamp((grz - 0.3f) / 0.7f, 0, 1) * (0.25f + 0.9f * jasn) : 0;
        // po wyłączeniu (gwałtowny spadek jasności) wiązka zbiega się w plamkę na środku, która gaśnie ok. 3 s
        if (wlPoprz > 0.2f && wl < wlPoprz * 0.5f) kropkaPpi = 1;
        wlPoprz = wl;
        kropkaPpi = Mathf.Max(0, kropkaPpi - (float)dt / 3f);
        float pol = Kabina.PolSektoraRadaru(W("RADAR_POKR_10"));
        bool sektor = pol < Mathf.Pi - 0.05f;
        if (nad && k.Wl(Kabina.I("RADAR_ANT")))
        {
            if (!sektor)
            {
                omiatanie += (float)dt * Mathf.Tau * 6f / 60f;   // 6 obr/min
                if (omiatanie >= Mathf.Tau) { omiatanie -= Mathf.Tau; obrotAnteny = (obrotAnteny + 1) % 997; }
            }
            else
            {   // SEKTOR: antena omiata tylko wycinek przed dziobem tą samą prędkością kątową (piła: przejście i skok na początek)
                float czasPrzejscia = 2 * pol / (Mathf.Tau * 6f / 60f);
                fazaSektora += (float)dt / Mathf.Max(czasPrzejscia, 0.2f);
                if (fazaSektora >= 1) { fazaSektora -= 1; obrotAnteny = (obrotAnteny + 1) % 997; }
                omiatanie = Mathf.PosMod(-pol + fazaSektora * 2 * pol, Mathf.Tau);
            }
        }
        int iz = k.Poz(Kabina.I("RADAR_ZAKRES"));
        float zakres = Kabina.ZakresyRadaru[iz] * 1852f;
        bool beacon = k.Wl(Kabina.I("RADAR_TRYB"));
        float jakosc = t[Tel.RadarJakosc] > 0 ? t[Tel.RadarJakosc] : 1;
        float odl = t[Tel.BazaOdl];
        float szStroj = Kabina.SzerokoscStrojeniaRadaru(k.Wl(Kabina.I("RADAR_SW_5")));   // AFC szersze okno strojenia
        float stroj = Mathf.Exp(-Mathf.Pow((W("RADAR_STROJ") - (beacon ? 0.62f : 0.30f)) / szStroj, 2));
        // statki bazy: echo do ok. 25 Mm; radiolatarnia radarowa (BEACON): do ok. 100 Mm, mocno (pokrętło wzmocnienia beacona)
        float zasieg = (beacon ? 185000f : 46000f) * jakosc;
        float sila = Mathf.Clamp(1.3f - odl / zasieg, 0, 1) * stroj * (beacon ? 0.6f + 2f * W("RADAR_POKR_7") : 1.0f) * (0.4f + W("RADAR_WZM"));
        float br = odl / zakres;
        if (br > 1) sila = 0;
        float rozm = Mathf.Clamp(Mathf.Abs(W("RADAR_OSTR") - 0.55f) * 2.2f + Mathf.Max(0, jasn - 0.8f) * 1.5f, 0, 1);   // za jasno = rozlewa się
        float zn = k.Wl(Kabina.I("RADAR_SW_3")) ? 0.2f + W("RADAR_POKR_8") : 0;
        foreach (var m in new[] { ekranPpi, ekranA })
        {
            m.SetShaderParameter("wlaczony", wl);
            m.SetShaderParameter("nadaje", nad ? 1.0f : 0.0f);
            m.SetShaderParameter("wzm", beacon ? 0.15f : W("RADAR_WZM"));
            m.SetShaderParameter("zakres_m", zakres);
            m.SetShaderParameter("wys_m", Mathf.Max(t[Tel.NadWoda], 3));
            m.SetShaderParameter("poch", W("RADAR_POCH"));
            m.SetShaderParameter("baza_r", br);
            m.SetShaderParameter("baza_az", Mathf.DegToRad(t[Tel.BazaNam]));
            m.SetShaderParameter("czas", t[Tel.Zegar]);
            m.SetShaderParameter("rozmycie", rozm);
            m.SetShaderParameter("stc", W("RADAR_POKR_6"));
            m.SetShaderParameter("znaczniki", zn);
            m.SetShaderParameter("znacznik_m", ZnacznikiMm[iz] * 1852f);
            m.SetShaderParameter("morze", t[Tel.Morze]);
            m.SetShaderParameter("otwarty", 0.15f * W("RADAR_POKR_9"));
            m.SetShaderParameter("sekt_pol", pol);
        }
        ekranPpi.SetShaderParameter("kropka", kropkaPpi);
        // na PPI echo jaśnieje tylko, gdy wiązka przechodzi przez bazę (poświata w shaderze); na A — gdy antena patrzy na bazę
        float roznica = Mathf.Abs(Mathf.Wrap(omiatanie - Mathf.DegToRad(t[Tel.BazaNam]), -Mathf.Pi, Mathf.Pi));
        ekranPpi.SetShaderParameter("baza_sila", sila);
        ekranA.SetShaderParameter("baza_sila", sila * Mathf.Exp(-roznica * roznica / 0.02f));
        ekranPpi.SetShaderParameter("omiat", omiatanie);
        ekranPpi.SetShaderParameter("obrot", obrotAnteny);
        // okręt z misji: tylko w SEARCH, w zasięgu horyzontu radarowego (antena na wysokości lotu, nadbudówka ~15 m)
        float co = t[Tel.CelOdl];
        float horyzont = Mathf.Min(55000f, 4120f * (Mathf.Sqrt(Mathf.Max(t[Tel.NadWoda], 2)) + Mathf.Sqrt(15f))) * jakosc;
        float cs = beacon || co > horyzont || co / zakres > 1 ? 0 : Mathf.Clamp(1.2f - co / horyzont, 0.15f, 1) * Mathf.Exp(-Mathf.Pow((W("RADAR_STROJ") - 0.30f) / szStroj, 2)) * (0.3f + W("RADAR_WZM"));
        float rc = Mathf.Abs(Mathf.Wrap(omiatanie - Mathf.DegToRad(t[Tel.CelNam]), -Mathf.Pi, Mathf.Pi));
        foreach (var m in new[] { ekranPpi, ekranA }) { m.SetShaderParameter("cel_r", co / zakres); m.SetShaderParameter("cel_az", Mathf.DegToRad(t[Tel.CelNam])); }
        ekranPpi.SetShaderParameter("cel_sila", cs);
        EchaLadu(t, k, zakres, beacon, jakosc, szStroj);
        ekranA.SetShaderParameter("cel_sila", cs * Mathf.Exp(-rc * rc / 0.02f));
        // poświata ekranu na otoczeniu (podświetlenie skal: pokrętło RADAR_POKR_11, ciepłe światło na pulpit)
        if (poswiataEkranu != null)
        {
            bool prad = t[Tel.Napiecie] > 18 && k.Wl(Kabina.I("RADAR_ZAS"));
            poswiataEkranu.LightEnergy = wl * (nad ? 0.10f : 0.04f) + kropkaPpi * 0.05f + (prad ? 0.12f * W("RADAR_POKR_11") : 0);
        }
    }
}
