// Ślady ran na postaciach i na podłodze (od 2026-12-22), liczone u każdego gracza ze stanu zdrowia z sieci (Sim/ZdrowieZalogi.cs).
// Plama = Decal przypięty do części ciała w jej układzie (nie do siatki ani UV), więc zadziała też na nowych modelach, jeśli ich siatki mają
// warstwę Warstwa. Rośnie, dopóki rana krwawi. Opatrunek = biała opaska na tej samej części. Krople za idącym i kałuża pod leżącym: Decal na podłodze.
// Rozmiary i kolory są zgadnięte.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public class SladyRan
{
    public const uint Warstwa = 1u << 19;      // siatki postaci mają ją obok zwykłej warstwy 1; plamy nie wchodzą na kabinę
    // część ciała → węzeł, miejsce rany (przód ciała, −Z), promień plamy, opaska: wysokość środka, promień, szerokość
    static readonly (string Wezel, Vector3 P, float R, float OpY, float OpR, float OpH)[] Miejsca =
    {
        ("Biodra/Glowa", new(0.05f, 0.045f, -0.10f), 0.07f, 0.05f, 0.117f, 0.045f),
        ("Biodra", new(0.07f, 0.44f, -0.13f), 0.13f, 0.44f, 0.200f, 0.12f),
        ("Biodra", new(-0.05f, 0.16f, -0.15f), 0.13f, 0.16f, 0.180f, 0.13f),
        ("Biodra/RekaL", new(0, -0.15f, -0.04f), 0.08f, -0.15f, 0.078f, 0.10f),
        ("Biodra/RekaP", new(0, -0.15f, -0.04f), 0.08f, -0.15f, 0.078f, 0.10f),
        ("UdoL", new(0, -0.22f, -0.07f), 0.10f, -0.22f, 0.108f, 0.13f),
        ("UdoP", new(0, -0.22f, -0.07f), 0.10f, -0.22f, 0.108f, 0.13f),
    };
    class Postac { public readonly Decal?[] Plama = new Decal?[7]; public readonly MeshInstance3D?[] Opaska = new MeshInstance3D?[7], Ucisk = new MeshInstance3D?[7]; public readonly float[] Wzrost = new float[7]; public readonly byte[] Rana = new byte[7]; public bool Znana; public Vector3 Ostatnia; public Decal? Kaluza; public float KaluzaR; }
    readonly Dictionary<Node3D, Postac> postacie = new();
    readonly Queue<Decal> podloga = new();
    const int MaxNaPodlodze = 48;
    static Texture2D[]? tex;
    static StandardMaterial3D? bandaz, kropla, tasma;
    readonly Random los = new(7);

    /// <summary>Nieregularne plamy: koło z postrzępionym brzegiem i kilkoma kroplami obok.</summary>
    static Texture2D[] Tekstury()
    {
        if (tex != null) return tex;
        const int n = 128; var l = new List<Texture2D>();
        for (int k = 0; k < 4; k++)
        {
            var sz = new FastNoiseLite { Seed = 31 + k, Frequency = 0.035f };
            var r = new Random(k); var kr = new List<(float X, float Y, float R)>();
            for (int i = 0; i < 9; i++) { double a = r.NextDouble() * Math.Tau, d = 0.62 + 0.28 * r.NextDouble(); kr.Add(((float)(Math.Cos(a) * d), (float)(Math.Sin(a) * d), 0.02f + 0.05f * (float)r.NextDouble())); }
            var im = Image.CreateEmpty(n, n, true, Image.Format.Rgba8);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2 - 1, v = (y + 0.5f) / n * 2 - 1, d = Mathf.Sqrt(u * u + v * v) + 0.30f * sz.GetNoise2D(x, y);
                    float al = 1 - Mathf.SmoothStep(0.52f, 0.62f, d);
                    foreach (var c in kr) al = Mathf.Max(al, 1 - Mathf.SmoothStep(c.R * 0.8f, c.R * 1.2f, Mathf.Sqrt((u - c.X) * (u - c.X) + (v - c.Y) * (v - c.Y))));
                    float sr = 0.75f + 0.5f * Mathf.Clamp(d, 0, 0.6f);     // brzeg zasycha jaśniej
                    im.SetPixel(x, y, new Color(0.17f * sr, 0.012f, 0.010f, al * 0.94f));
                }
            im.GenerateMipmaps();
            l.Add(ImageTexture.CreateFromImage(im));
        }
        return tex = l.ToArray();
    }

    Decal Plama(uint maska, float gleb) => new() { TextureAlbedo = Tekstury()[los.Next(4)], CullMask = maska, UpperFade = 0.3f, LowerFade = 0.3f, Size = new Vector3(0.1f, gleb, 0.1f) };

    /// <summary>Jedna postać w klatce: plamy, opaski, tryśnięcie przy nowej ranie, ślad na podłodze (wezel = wnętrze samolotu).</summary>
    public void Postaci(Node3D a, InfoGracza g, Node3D wnetrze, Wnetrze wn, float dt)
    {
        var z = g.Zdr;
        if (!postacie.TryGetValue(a, out var p)) { if (z.Stopien == 0) return; postacie[a] = p = new Postac(); }
        for (int i = 0; i < 7; i++)
        {
            var m = Miejsca[i];
            bool krew = z.Krwawi[i] || z.Opatrzona[i];
            if (z.Rana[i] > p.Rana[i] && p.Znana && z.Krwawi[i] && PostacModel.Kotwica(a, m.Wezel) is Node3D wr) Trysnij(wr, m.P);
            p.Rana[i] = z.Rana[i];
            if (krew && p.Plama[i] == null && PostacModel.Kotwica(a, m.Wezel) is Node3D w)
            {
                var d = Plama(Warstwa, i is 1 or 2 ? 0.26f : 0.13f);
                d.Transform = new Transform3D(new Basis(Vector3.Right, -Mathf.Pi / 2) * new Basis(Vector3.Up, (float)(los.NextDouble() * Math.Tau)), m.P);
                w.AddChild(d); p.Plama[i] = d; p.Wzrost[i] = p.Znana ? 0.15f : 0.8f;
            }
            if (!krew && p.Plama[i] != null) { p.Plama[i]!.QueueFree(); p.Plama[i] = null; }
            if (p.Plama[i] is Decal pl)
            {
                if (z.Krwawi[i]) p.Wzrost[i] = Mathf.Min(1, p.Wzrost[i] + dt * (0.02f + 0.03f * z.Rana[i]));
                float r = m.R * (0.5f + 0.35f * z.Rana[i]) * (0.35f + 0.65f * p.Wzrost[i]) * 2;
                pl.Size = new Vector3(r, pl.Size.Y, r * 1.25f);
            }
            if (z.Opatrzona[i] && p.Opaska[i] == null && PostacModel.Kotwica(a, m.Wezel) is Node3D wo)
            {
                bandaz ??= new StandardMaterial3D { AlbedoColor = new Color(0.80f, 0.77f, 0.68f), Roughness = 1 };
                var o = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = m.OpR, BottomRadius = m.OpR * 1.02f, Height = m.OpH, RadialSegments = 20, Rings = 1, Material = bandaz }, Position = new Vector3(0, m.OpY, i == 0 ? 0.005f : 0), Layers = 1 | Warstwa };
                if (i == 0) o.RotationDegrees = new Vector3(0, 0, 8);
                wo.AddChild(o); p.Opaska[i] = o;
                p.Wzrost[i] *= 0.35f;            // przez opatrunek przesiąka tylko mała plama
            }
            if (z.Opaska[i] && p.Ucisk[i] == null && PostacModel.Kotwica(a, m.Wezel) is Node3D wu)
            {   // opaska uciskowa: parciana taśma nad raną
                tasma ??= new StandardMaterial3D { AlbedoColor = new Color(0.42f, 0.37f, 0.22f), Roughness = 0.9f };
                var o = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = m.OpR * 1.04f, BottomRadius = m.OpR * 1.04f, Height = 0.035f, RadialSegments = 20, Rings = 1, Material = tasma }, Position = new Vector3(0, m.OpY + m.OpH * 0.5f + 0.035f, 0), Layers = 1 | Warstwa };
                wu.AddChild(o); p.Ucisk[i] = o;
            }
            if (!z.Opaska[i] && p.Ucisk[i] != null) { p.Ucisk[i]!.QueueFree(); p.Ucisk[i] = null; }
            if (!z.Opatrzona[i] && p.Opaska[i] != null) { p.Opaska[i]!.QueueFree(); p.Opaska[i] = null; }
        }
        p.Znana = true;

        // podłoga
        if (z.Krwawiacy && g.Fotel < 0 && g.Postawa <= 1 && wn.Jest)
        {
            bool lezy = g.Postawa == 1;
            if (lezy)
            {
                if (p.Kaluza == null || !GodotObject.IsInstanceValid(p.Kaluza) || p.Ostatnia.DistanceTo(g.Poz) > 0.35f) { p.Kaluza = NaPodloge(wnetrze, g.Poz, 0.1f); p.KaluzaR = 0.05f; p.Ostatnia = g.Poz; }
                p.KaluzaR = Mathf.Min(0.42f, p.KaluzaR + dt * 0.012f);
                p.Kaluza.Size = new Vector3(2 * p.KaluzaR, p.Kaluza.Size.Y, 2.4f * p.KaluzaR);
            }
            else if (p.Ostatnia.DistanceTo(g.Poz) > 0.55f)
            {
                p.Ostatnia = g.Poz; p.Kaluza = null;
                NaPodloge(wnetrze, g.Poz + new Vector3((float)los.NextDouble() * 0.2f - 0.1f, 0, (float)los.NextDouble() * 0.2f - 0.1f), 0.05f + 0.07f * (float)los.NextDouble());
            }
        }
        if (z.Stopien == 0) { postacie.Remove(a); }
    }

    Decal NaPodloge(Node3D wnetrze, Vector3 p, float r)
    {
        while (podloga.Count >= MaxNaPodlodze) { var s = podloga.Dequeue(); if (GodotObject.IsInstanceValid(s)) s.QueueFree(); }
        var d = Plama(1, 0.16f);
        d.Size = new Vector3(2 * r, 0.16f, 2 * r); d.Position = p; d.Rotation = new Vector3(0, (float)(los.NextDouble() * Math.Tau), 0);
        wnetrze.AddChild(d); podloga.Enqueue(d);
        return d;
    }

    /// <summary>Drobne krople w chwili trafienia (0,5 s).</summary>
    static void Trysnij(Node3D w, Vector3 p)
    {
        kropla ??= new StandardMaterial3D { AlbedoColor = new Color(0.20f, 0.012f, 0.010f), Roughness = 0.35f };
        var c = new CpuParticles3D
        {
            Position = p, OneShot = true, Emitting = true, Amount = 14, Lifetime = 0.5, Explosiveness = 1, LocalCoords = true,
            Mesh = new SphereMesh { Radius = 0.006f, Height = 0.012f, RadialSegments = 6, Rings = 3, Material = kropla },
            Direction = new Vector3(0, 0.2f, -1), Spread = 40, InitialVelocityMin = 0.6f, InitialVelocityMax = 2.2f, ScaleAmountMin = 0.4f, ScaleAmountMax = 1.3f,
        };
        w.AddChild(c);
        c.Finished += c.QueueFree;
    }

    /// <summary>Postać znika (gracz wyszedł): jej plamy znikają razem z węzłami.</summary>
    public void Zapomnij(Node3D a) => postacie.Remove(a);

    /// <summary>Wszyscy wyleczeni (F8, nowa misja): podłoga czysta.</summary>
    public void Sprzatnij() { while (podloga.Count > 0) { var d = podloga.Dequeue(); if (GodotObject.IsInstanceValid(d)) d.QueueFree(); } }
}
