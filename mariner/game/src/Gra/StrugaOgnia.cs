// Struga ognia za palącym się silnikiem albo zbiornikiem (2026-12-22): kilka płatów wzdłuż strugi, zawsze zwróconych do kamery,
// z płomieniem liczonym w shaderze (szum płynący do tyłu rozrywa brzegi i koniec). Leci z samolotem.
// Wcześniej setki cząstek z twardą teksturą języka — wyglądało jak pęk słomy. Długość i jasność zgadnięte.
using Godot;

namespace Mariner.Gra;

public partial class StrugaOgnia : Node3D
{
    static ShaderMaterial? mat;
    float sila = -1;

    /// <summary>ile płatów na okręgu o promieniu r (wokół osi lotu), każdy szer × dl metrów; początek w Position, struga w +Z.</summary>
    public StrugaOgnia(int ile, float r, float szer, float dl)
    {
        if (mat == null)
        {
            mat = new ShaderMaterial { Shader = new Shader { Code = Kod } };
            mat.SetShaderParameter("szum", Czastki.Szum());
        }
        for (int i = 0; i < ile; i++)
        {
            float k = Mathf.Tau * (i + 0.5f) / ile, d = dl * (0.8f + 0.35f * (i * 0.618f % 1));
            var m = new MeshInstance3D
            {
                Mesh = new QuadMesh { Size = Vector2.One, Material = mat }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = dl,
                Transform = new Transform3D(new Basis(new Vector3(szer, 0, 0), new Vector3(0, 0, d), new Vector3(0, -1, 0)), new Vector3(Mathf.Cos(k) * r, Mathf.Sin(k) * r, 0)),
            };
            m.SetInstanceShaderParameter("ziarno", i * 0.37f + r);
            AddChild(m);
        }
        Ustaw(0);
    }

    /// <summary>0 = zgaszony, 1 = pełny pożar (długość i gęstość).</summary>
    public void Ustaw(float s)
    {
        s = Mathf.Snapped(s, 0.05f);
        if (s == sila) return;
        sila = s; Visible = s > 0;
        foreach (var d in GetChildren()) if (d is MeshInstance3D m) m.SetInstanceShaderParameter("sila", s);
    }

    const string Kod = """
shader_type spatial;
render_mode unshaded, blend_premul_alpha, cull_disabled, depth_draw_never, shadows_disabled;
uniform sampler2D szum : filter_linear_mipmap, repeat_enable;
instance uniform float ziarno = 0.0;
instance uniform float sila = 1.0;
void vertex() {
    vec3 y = MODEL_MATRIX[1].xyz, o = MODEL_MATRIX[3].xyz;
    vec3 x = cross(normalize(y), normalize(INV_VIEW_MATRIX[3].xyz - o - y * 0.3));
    x = length(x) < 1e-3 ? vec3(1.0, 0.0, 0.0) : normalize(x);
    vec3 w = o + x * VERTEX.x * length(MODEL_MATRIX[0].xyz) + y * (0.5 - VERTEX.y);
    POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(w, 1.0);
}
void fragment() {
    float v = UV.y, u = UV.x * 2.0 - 1.0;                                     // v: 0 źródło, 1 koniec strugi
    float t = TIME * 2.3;
    float zg = texture(szum, vec2(u * 0.25 + ziarno, v * 1.1 - t * 0.8)).r - 0.5;
    u += zg * 1.6 * smoothstep(0.0, 0.5, v);                                  // struga faluje, coraz mocniej ku końcowi
    float n = 0.6 * texture(szum, vec2(u * 0.35 + ziarno * 3.1, v * 1.6 - t)).r
            + 0.4 * texture(szum, vec2(u * 0.9 + ziarno * 1.7, v * 4.0 - t * 1.7)).r;
    float maly = clamp(sila / 0.55, 0.0, 1.0);                               // dogasający ogień (sila < 0,55): krótszy i węższy, płomyk przy źródle
    float szer = mix(0.45, 0.95, smoothstep(0.0, 0.5, v)) * mix(0.35, 1.0, maly);
    float g = 1.0 - abs(u) / szer;
    g = g * 1.1 + (n - 0.5) * 2.4 - smoothstep(0.15, 1.0, v / ((0.45 + 0.55 * sila) * maly + 0.01)) * 1.5;
    float a = smoothstep(0.0, 0.8, g) * smoothstep(0.0, 0.05 + 0.12 * n, v) * (1.0 - smoothstep(0.8, 1.0, abs(UV.x * 2.0 - 1.0)));
    vec3 c = mix(vec3(0.55, 0.03, 0.0), vec3(1.0, 0.2, 0.015), smoothstep(0.0, 0.45, g));
    c = mix(c, vec3(1.0, 0.5, 0.1), smoothstep(0.4, 1.3, g));
    ALBEDO = c * a * 1.25;
    ALPHA = a * 0.5;
}
""";
}
