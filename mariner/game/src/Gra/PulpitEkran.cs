// Ekran do elementów z Sim/SystemyPulpit.cs (2026-12-19): szyba pilotów (woda, szron, wycieraczki), wskaźnik P.D.I. pilotów,
// brzęczyk i napis interkomu, widok celownika bombowego bombardiera (siatka, czas do zrzutu).
// P.D.I. nie ma jeszcze w modelu tablicy przyrządów — na razie mały zegar na ekranie pilota (do przeniesienia na tablicę).
using System;
using Godot;
using Mariner.Audio;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class PulpitEkran : CanvasLayer
{
    const string ShaderSzyby = @"shader_type canvas_item;
uniform float mokro = 0.0;
uniform float szron = 0.0;
uniform float wl = 0.0;
uniform float wp = 0.0;
uniform float czas = 0.0;
float h(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float n(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
    return mix(mix(h(i), h(i + vec2(1, 0)), f.x), mix(h(i + vec2(0, 1)), h(i + vec2(1, 1)), f.x), f.y); }
float pioro(vec2 uv, vec2 os, float kat) {
    vec2 d = vec2(sin(kat), -cos(kat)) * 0.34;
    vec2 pa = uv - os; float t = clamp(dot(pa, d) / dot(d, d), 0.0, 1.0);
    return 1.0 - smoothstep(0.002, 0.005, length(pa - d * t));
}
void fragment() {
    vec2 uv = UV;
    float asp = SCREEN_PIXEL_SIZE.y / SCREEN_PIXEL_SIZE.x;
    float szyba = 1.0 - smoothstep(0.55, 0.68, uv.y);          // dół ekranu to tablica, nie szyba
    // krople: komórki z losowym środkiem, część „spływa”
    vec2 g = vec2(uv.x * 38.0 * asp, uv.y * 38.0 + czas * 0.15 * step(0.6, h(floor(vec2(uv.x * 38.0 * asp, 0.0)))));
    vec2 c = floor(g), f = fract(g) - 0.5;
    vec2 o = vec2(h(c), h(c + 7.0)) - 0.5;
    float r = 0.12 + 0.25 * h(c + 3.0);
    float kropla = (1.0 - smoothstep(r * 0.7, r, length(f - o * 0.5))) * step(1.0 - mokro, h(c + 11.0));
    float mgla = mokro * 0.18;
    float lod = szron * (0.55 + 0.45 * n(uv * vec2(60.0 * asp, 60.0))) * (0.6 + 0.4 * smoothstep(0.0, 0.5, length(uv - vec2(0.5, 0.3))));
    vec3 kol = mix(vec3(0.75, 0.8, 0.85), vec3(0.93, 0.96, 1.0), lod);
    float a = clamp(kropla * 0.45 + mgla + lod * 0.85, 0.0, 0.92) * szyba;
    float pl = wl * pioro(uv, vec2(0.30, 0.60), sin(czas * 3.2) * 0.85);
    float pp = wp * pioro(uv, vec2(0.70, 0.60), sin(czas * 3.2 + 0.4) * 0.85);
    float p = max(pl, pp) * szyba;
    COLOR = vec4(mix(kol, vec3(0.05), p), max(a, p * 0.9));
}";

    ColorRect szyba = null!;
    ShaderMaterial matSzyby = null!;
    Rysunek rys = null!;
    Label napis = null!;
    AudioStreamPlayer brzeczyk = null!, silnikWyc = null!;
    int icsNr = -1;
    double czas;

    /// <summary>Komunikat lokalny (do listy meldunków gracza).</summary>
    public event Action<string>? Meldunek;

    public override void _Ready()
    {
        Layer = 1;
        matSzyby = new ShaderMaterial { Shader = new Shader { Code = ShaderSzyby } };
        szyba = new ColorRect { Material = matSzyby, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        szyba.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(szyba);
        rys = new Rysunek { MouseFilter = Control.MouseFilterEnum.Ignore };
        rys.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(rys);
        napis = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center, Position = new Vector2(0, 8) };
        napis.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        napis.AddThemeColorOverride("font_color", new Color(1f, 0.9f, 0.6f));
        napis.AddThemeConstantOverride("outline_size", 4);
        napis.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.8f));
        AddChild(napis);
        brzeczyk = new AudioStreamPlayer { Stream = Wav(Brzeczyk(), false), Bus = Ustawienia.SzynaEfekty };
        silnikWyc = new AudioStreamPlayer { Stream = Wav(SilnikWycieraczek(), true), Bus = Ustawienia.SzynaEfekty, VolumeDb = -80, Autoplay = true };
        AddChild(brzeczyk); AddChild(silnikWyc);
    }

    /// <param name="klucz">klucz fotela gracza (pilot, copilot, radio, bombardier…; "" = stoi)</param>
    /// <summary>Napis o rozmowie głosowej (kto mówi, czemu nie nadajesz); ustawia Gra z Gra/InterkomGlosNode.cs.</summary>
    public string GlosNapis = "";

    public void Aktualizuj(float[] t, StanKabiny k, string klucz, bool zewn, bool czysty, bool celownikWidok, double dt)
    {
        czas += dt;
        if (t.Length < Tel.Ile) { szyba.Visible = false; rys.Pdi = null; rys.Celownik = false; napis.Text = ""; return; }
        bool pilot = klucz is "pilot" or "copilot";
        // ---- szyba ----
        float mokro = t[Tel.Mokro], szron = t[Tel.Szron]; int wyc = (int)t[Tel.Wycier];
        // woda, szron i wycieraczki rysuje teraz samo szkło (SamolotWizual.ShaderSzyby) — nakładka na ekran wyłączona
        szyba.Visible = false;
        if (szyba.Visible)
        {
            matSzyby.SetShaderParameter("mokro", mokro); matSzyby.SetShaderParameter("szron", szron);
            matSzyby.SetShaderParameter("wl", (wyc & 1) != 0 ? 1f : 0f); matSzyby.SetShaderParameter("wp", (wyc & 2) != 0 ? 1f : 0f);
            matSzyby.SetShaderParameter("czas", (float)czas);
        }
        silnikWyc.VolumeDb = wyc != 0 && pilot && !zewn ? -20 + (wyc == 3 ? 3 : 0) : -80;
        // ---- P.D.I. u pilotów ----
        int cf = (int)t[Tel.Celownik];
        rys.Pdi = pilot && !zewn && !czysty && (cf & Tel.CelPdi) != 0 ? t[Tel.Pdi] : null;
        rys.PdiCel = (cf & Tel.CelMa) != 0 && (cf & Tel.CelZas) != 0;
        // ---- celownik ----
        rys.Celownik = celownikWidok && !czysty;
        if (celownikWidok)
        {
            float tz = t[Tel.CelT];
            int bomby = 0; for (int i = 0; i < 4; i++) if (((int)t[Tel.Uzbr] & (4 << i)) != 0) bomby++;
            rys.CelownikTekst = (cf & Tel.CelZas) == 0 ? "CELOWNIK BEZ ZASILANIA — MASTER ON na tablicy bomb (prąd: mechanik, obwód U10)"
                : (cf & Tel.CelMa) == 0 ? $"Myszą na cel, LPM — zaznacz (blisko okrętu: śledzi okręt).  Bomby: {bomby}.  Kółko — powiększenie, B — wyjdź"
                : $"CEL ZAZNACZONY   do zrzutu {(tz >= 0 ? $"{tz:F0} s" : "—")}   poprawka {(Math.Abs(t[Tel.Pdi]) < 0.05f ? "na kursie" : t[Tel.Pdi] > 0 ? "w PRAWO" : "w LEWO")}"
                  + $"   drzwi {(Math.Min(t[Tel.DrzwiBomb], t[Tel.DrzwiBombP]) > 0.85f ? "OTWARTE" : Math.Max(t[Tel.DrzwiBomb], t[Tel.DrzwiBombP]) > 0.05f ? "otwierają się" : "zamknięte")}   klucz bomb {(k.Wl(Kabina.I("KLUCZ_BOMB")) ? "w gnieździe" : "BRAK (bez uzbrojenia)")}   PPM — skasuj";
            rys.Pdi2 = (cf & Tel.CelMa) != 0 ? t[Tel.Pdi] : 0;
        }
        rys.QueueRedraw();
        // ---- interkom ----
        int nr = (int)t[Tel.IcsNr];
        if (icsNr >= 0 && nr != icsNr)
        {
            int od = (int)t[Tel.IcsOd];
            float gl = od == 0 && klucz != "radio" ? 0   // RADIOMAN RECALL słyszy tylko radiooperator
                : klucz == "pilot" ? Kabina.NaInterkomie(k, "L") ? Kabina.GlosnoscPilota(k, "L") : 0 : klucz == "copilot" ? Kabina.NaInterkomie(k, "P") ? Kabina.GlosnoscPilota(k, "P") : 0 : klucz == "bombardier" ? k.W[Kabina.I("BOM_GLOSNOSC")] * 1.33f : 0.8f;
            if (gl > 0.02f) { brzeczyk.VolumeDb = Mathf.LinearToDb(Mathf.Clamp(gl, 0.02f, 1.2f)) - 4; brzeczyk.Play(); }
            if (od != 0 || klucz == "radio") Meldunek?.Invoke($"Interkom: wywołanie od {(od == 0 ? "pilotów (RADIOMAN RECALL)" : od == 2 ? "bombardiera" : "radiooperatora")} — brzęczyk.");
        }
        icsNr = nr;
        int mowi = (int)t[Tel.IcsMowi];
        string m = "";
        if ((mowi & 1) != 0 && !pilot) m = "INTERKOM: piloci mówią";
        if ((mowi & 2) != 0 && klucz != "radio") m = m == "" ? "INTERKOM: radiooperator mówi" : m + " · radiooperator mówi";
        if (GlosNapis != "") m = m == "" ? GlosNapis : m + " · " + GlosNapis;
        napis.Text = czysty ? "" : m;
    }

    static AudioStreamWav Wav(float[] s, bool petla) => new()
    {
        Data = Synteza.Pcm16(s), Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Synteza.Fs, Stereo = false,
        LoopMode = petla ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled, LoopEnd = petla ? s.Length : 0,
    };

    /// <summary>Brzęczyk interkomu: dwa krótkie sygnały ok. 600 Hz z brzęczeniem (przerywacz).</summary>
    static float[] Brzeczyk()
    {
        int n = (int)(Synteza.Fs * 0.9);
        var s = new float[n];
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)Synteza.Fs;
            bool wl = t < 0.32 || t > 0.45 && t < 0.77;
            if (!wl) continue;
            double faza = t * 600 % 1;
            double v = (faza < 0.5 ? 1 : -1) * 0.25 + Math.Sin(2 * Math.PI * 1200 * t) * 0.1;
            s[i] = (float)(v * (0.7 + 0.3 * Math.Sin(2 * Math.PI * 50 * t)));
        }
        return s;
    }

    /// <summary>Silnik wycieraczek: buczenie z cyklem ruchu pióra (1 s pętla).</summary>
    static float[] SilnikWycieraczek()
    {
        int n = Synteza.Fs;
        var s = new float[n];
        var los = new Random(8);
        double lp = 0;
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)Synteza.Fs;
            lp += (los.NextDouble() * 2 - 1 - lp) * 0.05;
            double cykl = 0.6 + 0.4 * Math.Abs(Math.Sin(Math.PI * t));
            s[i] = (float)((Math.Sin(2 * Math.PI * 95 * t) * 0.15 + Math.Sin(2 * Math.PI * 190 * t) * 0.06 + lp * 0.5) * cykl);
        }
        return s;
    }

    partial class Rysunek : Control
    {
        public float? Pdi; public bool PdiCel;
        public bool Celownik; public string CelownikTekst = ""; public float Pdi2;

        public override void _Draw()
        {
            var r = GetViewportRect().Size;
            var font = ThemeDB.FallbackFont;
            if (Pdi is float p)
            {   // zegar P.D.I.: tarcza z kreskami, wskazówka w lewo/prawo
                var c = new Vector2(r.X * 0.5f - 230, r.Y - 70);
                DrawCircle(c, 42, new Color(0.08f, 0.08f, 0.07f, 0.9f));
                DrawArc(c, 42, 0, Mathf.Tau, 48, new Color(0.6f, 0.6f, 0.55f), 2);
                for (int i = -4; i <= 4; i++)
                {
                    float a = -Mathf.Pi / 2 + i * 0.2f;
                    DrawLine(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 32, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (i == 0 ? 22 : 27), new Color(0.9f, 0.9f, 0.8f), i == 0 ? 3 : 1.5f);
                }
                float k = -Mathf.Pi / 2 + (PdiCel ? p : 0) * 0.8f;
                DrawLine(c, c + new Vector2(Mathf.Cos(k), Mathf.Sin(k)) * 34, new Color(1f, 0.95f, 0.75f), 3);
                DrawCircle(c, 4, new Color(0.3f, 0.3f, 0.3f));
                DrawString(font, c + new Vector2(-22, 22), "P.D.I.", HorizontalAlignment.Left, -1, 12, new Color(0.85f, 0.85f, 0.75f));
            }
            if (Celownik)
            {   // siatka celownika: krzyż z podziałką, linia dryfu pod kątem poprawki
                var c = r / 2;
                var kol = new Color(1f, 0.55f, 0.2f, 0.9f);
                DrawLine(c - new Vector2(r.X * 0.35f, 0), c - new Vector2(18, 0), kol, 1.5f);
                DrawLine(c + new Vector2(18, 0), c + new Vector2(r.X * 0.35f, 0), kol, 1.5f);
                DrawLine(c - new Vector2(0, r.Y * 0.4f), c - new Vector2(0, 18), kol, 1.5f);
                DrawLine(c + new Vector2(0, 18), c + new Vector2(0, r.Y * 0.4f), kol, 1.5f);
                for (int i = -5; i <= 5; i++) if (i != 0) DrawLine(c + new Vector2(i * 40, -5), c + new Vector2(i * 40, 5), kol, 1);
                DrawArc(c, 10, 0, Mathf.Tau, 24, kol, 1.5f);
                float kat = Pdi2 * 0.3f;
                DrawLine(c + new Vector2(Mathf.Sin(kat), -Mathf.Cos(kat)) * 220, c + new Vector2(-Mathf.Sin(kat), Mathf.Cos(kat)) * 220, new Color(0.4f, 1f, 0.5f, 0.6f), 1);
                // okrągła przysłona okularu
                DrawArc(c, r.Y * 0.47f, 0, Mathf.Tau, 96, new Color(0, 0, 0, 0.85f), r.Y * 0.12f);
                DrawString(font, new Vector2(20, r.Y - 24), CelownikTekst, HorizontalAlignment.Left, r.X - 40, 16, new Color(1f, 0.9f, 0.65f));
            }
        }
    }
}
