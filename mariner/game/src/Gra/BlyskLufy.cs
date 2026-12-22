// Błysk wylotowy i błysk trafienia (2026-12-22). Jeden strzał = jedna, najwyżej dwie klatki: krótki stożek płomienia wzdłuż lufy
// i postrzępiona tarcza (widoczna też od tyłu lufy, z miejsca strzelca), za każdym razem inny kształt i wielkość.
// Z daleka błysk nie maleje poniżej ok. 2 mrad, więc strzelającego Zero widać jako migoczące punkty na skrzydłach.
// Wcześniej: jedna okrągła kula 0,45 m między lufami wieżyczki, przez 35 ms, zasłaniająca celownik. Wymiary i jasności zgadnięte.
using Godot;

namespace Mariner.Gra;

public sealed class BlyskLufy
{
    readonly double trwa;   // s
    static ShaderMaterial? matStozek, matTarcza;
    readonly MeshInstance3D? stozek;
    readonly MeshInstance3D tarcza;
    readonly float dl, szer;
    double t = 1;

    /// <summary>dl, szer: stożek płomienia (m); dl = 0: sama tarcza (błysk trafienia). minKat: najmniejsza szerokość z daleka (rad).</summary>
    public BlyskLufy(Node3D rodzic, float dl, float szer, double trwa = 0.02, float minKat = 0.002f)
    {
        this.dl = dl; this.szer = szer; this.trwa = trwa;
        MeshInstance3D Nowy(ShaderMaterial m) { var i = new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One, Material = m }, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 4 }; rodzic.AddChild(i); return i; }
        matStozek ??= Mat(true); matTarcza ??= Mat(false);
        if (dl > 0) stozek = Nowy(matStozek);
        tarcza = Nowy(matTarcza);
        tarcza.SetInstanceShaderParameter("min_kat", minKat);
    }

    static ShaderMaterial Mat(bool stozek)
    {
        var m = new ShaderMaterial { Shader = new Shader { Code = stozek ? Kod.Replace("shader_type spatial;", "shader_type spatial;\n#define STOZEK") : Kod } };
        m.SetShaderParameter("szum", Czastki.Szum());
        return m;
    }

    /// <summary>Raz na klatkę: w dzień błysk ledwo jaśniejszy od nieba, w nocy wyraźny.</summary>
    public static void UstawPore(float dzien)
    {
        foreach (var m in new[] { matStozek, matTarcza }) m?.SetShaderParameter("jasnosc", Mathf.Lerp(2.2f, 1.5f, dzien));
    }

    public void Strzal(Vector3 wylot, Vector3 kier)
    {
        t = 0;
        float s = 0.7f + 0.6f * GD.Randf(), z = GD.Randf();
        tarcza.Transform = new Transform3D(Basis.Identity.Scaled(Vector3.One * szer * 1.3f * s), wylot + kier * (dl * 0.15f));
        tarcza.SetInstanceShaderParameter("ziarno", z); tarcza.Visible = true;
        if (stozek == null) return;
        var x = (Mathf.Abs(kier.Y) < 0.95f ? kier.Cross(Vector3.Up) : kier.Cross(Vector3.Right)).Normalized();
        stozek.Transform = new Transform3D(new Basis(x * szer * s, kier * dl * s, x.Cross(kier) * szer), wylot);
        stozek.SetInstanceShaderParameter("ziarno", z); stozek.Visible = true;
    }

    /// <summary>Przed strzałami tej klatki (błysk widać co najmniej jedną klatkę).</summary>
    public void Krok(double dt)
    {
        t += dt;
        if (t < trwa || !tarcza.Visible) return;
        tarcza.Visible = false;
        if (stozek != null) stozek.Visible = false;
    }

    const string Kod = """
shader_type spatial;
render_mode unshaded, blend_premul_alpha, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform sampler2D szum : filter_linear_mipmap, repeat_enable;
uniform float jasnosc = 1.5;
instance uniform float ziarno = 0.0;
instance uniform float min_kat = 0.002;
void vertex() {
    vec3 o = MODEL_MATRIX[3].xyz;
    vec3 dk = INV_VIEW_MATRIX[3].xyz - o;
    float mi = length(dk) * min_kat;
    float sx = max(length(MODEL_MATRIX[0].xyz), mi);
#ifdef STOZEK
    vec3 y = MODEL_MATRIX[1].xyz;
    vec3 x = cross(normalize(y), normalize(dk));
    x = length(x) < 1e-3 ? vec3(0.0) : normalize(x);                        // lufa wprost w oko: zostaje tarcza
    vec3 w = o + x * VERTEX.x * sx + y * (VERTEX.y + 0.5);
#else
    vec3 w = o + (INV_VIEW_MATRIX[0].xyz * VERTEX.x + INV_VIEW_MATRIX[1].xyz * VERTEX.y) * sx;
#endif
    POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(w, 1.0);
}
void fragment() {
    vec2 p = UV * 2.0 - 1.0;
#ifdef STOZEK
    float v = 1.0 - UV.y;                                                    // 0 wylot, 1 koniec płomienia
    float n = texture(szum, vec2(UV.x * 0.5 + ziarno * 5.3, v * 0.6 + ziarno * 9.1)).r;
    float szer = mix(0.35, 0.9, smoothstep(0.0, 0.4, v)) * (1.0 - 0.6 * v) * (0.6 + 0.8 * n);
    float g = (1.0 - smoothstep(0.0, szer, abs(p.x))) * smoothstep(0.0, 0.05, v) * (1.0 - smoothstep(0.35 + 0.4 * n, 1.0, v));
#else
    float n = texture(szum, normalize(p + 1e-4) * 0.22 + ziarno * vec2(5.3, 9.1)).r;   // promienie różnej długości
    float g = 1.0 - smoothstep(0.0, clamp(0.25 + 0.9 * n, 0.3, 0.98), length(p));
#endif
    g *= g;
    vec3 c = mix(vec3(1.0, 0.3, 0.05), vec3(1.0, 0.75, 0.38), smoothstep(0.1, 0.8, g));
    ALBEDO = c * g * jasnosc;
    ALPHA = g * 0.6;
}
""";
}
