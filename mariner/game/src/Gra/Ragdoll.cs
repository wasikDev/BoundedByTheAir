// Ragdoll awatarów (od 2026-12-21, etap 4 ruchu załogi): leżący, lecący i wiszący gracz u innych (i własny w widoku
// z zewnątrz) to 13 punktów z Sim/RagdollZalogi.cs, liczonych u każdego tylko do wyglądu. Miednica idzie do środka ciała
// z sieci (InfoGracza.Srodek), leżący do podłogi pod stopami; wiszący trzyma się lewą dłonią najbliższego uchwytu.
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    readonly Dictionary<Node3D, RagdollZalogi> ragdolle = new();

    static W3 W(Vector3 v) => new(v.X, v.Y, v.Z);
    static Vector3 V3(W3 v) => new((float)v.X, (float)v.Y, (float)v.Z);

    /// <summary>True = awatar ustawiony z ragdolla (postawa ≠ stoi); false = zwykła poza (UstawAwatar).</summary>
    bool RagdollAwatara(Node3D a, byte postawa, Vector3 stopy, Vector3 srodek, float yaw)
    {
        if (postawa == 0 || !wn.Jest)
        {
            if (ragdolle.Remove(a)) PrzywrocCzesci(a);
            return false;
        }
        if (!ragdolle.TryGetValue(a, out var r)) { r = new RagdollZalogi(); r.ZPostawy(W(stopy), yaw); ragdolle[a] = r; }
        var g = new W3(0, -Jedn.G, 0);
        if (ostatniaTel is { } tp && tp.Length >= Tel.Ile)
            g = PostawaZalogi.Odczuwana(new W3(tp[Tel.SilaX], tp[Tel.SilaY], tp[Tel.SilaZ]), new W3(tp[Tel.OmX], tp[Tel.OmY], tp[Tel.OmZ]),
                new W3(tp[Tel.EpsX], tp[Tel.EpsY], tp[Tel.EpsZ]), W(srodek) - sim.SrodekMasyModelu);
        W3 cel = W(srodek); double k = 0.25; W3? reka = null;
        if (postawa == (byte)PostawaZalogi.Stan.Upadl) { cel = W(stopy) + new W3(0, 0.16, 0); k = 0.06; }
        else if (postawa == (byte)PostawaZalogi.Stan.Trzyma && wn.Uchwyt(srodek.X, srodek.Y, srodek.Z, out var pk) <= PostawaZalogi.Zasieg + 0.1) reka = pk;
        r.Krok(GetProcessDeltaTime(), g, cel, k, reka, wn);
        if (!r.Skonczone()) r.ZPostawy(W(stopy), yaw);
        UstawZRagdolla(a, r);
        return true;
    }

    static Basis OsY(Vector3 y, Vector3 prawo)
    {
        y = y.LengthSquared() > 1e-8f ? y.Normalized() : Vector3.Up;
        var x = prawo - y * prawo.Dot(y);
        x = x.LengthSquared() > 1e-8f ? x.Normalized() : y.Cross(Vector3.Back).Normalized();
        return new Basis(x, y, x.Cross(y));
    }

    static void UstawZRagdolla(Node3D a, RagdollZalogi r)
    {
        Vector3 P(int i) => V3(r.P[i]);
        a.Transform = Transform3D.Identity;
        var prawo = P(RagdollZalogi.BarkP) - P(RagdollZalogi.BarkL);
        var tb = new Transform3D(OsY(P(RagdollZalogi.Kark) - P(RagdollZalogi.Miednica), prawo), P(RagdollZalogi.Miednica));
        if (a.GetNodeOrNull<Node3D>("Biodra") is Node3D bi)
        {
            bi.Transform = tb;
            var inv = tb.AffineInverse();
            if (bi.GetNodeOrNull<Node3D>("Glowa") is Node3D gl)
                gl.Transform = inv * new Transform3D(OsY(P(RagdollZalogi.Glowa) - P(RagdollZalogi.Kark), prawo), P(RagdollZalogi.Glowa));
            foreach (var (lit, bark, dlon) in new[] { ("L", RagdollZalogi.BarkL, RagdollZalogi.DlonL), ("P", RagdollZalogi.BarkP, RagdollZalogi.DlonP) })
                if (bi.GetNodeOrNull<Node3D>("Reka" + lit) is Node3D rk)
                    rk.Transform = inv * new Transform3D(OsY(P(bark) - P(dlon), prawo), P(bark));
        }
        foreach (var (lit, biodro, kolano, stopa) in new[] { ("L", RagdollZalogi.BiodroL, RagdollZalogi.KolanoL, RagdollZalogi.StopaL), ("P", RagdollZalogi.BiodroP, RagdollZalogi.KolanoP, RagdollZalogi.StopaP) })
            if (a.GetNodeOrNull<Node3D>("Udo" + lit) is Node3D ud)
            {
                var tu = new Transform3D(OsY(P(biodro) - P(kolano), prawo), P(biodro));
                ud.Transform = tu;
                if (ud.GetNodeOrNull<Node3D>("Lydka") is Node3D ly)
                    ly.Transform = tu.AffineInverse() * new Transform3D(OsY(P(kolano) - P(stopa), prawo), P(kolano));
            }
        if (a.GetNodeOrNull<Label3D>("Nazwa") is Label3D l) l.Position = P(RagdollZalogi.Miednica) + new Vector3(0, 0.7f, 0);
    }

    /// <summary>Po ragdollu: części wracają na miejsca z ZrobAwatar (obroty i biodra ustawia potem UstawAwatar).</summary>
    static void PrzywrocCzesci(Node3D a)
    {
        foreach (var (lit, zn) in new[] { ("L", -1f), ("P", 1f) })
        {
            if (a.GetNodeOrNull<Node3D>("Biodra/Reka" + lit) is Node3D rk) rk.Transform = new Transform3D(Basis.Identity, new Vector3(0.23f * zn, 0.56f, 0));
            if (a.GetNodeOrNull<Node3D>("Udo" + lit) is Node3D ud)
            {
                ud.Transform = new Transform3D(Basis.Identity, new Vector3(0.10f * zn, HBiodra, 0));
                if (ud.GetNodeOrNull<Node3D>("Lydka") is Node3D ly) ly.Transform = new Transform3D(Basis.Identity, new Vector3(0, -0.45f, 0));
            }
        }
        if (a.GetNodeOrNull<Node3D>("Biodra/Glowa") is Node3D gl) gl.Transform = new Transform3D(Basis.Identity, new Vector3(0, BiodraOczy, 0));
        if (a.GetNodeOrNull<Label3D>("Nazwa") is Label3D l) l.Position = new Vector3(0, 1.85f, 0);
    }
}
