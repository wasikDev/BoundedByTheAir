// Okręty na wodzie: tender bazy w punkcie startu (bryła z kodu) i okręt z misji patrolowej, niszczyciel typu Kagerō
// (assets/flota/KAGERO.glb, budowa: tools/models/flota/kagero.py; ruchome działa dokłada ObronaOkretuWizual).
// Pozycja celu przychodzi w telemetrii (Tel.CelX/CelZ/CelKurs), więc klienci widzą to samo co host.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Okrety : Node3D
{
    Node3D tender = null!, cel = null!, ponton = null!;
    /// <summary>Kadłuby do przyczepienia pożaru po trafieniu (null: okrętu nie ma albo zatonął).</summary>
    public Node3D? Cel => celJest ? cel : null;
    public Node3D Tender => tender;
    /// <summary>Działa przeciwlotnicze na okręcie-celu.</summary>
    public readonly ObronaOkretuWizual Obrona = new() { Name = "Obrona" };
    public static readonly W3 PozTendera = new(450, 0, -650);   // na północny wschód od miejsca startu, dziobem na 070°
    const float KursTendera = 70;

    public override void _Ready()
    {
        tender = Statek(132, 17, new Color(0.55f, 0.58f, 0.6f), true);
        cel = new Node3D { Name = "Kagero" };
        cel.AddChild(new MeshInstance3D { Mesh = FlotaWizual.Siatka("KAGERO.glb", "KAGERO", _ => BazaWizual.Material("farba")), VisibilityRangeEnd = 32000 });
        AddChild(tender); AddChild(cel);
        cel.AddChild(Obrona);
        cel.Visible = false;
        ponton = Tratwa();
        ponton.Visible = false;
        AddChild(ponton);
    }

    /// <summary>Tratwa ratunkowa 2,2 × 4,0 m: pomarańczowy burt (torus ściśnięty w owal), ciemna podłoga, żółty daszek-płachta.</summary>
    static Node3D Tratwa()
    {
        var w = new Node3D();
        var burt = new StandardMaterial3D { AlbedoColor = new Color(0.92f, 0.38f, 0.08f), Roughness = 0.7f };
        var podloga = new StandardMaterial3D { AlbedoColor = new Color(0.12f, 0.14f, 0.16f), Roughness = 0.9f };
        w.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.5f, OuterRadius = 1.0f, Rings = 16, RingSegments = 8 }, MaterialOverride = burt, Scale = new Vector3(1.1f, 1, 2.0f), Position = new Vector3(0, 0.15f, 0) });
        w.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.5f, 0.05f, 3.1f) }, MaterialOverride = podloga, Position = new Vector3(0, 0.02f, 0) });
        return w;
    }

    /// <summary>Kadłub, nadbudówka, komin, maszty; dziób w −Z (lokalnie). Widać z ok. 30 km.</summary>
    static Node3D Statek(float dl, float szer, Color kolor, bool dzwig)
    {
        var w = new Node3D();
        var mat = new StandardMaterial3D { AlbedoColor = kolor, Roughness = 0.8f };
        var ciemny = new StandardMaterial3D { AlbedoColor = kolor.Darkened(0.45f), Roughness = 0.9f };
        void Dodaj(Mesh m, Vector3 p, Material mt)
        {
            var mi = new MeshInstance3D { Mesh = m, Position = p, MaterialOverride = mt, VisibilityRangeEnd = 32000 };
            w.AddChild(mi);
        }
        // kadłub: część środkowa + zwężone dziób i rufa (pryzmaty)
        Dodaj(new BoxMesh { Size = new Vector3(szer, 7, dl * 0.7f) }, new Vector3(0, 1.5f, 0), mat);
        var dziob = new PrismMesh { Size = new Vector3(szer, dl * 0.18f, 7), LeftToRight = 0.5f };
        var mDziob = new MeshInstance3D { Mesh = dziob, MaterialOverride = mat, Position = new Vector3(0, 1.5f, -dl * 0.35f - dl * 0.09f), RotationDegrees = new Vector3(-90, 0, 0), VisibilityRangeEnd = 32000 };
        w.AddChild(mDziob);
        Dodaj(new BoxMesh { Size = new Vector3(szer * 0.85f, 6, dl * 0.12f) }, new Vector3(0, 2, dl * 0.41f), mat);
        // pas wodnicy
        Dodaj(new BoxMesh { Size = new Vector3(szer + 0.1f, 1.2f, dl * 0.82f) }, new Vector3(0, -1.3f, dl * 0.03f), ciemny);
        // nadbudówka, komin, maszty
        Dodaj(new BoxMesh { Size = new Vector3(szer * 0.7f, 8, dl * 0.16f) }, new Vector3(0, 9, dl * 0.06f), mat);
        Dodaj(new BoxMesh { Size = new Vector3(szer * 0.5f, 4, dl * 0.08f) }, new Vector3(0, 15, dl * 0.04f), mat);
        Dodaj(new CylinderMesh { TopRadius = 1.8f, BottomRadius = 2.1f, Height = 9 }, new Vector3(0, 14, dl * 0.17f), ciemny);
        Dodaj(new CylinderMesh { TopRadius = 0.25f, BottomRadius = 0.35f, Height = 18 }, new Vector3(0, 13, -dl * 0.25f), ciemny);
        Dodaj(new CylinderMesh { TopRadius = 0.25f, BottomRadius = 0.35f, Height = 15 }, new Vector3(0, 12, dl * 0.32f), ciemny);
        if (dzwig)   // tender: żuraw do podnoszenia łodzi latających na rufie
            Dodaj(new BoxMesh { Size = new Vector3(1, 1, 22) }, new Vector3(0, 16, dl * 0.36f), ciemny);
        return w;
    }

    W3 celPoz; double celKurs; bool celJest;

    /// <summary>Czy punkt świata leży w bryle okrętu (tender albo cel misji) — pociski robią tam iskry zamiast rozbryzgu.</summary>
    public bool Trafiony(W3 p) => W(p, PozTendera, KursTendera, 132, 17) || celJest && WKagero(p);

    /// <summary>Niszczyciel: kadłub do pokładu, wyżej mostek z wieżą A, śródokręcie z kominami i nadbudówka rufowa (wymiary z kagero.py).</summary>
    bool WKagero(W3 p)
    {
        if (p.Y is > 15 or < -2.5 || Systemy.OdlOkretu(p, celPoz.X, celPoz.Z, celKurs, ObronaOkretu.Dlugosc, ObronaOkretu.Szerokosc) > 0) return false;
        var l = ObronaOkretu.DoOkretu(new W3(p.X - celPoz.X, p.Y, p.Z - celPoz.Z), celKurs); double x = Math.Abs(l.X), z = l.Z + ObronaOkretu.Dlugosc / 2;
        if (p.Y < (z < 45.5 ? 5.8 : 3.0)) return true;                                  // kadłub, uskok pokładu za mostkiem
        if (z is > 27.6 and < 41.5) return x < 3.6 && p.Y < (z < 37 ? 13 : 9.5);         // mostek
        if (z is > 41.5 and < 48 or > 60 and < 65.5) return x < 1.6 && p.Y < 14;         // kominy
        return x < 2.6 && p.Y < (z is > 19 and < 25 ? 8.6 : z is > 55 and < 60 ? 8.5 : z is > 76 and < 93 ? 7.8 : z is > 96 and < 103 ? 5.8 : 0);   // wieże, podest 25 mm, rufa
    }

    static bool W(W3 p, W3 o, double kursDeg, double dl, double szer)
    {
        double dx = p.X - o.X, dz = p.Z - o.Z;
        if (dx * dx + dz * dz > dl * dl || p.Y > 20 || p.Y < -2.5) return false;
        double k = kursDeg * Math.PI / 180;   // dziób w −Z lokalnie, obrót o −kurs wokół Y
        double lx = dx * Math.Cos(k) + dz * Math.Sin(k), lz = -dx * Math.Sin(k) + dz * Math.Cos(k);
        double pol = 0.5 - 0.5 * Math.Max(0, Math.Abs(lz) - dl * 0.3) / (dl * 0.2);   // zwężenie dziobu i rufy
        return Math.Abs(lz) < dl * 0.5 && Math.Abs(lx) < szer * Math.Max(0.1, pol) && p.Y < (Math.Abs(lz) < dl * 0.1 ? 18 : 5);
    }

    public void Aktualizuj(W3 poczatek, float[]? tel, double czas)
    {
        float kol = 0.4f * Mathf.Sin((float)czas * 0.5f);
        tender.Position = SamolotWizual.Wek(PozTendera - poczatek);
        tender.Rotation = new Vector3(0, -Mathf.DegToRad(KursTendera), Mathf.DegToRad(kol));
        bool pon = tel != null && tel.Length >= Tel.Ile && (int)tel[Tel.Ponton] is 1 or 2;
        ponton.Visible = pon;
        if (pon)
        {
            double px = tel![Tel.PontonX], pz = tel[Tel.PontonZ];
            float h = (float)Ocean.Wysokosc(px, pz, czas);
            ponton.Position = SamolotWizual.Wek(new W3(px, h, pz) - poczatek);
            ponton.Rotation = new Vector3(0.05f * Mathf.Sin((float)czas * 1.1f), -tel[Tel.PontonKurs], 0.06f * Mathf.Sin((float)czas * 0.8f + 1));
        }
        if (tel == null || tel.Length < Tel.Ile) { cel.Visible = celJest = false; return; }
        cel.Visible = celJest = true;
        var p = new W3(tel[Tel.CelX], 0, tel[Tel.CelZ]);
        celPoz = p; celKurs = tel[Tel.CelKurs];
        // tonie po trafieniach (Sim/SystemyUzbrojenie.cs): przechył na burtę, rufa w dół, kadłub schodzi pod wodę
        float tonie = tel[Tel.CelTonie];
        cel.Visible = tonie < 0.999f;
        celJest = cel.Visible;
        cel.Position = SamolotWizual.Wek(p - poczatek) + Vector3.Down * (30 * tonie * tonie);
        cel.Rotation = new Vector3(Mathf.DegToRad(-9 * tonie), -Mathf.DegToRad(tel[Tel.CelKurs]), Mathf.DegToRad(0.8f * Mathf.Sin((float)czas * 0.4f + 1) + 28 * Mathf.Min(1, tonie * 2)));
    }
}
