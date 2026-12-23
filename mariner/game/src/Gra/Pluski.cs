// Pociski w wodzie (2026-12-23): każdy stawia wąski, postrzępiony słup, który wyskakuje z prędkością potrzebną na swoją wysokość,
// pochyla się w stronę lotu pocisku, opada jako mgła i zostawia na wodzie krążek piany. Wysokości zgadnięte z filmów i opisów
// ostrzału z powietrza: .50 ok. 3,2 m, 7,7 mm 1,3 m, 20 mm 4,5 m. Jeden MultiMesh liczony w shaderze zamiast węzła cząstek na pocisk
// (dawniej limit 40 naraz, a wszystkie rozbryzgi były jednakową kulką piany świecącą w nocy).
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Pluski : MultiMeshInstance3D
{
    const int Max = 1800;
    readonly Random los = new(29);
    ShaderMaterial mat = null!;
    int nr;
    double teraz;

    public Pluski()
    {
        mat = new ShaderMaterial { Shader = new Shader { Code = Kod } };
        mat.SetShaderParameter("szum", Czastki.Szum());
        Multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, InstanceCount = Max, VisibleInstanceCount = 0,
            Mesh = new QuadMesh { Size = Vector2.One, Material = mat }, CustomAabb = new Aabb(Vector3.One * -1e6f, Vector3.One * 2e6f),
        };
        CastShadow = ShadowCastingSetting.Off;
    }

    float R() => (float)los.NextDouble();

    /// <summary>Wysokość słupa (m) dla Pocisk.Rodzaj: energia rośnie ok. 1 : 5 : 8 (7,7 mm, .50, 20 mm), wysokość wolniej.</summary>
    public static float Wysokosc(byte rodzaj) => rodzaj switch { 1 => 4.5f, 3 => 5.2f, 2 => 1.3f, _ => 3.2f };

    void Element(float rodzaj, Vector3 p, Vector3 os, float wys, float szer, float czas)
    {
        int j = nr++ % Max;
        Multimesh.SetInstanceTransform(j, new Transform3D(new Basis(os, new Vector3((float)teraz, czas, 0), new Vector3(wys, szer, 0)), p));
        Multimesh.SetInstanceCustomData(j, new Color(rodzaj, R(), R(), 0));
    }

    /// <summary>p: miejsce na wodzie (układ rodzica), v: prędkość pocisku. Zwraca oś słupa.</summary>
    public Vector3 Plusk(Vector3 p, Vector3 v, float wys)
    {
        var poziom = new Vector3(v.X, 0, v.Z) / Mathf.Max(v.Length(), 1);   // im płycej wchodzi, tym mocniej niesie wodę do przodu
        float H = wys * (0.7f + 0.6f * R());
        float T(float h) => 2 * Mathf.Sqrt(2 * h / 9.81f);
        Vector3 L(float s) => new((R() - 0.5f) * s, 0, (R() - 0.5f) * s);
        var os = (Vector3.Up + poziom * 0.35f + L(0.12f)).Normalized();
        Element(0, p, os, H, H * 0.22f, T(H));
        for (int i = 0; i < 2; i++) { float h = H * (0.4f + 0.35f * R()); Element(0, p, (Vector3.Up + poziom * 0.55f + L(0.8f)).Normalized(), h, h * 0.28f, T(h)); }
        Element(0, p, Vector3.Up, H * 0.22f, H * 0.42f, T(H * 0.22f) * 1.3f);          // korona u podstawy
        Element(1, p, os, H * 0.75f, H * 0.5f, T(H) * 1.5f);                           // mgła, gdy słup opada
        Element(2, p + Vector3.Up * 0.06f, Vector3.Up, H * 0.5f, 0, 2.2f + 1.5f * R());   // piana na wodzie
        Multimesh.VisibleInstanceCount = Math.Min(nr, Max);
        return os;
    }

    public void Krok(double dt, float dzien)
    {
        teraz += dt;
        mat.SetShaderParameter("teraz", (float)teraz);
        mat.SetShaderParameter("noc", 1 - dzien);
    }

    const string Kod = """
shader_type spatial;
render_mode cull_disabled, depth_draw_never, shadows_disabled, specular_disabled, diffuse_lambert_wrap;
uniform sampler2D szum : filter_linear_mipmap, repeat_enable;
uniform float teraz = 0.0;
uniform float noc = 0.0;
varying flat vec4 dane;      // rodzaj, wiek 0..1, dwa ziarna
void vertex() {
    vec3 p = MODEL_MATRIX[3].xyz, os = MODEL_MATRIX[0].xyz;
    float t = teraz - MODEL_MATRIX[1].x, czas = MODEL_MATRIX[1].y;
    float wys = MODEL_MATRIX[2].x, szer = MODEL_MATRIX[2].y;
    float daleko = clamp(distance(INV_VIEW_MATRIX[3].xyz, p) * 0.0022, 1.0, 2.2);   // z ponad 450 m rysowane większe, żeby strzelec widział, gdzie bije (zgadnięte)
    wys *= daleko; szer *= daleko;
    float s = t / czas, rodzaj = INSTANCE_CUSTOM.x;
    dane = vec4(rodzaj, clamp(s, 0.0, 1.0), INSTANCE_CUSTOM.y, INSTANCE_CUSTOM.z);
    vec3 dk = normalize(INV_VIEW_MATRIX[3].xyz - p);
    vec3 w;
    if (rodzaj < 0.5) {                     // słup: rzut pionowy, 4h·s(1−s)
        vec3 bok = cross(os, dk); bok = length(bok) > 0.05 ? normalize(bok) : INV_VIEW_MATRIX[0].xyz;
        float h = wys * 4.0 * s * (1.0 - s);
        w = p + os * h * (0.5 + VERTEX.y) + bok * VERTEX.x * szer * (0.6 + 1.6 * s);
        NORMAL = normalize(dk * 0.35 + vec3(0.0, 1.0, 0.0) + bok * VERTEX.x * 0.8);   // mgła wodna rozprasza światło: jasna z każdej strony
    } else if (rodzaj < 1.5) {              // mgła
        float r = szer * (0.5 + 1.3 * sqrt(s));
        w = p + os * wys * (0.45 + 0.35 * s - 0.4 * s * s) + (INV_VIEW_MATRIX[0].xyz * VERTEX.x + INV_VIEW_MATRIX[1].xyz * VERTEX.y) * r * 2.0;
        NORMAL = normalize(dk * 0.35 + vec3(0.0, 1.0, 0.0));
    } else {                                // piana leży na wodzie
        float r = wys * (0.35 + 0.9 * (1.0 - exp(-3.0 * s)));
        w = p + vec3(VERTEX.x, 0.0, VERTEX.y) * r * 2.0;
        NORMAL = vec3(0.0, 1.0, 0.0);
    }
    if (t < 0.0 || s > 1.0) w = INV_VIEW_MATRIX[3].xyz + INV_VIEW_MATRIX[2].xyz * 10.0;   // za kamerą
    VERTEX = w;
    MODELVIEW_MATRIX = VIEW_MATRIX;
    MODELVIEW_NORMAL_MATRIX = mat3(VIEW_MATRIX);
}
void fragment() {
    if (!FRONT_FACING) NORMAL = -NORMAL;   // cull_disabled odwraca normalne tylnej strony, a tu liczą się same
    float s = dane.y, a;
    vec2 q = UV * 2.0 - 1.0;
    if (dane.x < 0.5) {
        float v = 1.0 - UV.y;
        float n = texture(szum, vec2(UV.x * 1.1 + dane.z * 7.1, v * 0.35 - s * 0.35 + dane.w * 3.7)).r;     // długie, pionowe strugi
        float n2 = texture(szum, vec2(UV.x * 2.6 + dane.w * 5.3, v * 2.4 - s * 0.9 + dane.z * 2.3)).r;       // krople
        float prof = (mix(0.42, 0.30, v) + 0.35 * exp(-v * 7.0)) * (0.2 + 1.0 * n + 0.7 * n2) * sqrt(max(0.0, 1.0 - v * v));   // słup, nie stożek: rozlany u podstawy, zaokrąglony czub
        a = 1.0 - smoothstep(prof * 0.45, prof, abs(q.x + (n - 0.5) * 0.35 * v));
        a *= 1.0 - smoothstep(0.35 + 0.8 * n2, 0.55 + 0.8 * n2, v);
        a *= smoothstep(s * 0.95 - 0.30, s * 0.95 + 0.05, n2 * 0.75 + 0.35 * (1.0 - v));                    // rwie się na krople, gdy opada
        a *= 0.92 * (1.0 - smoothstep(0.75, 1.0, s));
    } else if (dane.x < 1.5) {
        float n = texture(szum, UV * 0.5 + dane.zw * 5.0).r;
        a = (1.0 - smoothstep(0.1, 1.0, length(q) + (0.5 - n) * 0.7)) * 0.22 * smoothstep(0.05, 0.35, s) * (1.0 - s);
    } else {
        float r = length(q);
        float n = texture(szum, UV * 0.8 + dane.zw * 5.0).r;
        float krag = 1.0 - smoothstep(0.0, 0.35, abs(r - 0.62) + (0.5 - n) * 0.5);
        float srodek = (1.0 - smoothstep(0.1, 0.6, r)) * (1.0 - s);
        a = clamp(krag * 0.7 + srodek, 0.0, 1.0) * smoothstep(s - 0.25, s + 0.15, n + 0.1) * (1.0 - smoothstep(0.85, 1.0, r)) * 0.75 * (1.0 - s);
    }
    EMISSION = vec3(0.012, 0.020, 0.034) * noc;   // poświata nieba: bez niej piana w nocy była ciemniejsza od morza, które odbija niebo
    ALBEDO = vec3(0.90, 0.94, 0.96);
    ROUGHNESS = 1.0;
    ALPHA = clamp(a, 0.0, 1.0);
}
""";
}
