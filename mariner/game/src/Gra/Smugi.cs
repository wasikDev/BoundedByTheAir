// Krótkie smugi w kadłubie (2026-12-26): iskry ze zwarcia i krople paliwa. Każda to cienki pasek wzdłuż prędkości, zwrócony do kamery;
// liczone w kodzie, bo drobne jednorazowe cząstki silnika często w ogóle się nie rysowały.
using System;
using System.Collections.Generic;
using Godot;

namespace Mariner.Gra;

public partial class Smugi : MeshInstance3D
{
    struct Smuga { public Vector3 P, V; public float T, Zycie; }
    readonly List<Smuga> lista = new();
    readonly ImmediateMesh siatka = new();
    readonly Random los = new(5);
    readonly float szer, ogon, opor;
    readonly Color start, koniec;
    bool pusta = true;

    /// <summary>ogon = ile sekund lotu widać jako smugę; dodaj = świeci (iskry), inaczej półprzezroczysta kropla.</summary>
    public Smugi(Color start, Color koniec, float szer, float ogon, float opor, bool dodaj)
    {
        (this.start, this.koniec, this.szer, this.ogon, this.opor) = (start, koniec, szer, ogon, opor);
        Mesh = siatka; CastShadow = ShadowCastingSetting.Off; ExtraCullMargin = 1;
        MaterialOverride = new StandardMaterial3D
        {
            ShadingMode = dodaj ? BaseMaterial3D.ShadingModeEnum.Unshaded : BaseMaterial3D.ShadingModeEnum.PerPixel, VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = dodaj ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix, CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 0.1f,
        };
    }
    public Smugi() : this(Colors.White, Colors.White, 0.001f, 0.02f, 0, true) { }

    float R() => (float)(los.NextDouble() * 2 - 1);

    public void Rzuc(Vector3 skad, Vector3 v, float rozrzut, float zycie, int ile)
    {
        for (int i = 0; i < ile && lista.Count < 220; i++)
            lista.Add(new Smuga { P = skad, V = v * (0.4f + 0.8f * (float)los.NextDouble()) + new Vector3(R(), R(), R()) * rozrzut, Zycie = zycie * (0.4f + 0.8f * (float)los.NextDouble()) });
    }

    public void Krok(float dt, Vector3 kamera, Vector3 dol)
    {
        if (lista.Count == 0) { if (!pusta) { siatka.ClearSurfaces(); pusta = true; } return; }
        for (int i = lista.Count - 1; i >= 0; i--)
        {
            var s = lista[i];
            s.T += dt; s.V += dol * 9.8f * dt; s.V *= Mathf.Exp(-opor * dt); s.P += s.V * dt;
            if (s.T > s.Zycie) lista.RemoveAt(i); else lista[i] = s;
        }
        siatka.ClearSurfaces(); pusta = true;
        if (lista.Count == 0) return;
        pusta = false;
        siatka.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        foreach (var s in lista)
        {
            Vector3 a = s.P, b = s.P - s.V * Mathf.Min(ogon, s.T + 0.004f), n = (kamera - a).Normalized();
            var bok = (a - b).Cross(n); if (bok.LengthSquared() < 1e-12f) continue;
            bok = bok.Normalized() * szer; float u = s.T / s.Zycie;
            var k = start.Lerp(koniec, u); var kb = new Color(k, k.A * 0.15f);
            void W(Vector3 p, Color c) { siatka.SurfaceSetNormal(n); siatka.SurfaceSetColor(c); siatka.SurfaceAddVertex(p); }
            W(a - bok, k); W(a + bok, k); W(b + bok * 0.3f, kb); W(a - bok, k); W(b + bok * 0.3f, kb); W(b - bok * 0.3f, kb);
        }
        siatka.SurfaceEnd();
    }
}
