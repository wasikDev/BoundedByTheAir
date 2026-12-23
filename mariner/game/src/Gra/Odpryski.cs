// Odpryski po trafieniach (2026-12-23): iskry, strzępy blachy i krople. Każdy leci własnym torem policzonym w shaderze z prędkości
// początkowej (pocisk + prędkość trafionego samolotu), oporu powietrza i ciążenia, więc snop pokazuje kierunek i siłę uderzenia.
// Jeden MultiMesh na wszystkie, koszt CPU tylko przy dodawaniu. Dwa egzemplarze: w kotwicy świata (na zewnątrz) i w układzie
// modelu (wnętrze kadłuba leci razem z nami).
using System;
using Godot;

namespace Mariner.Gra;

public partial class Odpryski : MultiMeshInstance3D
{
    public const float Iskra = 0, Blaszka = 1, Kropla = 2;
    const int Max = 1500;
    readonly Random los = new(23);
    ShaderMaterial mat = null!;
    int nr;
    double teraz;

    public Odpryski()
    {
        mat = new ShaderMaterial { Shader = new Shader { Code = Kod } };
        Multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, InstanceCount = Max, VisibleInstanceCount = 0,
            Mesh = new QuadMesh { Size = Vector2.One, Material = mat }, CustomAabb = new Aabb(Vector3.One * -1e6f, Vector3.One * 2e6f),
        };
        CastShadow = ShadowCastingSetting.Off;
    }

    float R() => (float)los.NextDouble();
    public Vector3 Losowy()
    {
        float z = R() * 2 - 1, a = R() * Mathf.Tau, r = Mathf.Sqrt(1 - z * z);
        return new Vector3(r * Mathf.Cos(a), z, r * Mathf.Sin(a));
    }

    /// <summary>Snop: ile odprysków z punktu p (układ rodzica), wokół osi (rozrzut 0 = prosto, 1 = półkula), z prędkością vMin–vMax ponad vBaza;
    /// opór (1/s) hamuje do prędkości powietrza (0).</summary>
    public void Snop(float rodzaj, int ile, Vector3 p, Vector3 os, float rozrzut, float vMin, float vMax, Vector3 vBaza, float opor, float zycieMin, float zycieMax, float rozmMin, float rozmMax)
    {
        for (int i = 0; i < ile; i++)
        {
            var k = (os + Losowy() * rozrzut).Normalized();
            float s = R(); s *= s;   // dużo wolnych, kilka bardzo szybkich
            var v = vBaza + k * Mathf.Lerp(vMin, vMax, s);
            int j = nr++ % Max;
            Multimesh.SetInstanceTransform(j, new Transform3D(new Basis(v, Vector3.Zero, new Vector3((float)teraz, Mathf.Lerp(rozmMin, rozmMax, R()), opor * (0.7f + 0.6f * R()))), p));
            Multimesh.SetInstanceCustomData(j, new Color(Mathf.Lerp(zycieMin, zycieMax, R()), rodzaj, R(), 0));
        }
        Multimesh.VisibleInstanceCount = Math.Min(nr, Max);
    }

    /// <summary>Co klatkę: czas, pora dnia, prędkość obserwatora w świecie (smużka iskry to jej droga względem oka).</summary>
    public void Krok(double dt, float dzien, Vector3 vOka)
    {
        teraz += dt;
        mat.SetShaderParameter("teraz", (float)teraz);
        mat.SetShaderParameter("dzien", dzien);
        mat.SetShaderParameter("v_oka", vOka);
        mat.SetShaderParameter("odwrot", GlobalBasis.Inverse());
    }

    const string Kod = """
shader_type spatial;
render_mode unshaded, blend_premul_alpha, cull_disabled, depth_draw_never, shadows_disabled;
uniform float teraz = 0.0;
uniform float dzien = 1.0;
uniform vec3 v_oka = vec3(0.0);
uniform mat3 odwrot = mat3(1.0);      // układ rodzica: kolumna Z niesie liczby, nie kierunek
varying flat vec4 dane;                // rodzaj, wiek 0..1, ziarno, połysk
void vertex() {
    vec3 v0 = MODEL_MATRIX[0].xyz;
    vec3 par = odwrot * MODEL_MATRIX[2].xyz;
    float t = teraz - par.x, zycie = INSTANCE_CUSTOM.x, k = max(par.z, 0.05);
    float rodzaj = INSTANCE_CUSTOM.y, z = INSTANCE_CUSTOM.z;
    float e = exp(-k * t);
    vec3 g = vec3(0.0, -9.81, 0.0);
    vec3 p = MODEL_MATRIX[3].xyz + v0 * (1.0 - e) / k + g / k * (t - (1.0 - e) / k);
    vec3 v = v0 * e + g * (1.0 - e) / k - v_oka;
    vec3 dk = INV_VIEW_MATRIX[3].xyz - p;
    float odl = length(dk); dk /= max(odl, 1e-3);
    float piks = odl * 2.0 / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y);
    dane = vec4(rodzaj, clamp(t / zycie, 0.0, 1.0), z, 1.0);
    vec3 w;
    if (rodzaj > 0.5 && rodzaj < 1.5) {                       // strzęp blachy koziołkuje i błyska
        float a = z * 40.0 + t * (12.0 + 25.0 * z), b = z * 17.0 + t * (9.0 + 21.0 * fract(z * 7.0));
        vec2 q = vec2(VERTEX.x, VERTEX.y * (0.15 + 0.85 * abs(cos(b))));
        q = vec2(q.x * cos(a) - q.y * sin(a), q.x * sin(a) + q.y * cos(a)) * max(par.y, 1.2 * piks);
        w = p + INV_VIEW_MATRIX[0].xyz * q.x + INV_VIEW_MATRIX[1].xyz * q.y;
        dane.w = pow(abs(cos(b + 0.6)), 12.0);
    } else {                                                  // iskra i kropla: smużka wzdłuż ruchu względem oka
        float dl = clamp(length(v) * (rodzaj < 0.5 ? 0.014 : 0.02), par.y, rodzaj < 0.5 ? 0.9 : 0.5);
        vec3 kier = normalize(v + vec3(0.0, 1e-3, 0.0));
        vec3 bok = cross(kier, dk);
        float pop = length(bok);
        bok = pop > 0.02 ? bok / pop : INV_VIEW_MATRIX[0].xyz;
        float sz = max(par.y, 1.6 * piks);
        w = p + bok * VERTEX.x * sz + kier * VERTEX.y * max(dl, sz);
    }
    POSITION = t < 0.0 || t > zycie ? vec4(2.0, 2.0, 2.0, 1.0) : PROJECTION_MATRIX * VIEW_MATRIX * vec4(w, 1.0);
}
float hasz(float x) { return fract(sin(x * 91.7) * 4371.3); }
void fragment() {
    vec2 q = UV * 2.0 - 1.0;
    float wiek = dane.y;
    if (dane.x < 0.5) {
        float a = exp(-q.x * q.x * 5.0) * (1.0 - smoothstep(0.4, 1.0, abs(q.y))) * (1.0 - smoothstep(0.55, 1.0, wiek));
        vec3 c = mix(vec3(1.0, 0.62, 0.22), vec3(1.0, 0.22, 0.03), smoothstep(0.0, 0.6, wiek));
        ALBEDO = c * a * mix(2.2, 2.6, dzien);
        ALPHA = a * 0.8;
    } else if (dane.x < 1.5) {
        float k = atan(q.y, q.x) * 0.955 + 3.0;                // nieregularny wielokąt, inny dla każdego strzępu
        float i = floor(k), f = fract(k);
        float r = mix(0.35 + 0.6 * hasz(i + dane.z * 57.0), 0.35 + 0.6 * hasz(mod(i + 1.0, 6.0) + dane.z * 57.0), f);
        if (length(q) > r) discard;
        float gasnie = 1.0 - smoothstep(0.85, 1.0, wiek);
        vec3 c = mix(vec3(0.10, 0.13, 0.17), vec3(0.34, 0.35, 0.36), step(0.4, hasz(dane.z * 13.0))) + dane.w * 0.75;   // farba albo goła blacha
        ALBEDO = c * mix(0.04, 1.0, dzien) * gasnie;
        ALPHA = gasnie;
    } else {
        float a = exp(-dot(q, q) * 3.0) * (1.0 - smoothstep(0.6, 1.0, wiek)) * 0.75;
        ALBEDO = vec3(0.86, 0.91, 0.95) * mix(0.05, 0.95, dzien) * a;
        ALPHA = a;
    }
}
""";
}
