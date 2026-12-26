// Obraz widziany oczami rannego (od 2026-12-22): cios (szarpnięcie obrazu), ból (przyciemnione, tętniące brzegi), utrata krwi (szarzeje,
// zwęża się), przeciążenie (tunel), omdlenie (powieki się zamykają, ciemno) i przebudzenie (rozmazane, powoli się wyostrza).
// Do tego bicie serca i przytłumiony dźwięk. Warstwa pod napisami HUD; u zdrowego niewidoczna, więc nic nie kosztuje.
// Wszystkie wartości są zgadnięte — do oceny w grze.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class RanyEkran : CanvasLayer
{
    const string Kod = @"shader_type canvas_item;
uniform sampler2D ekran : hint_screen_texture, repeat_disable, filter_linear_mipmap;
uniform float szarosc; uniform float bol; uniform float tunel; uniform float powieki; uniform float rozmycie; uniform float ciemno; uniform float cios; uniform float tetno;
void fragment() {
    vec2 u = SCREEN_UV, p = u - 0.5;
    float r = length(p * vec2(1.0, 0.8)) * 1.6;
    float lod = clamp(rozmycie * (1.2 + 2.0 * r) + cios * 3.0, 0.0, 5.0);
    vec2 dw = vec2(0.012 * max(rozmycie - 0.5, 0.0) + 0.02 * cios, 0.0);
    vec3 k = 0.5 * (textureLod(ekran, u + dw, lod).rgb + textureLod(ekran, u - dw, lod).rgb);
    k = mix(k, vec3(dot(k, vec3(0.3, 0.59, 0.11))), clamp(szarosc, 0.0, 1.0));
    k = pow(k, vec3(1.0 + 0.5 * szarosc)) * (1.0 - 0.2 * szarosc);
    float brzeg = smoothstep(0.45, 1.05, r);
    k = mix(k, k * vec3(0.45, 0.10, 0.08), brzeg * clamp(bol * (0.65 + 0.35 * tetno), 0.0, 1.0));
    float prom = mix(1.5, 0.05, clamp(tunel, 0.0, 1.0));
    k *= 1.0 - smoothstep(prom, prom + 0.45, r);
    float otw = mix(0.75, -0.12, clamp(powieki, 0.0, 1.0)) - 0.22 * p.x * p.x * 4.0 * powieki;
    k *= 1.0 - smoothstep(otw, otw + 0.10, abs(p.y));
    k *= 1.0 - clamp(ciemno, 0.0, 1.0);
    COLOR = vec4(k, 1.0);
}";
    ColorRect pole = null!; ShaderMaterial mat = null!;
    AudioStreamPlayer serce = null!; AudioEffectLowPassFilter filtr = null!; int filtrNr;
    double cios, tunel, powieki, ciemno, szarosc, bol, rozmycie, faza, tetno;
    int poprzRany; bool bylSprawny = true;
    /// <summary>Szarpnięcie głowy po trafieniu, rad (dodaje Gra.PrzechylKamery).</summary>
    public float Kopniecie => (float)(cios * cios * 0.12);

    public override void _Ready()
    {
        Layer = 0;
        mat = new ShaderMaterial { Shader = new Shader { Code = Kod } };
        pole = new ColorRect { Material = mat, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        pole.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(pole);
        serce = new AudioStreamPlayer { Stream = Bicie(), Bus = Ustawienia.SzynaEfekty };
        AddChild(serce);
        filtr = new AudioEffectLowPassFilter { CutoffHz = 20000 };
        AudioServer.AddBusEffect(0, filtr);
        filtrNr = AudioServer.GetBusEffectCount(0) - 1;
        AudioServer.SetBusEffectEnabled(0, filtrNr, false);
    }

    /// <summary>Dwa głuche uderzenia (synteza): 55 i 48 Hz z szybkim wybrzmieniem.</summary>
    static AudioStreamWav Bicie()
    {
        const int fs = 22050; int n = (int)(fs * 0.5);
        var d = new byte[n * 2];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / fs, v = 0;
            foreach (var (t0, f, a) in new[] { (0.0, 55.0, 0.8), (0.24, 48.0, 0.55) })
                if (t > t0) { double x = t - t0; v += a * Math.Sin(2 * Math.PI * f * x) * Math.Exp(-x * 22) * Math.Min(1, x / 0.008); }
            short s = (short)(Math.Clamp(v, -1, 1) * 30000);
            d[2 * i] = (byte)s; d[2 * i + 1] = (byte)(s >> 8);
        }
        return new AudioStreamWav { Data = d, Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = fs };
    }

    public void Aktualizuj(ZdrowieZalogi z, bool oczy, double dt, Dzwiek dzwiek, double strach = 0)
    {
        int suma = 0; foreach (var r in z.Rana) suma += r;
        if (suma > poprzRany && !z.Zabity) { cios = Math.Min(1, 0.45 + 0.2 * (suma - poprzRany)); dzwiek.Efekt("upadek_stek", 0.8); }
        poprzRany = suma;
        double ku(double x, double cel, double tau) => x + (cel - x) * Math.Min(1, dt / tau);
        bool spi = z.Nieprzytomny;
        if (bylSprawny && spi) rozmycie = 1;
        bylSprawny = !spi;
        cios = Math.Max(0, cios - dt / 0.45);
        double ubytek = Math.Clamp((1 - z.Krew) / 0.4, 0, 1);
        szarosc = ku(szarosc, z.Zabity ? 0.9 : Math.Max(Math.Max(0.8 * ubytek, 0.6 * z.Zimno), Math.Min(1, 1.3 * z.Zamroczenie)), 0.5);
        bol = ku(bol, z.Zabity ? 0 : z.Bol, 0.4);
        tunel = ku(tunel, spi ? 1 : z.Zabity ? 0.25 : Math.Max(Math.Max(0.35 * ubytek, 0.35 * z.Zimno), 0.9 * z.Zamroczenie), spi ? 0.9 : 1.2);
        powieki = ku(powieki, spi ? 1 : 0, spi ? 0.45 : 1.4);          // zamykają się szybko, otwierają powoli
        ciemno = ku(ciemno, spi ? 0.985 : 0, spi ? 1.0 : 0.8);
        rozmycie = ku(rozmycie, spi ? 1.6 : z.Zabity ? 0.3 : 0.22 * ubytek + 0.25 * Math.Max(0, z.Bol - 0.4) + 0.12 * Math.Min(1.5, z.Morfina) + 0.25 * Math.Max(0, z.Zimno - 0.4), spi ? 0.5 : 3.0);
        // serce: 70–150 uderzeń/min; słychać od wyraźnego bólu, ubytku krwi albo strachu (ciszej)
        double sila = z.Zabity ? 0 : Math.Clamp(Math.Max(Math.Max(ubytek, (z.Bol - 0.3) * 1.3), Math.Max(z.Zamroczenie, spi ? 0.7 : 0)), 0, 1);
        if (!z.Zabity) sila = Math.Max(sila, 0.45 * Math.Clamp((strach - 0.35) / 0.5, 0, 1));
        faza += dt * (spi ? 0.9 : 1.2 + 1.3 * sila);
        if (faza >= 1) { faza -= Math.Floor(faza); if (sila > 0.12) { serce.VolumeDb = (float)(-22 + 20 * sila); serce.Play(); tetno = 1; } }
        tetno = Math.Max(0, tetno - dt / 0.5);
        double przytl = Math.Max(ciemno, Math.Max(cios * 0.7, 0.5 * Math.Max(ubytek - 0.4, 0)));
        AudioServer.SetBusEffectEnabled(0, filtrNr, przytl > 0.02);
        filtr.CutoffHz = (float)(20000 * Math.Pow(450.0 / 20000, przytl));

        bool widac = oczy && Math.Max(Math.Max(cios, szarosc), Math.Max(Math.Max(bol, tunel), Math.Max(ciemno, rozmycie))) > 0.01;
        pole.Visible = widac;
        if (!widac) return;
        foreach (var (n, v) in new[] { ("szarosc", szarosc), ("bol", bol), ("tunel", tunel), ("powieki", powieki), ("rozmycie", rozmycie), ("ciemno", ciemno), ("cios", cios), ("tetno", tetno) })
            mat.SetShaderParameter(n, (float)v);
    }
}
