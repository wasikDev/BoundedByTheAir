// Stanowisko radarzysty w grze: STATION_RADAR.glb (GPT RADARZYSTA v04 po porządkach v10, zastępca do czasu researchu).
// Konsola patrzy do tyłu (+s, w stronę fotela), pivoty z obrotem −90° wokół pionu: lokalne X = normalna panelu
// (oś pokręteł), lokalne Z = −X świata (oś dźwigienek). Obrazy PPI i A rysuje shader na krążkach przed szybkami ekranów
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

    const string ShaderEkranu = @"
shader_type spatial;
render_mode unshaded, cull_disabled;
uniform float tryb = 0.0;          // 0 = PPI, 1 = wskaźnik A
uniform float wlaczony = 0.0;      // jasność 0..1
uniform float nadaje = 0.0;
uniform float wzm = 0.5;
uniform float omiat = 0.0;         // rad, 0 = dziób, w prawo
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
float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
void fragment() {
    vec2 p = UV * 2.0 - 1.0; p.y = -p.y;
    float r = length(p);
    if (r > 1.0) discard;
    vec3 kol = vec3(1.0, 0.62, 0.18);
    float tlo = 0.04;
    float jas = 0.0;
    float d = r * zakres_m;
    float szum = hash(floor(p * 90.0) + floor(czas * 8.0));
    if (tryb < 0.5) {
        float th = atan(p.x, p.y);
        float wiek = mod(omiat - th, 6.2831853) / 6.2831853;
        float poswiata = exp(-wiek * 5.0);
        float pierscien = smoothstep(wys_m * 0.9, wys_m * 1.15, d);              // brak ech bliżej niż wysokość
        float klutter = wzm * 1.6 * exp(-d / max(wys_m * (7.0 - poch * 0.5), 300.0)) * pierscien * (0.45 + 0.8 * szum);
        float echo = baza_sila * exp(-pow(length(p - baza_r * vec2(sin(baza_az), cos(baza_az))) / 0.035, 2.0));
        echo += cel_sila * exp(-pow(length(p - cel_r * vec2(sin(cel_az), cos(cel_az))) / 0.022, 2.0));
        float linia = (1.0 - smoothstep(0.0, 0.012, wiek)) * 0.5;
        jas = nadaje * (poswiata * (klutter + echo + wzm * 0.06 * szum) + linia);
    } else {
        float x = UV.x;
        float y = 1.0 - UV.y;
        float trawa = nadaje * wzm * 0.08 * szum * exp(-x * 2.0);
        float podst = 0.32 + trawa;
        float ech = nadaje * (baza_sila * 0.5 * exp(-pow((x - baza_r) / 0.02, 2.0)) + cel_sila * 0.4 * exp(-pow((x - cel_r) / 0.012, 2.0)));
        float linia = 1.0 - smoothstep(0.004, 0.012, abs(y - podst - ech));
        jas = linia * 0.8;
    }
    vec3 c = kol * (tlo + jas) * wlaczony;
    ALBEDO = c;
    EMISSION = c * 1.5;
}";

    ShaderMaterial? ekranPpi, ekranA;
    float omiatanie;

    void ZbudujRadar()
    {
        var sh = new Shader { Code = ShaderEkranu };
        ekranPpi = new ShaderMaterial { Shader = sh };
        ekranA = new ShaderMaterial { Shader = sh };
        ekranA.SetShaderParameter("tryb", 1.0f);
        // środki szybek (x, h, s) i promienie z siatki RADAR_glass; krążek 3 mm przed szybką, w stronę radarzysty (+s)
        Dodaj(ekranPpi, new Vector3(-0.7755f, 3.2155f, 4.617f), 0.0625f);
        Dodaj(ekranA, new Vector3(-0.5835f, 3.2315f, 4.607f), 0.028f);

        void Dodaj(ShaderMaterial m, Vector3 p, float r)
        {
            var mi = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2 * r, 2 * r) }, MaterialOverride = m, Position = p, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(mi);
        }
    }

    void PokazRadar(float[] t, StanKabiny k, double dt)
    {
        if (ekranPpi == null || ekranA == null || t.Length < Tel.Ile) return;
        float grz = t[Tel.RadarGrzanie];
        bool nad = t[Tel.RadarNadaje] > 0.5f;
        float jasn = k.W[Kabina.I("RADAR_JASN")];
        float wl = grz > 0.3f ? Mathf.Clamp((grz - 0.3f) / 0.7f, 0, 1) * (0.25f + 0.9f * jasn) : 0;
        if (nad && k.Wl(Kabina.I("RADAR_ANT"))) omiatanie = (omiatanie + (float)dt * Mathf.Tau * 6f / 60f) % Mathf.Tau;   // 6 obr/min
        float zakres = Kabina.ZakresyRadaru[k.Poz(Kabina.I("RADAR_ZAKRES"))] * 1852f;
        bool beacon = k.Wl(Kabina.I("RADAR_TRYB"));
        float odl = t[Tel.BazaOdl];
        float stroj = Mathf.Exp(-Mathf.Pow((k.W[Kabina.I("RADAR_STROJ")] - (beacon ? 0.62f : 0.30f)) / 0.12f, 2));
        // statki bazy: echo do ok. 25 Mm; radiolatarnia radarowa (BEACON): do ok. 100 Mm, mocno
        float zasieg = beacon ? 185000f : 46000f;
        float sila = Mathf.Clamp(1.3f - odl / zasieg, 0, 1) * stroj * (beacon ? 1.6f : 1.0f) * (0.4f + k.W[Kabina.I("RADAR_WZM")]);
        float br = odl / zakres;
        if (br > 1) sila = 0;
        foreach (var m in new[] { ekranPpi, ekranA })
        {
            m.SetShaderParameter("wlaczony", wl);
            m.SetShaderParameter("nadaje", nad ? 1.0f : 0.0f);
            m.SetShaderParameter("wzm", beacon ? 0.15f : k.W[Kabina.I("RADAR_WZM")]);
            m.SetShaderParameter("zakres_m", zakres);
            m.SetShaderParameter("wys_m", Mathf.Max(t[Tel.NadWoda], 3));
            m.SetShaderParameter("poch", k.W[Kabina.I("RADAR_POCH")]);
            m.SetShaderParameter("baza_r", br);
            m.SetShaderParameter("baza_az", Mathf.DegToRad(t[Tel.BazaNam]));
            m.SetShaderParameter("czas", t[Tel.Zegar]);
        }
        // na PPI echo jaśnieje tylko, gdy wiązka przechodzi przez bazę (poświata w shaderze); na A — gdy antena patrzy na bazę
        float roznica = Mathf.Abs(Mathf.Wrap(omiatanie - Mathf.DegToRad(t[Tel.BazaNam]), -Mathf.Pi, Mathf.Pi));
        ekranPpi.SetShaderParameter("baza_sila", sila);
        ekranA.SetShaderParameter("baza_sila", sila * Mathf.Exp(-roznica * roznica / 0.02f));
        ekranPpi.SetShaderParameter("omiat", omiatanie);
        // okręt z misji: tylko w SEARCH, w zasięgu horyzontu radarowego (antena na wysokości lotu, nadbudówka ~15 m)
        float co = t[Tel.CelOdl];
        float horyzont = Mathf.Min(55000f, 4120f * (Mathf.Sqrt(Mathf.Max(t[Tel.NadWoda], 2)) + Mathf.Sqrt(15f)));
        float cs = beacon || co > horyzont || co / zakres > 1 ? 0 : Mathf.Clamp(1.2f - co / horyzont, 0.15f, 1) * Mathf.Exp(-Mathf.Pow((k.W[Kabina.I("RADAR_STROJ")] - 0.30f) / 0.12f, 2)) * (0.3f + k.W[Kabina.I("RADAR_WZM")]);
        float rc = Mathf.Abs(Mathf.Wrap(omiatanie - Mathf.DegToRad(t[Tel.CelNam]), -Mathf.Pi, Mathf.Pi));
        foreach (var m in new[] { ekranPpi, ekranA }) { m.SetShaderParameter("cel_r", co / zakres); m.SetShaderParameter("cel_az", Mathf.DegToRad(t[Tel.CelNam])); }
        ekranPpi.SetShaderParameter("cel_sila", cs);
        ekranA.SetShaderParameter("cel_sila", cs * Mathf.Exp(-rc * rc / 0.02f));
    }
}
