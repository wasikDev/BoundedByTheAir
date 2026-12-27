// Obraz tonięcia samolotu (ruch: Sim/Toniecie.cs): piana i bąble tam, gdzie kadłub albo skrzydło znika pod wodą, i ciemniejąca woda przed
// oczami tego, kto został w środku. Liczone z położenia w migawce, więc klienci widzą to samo co host.
// ZGADNIĘTE: wielkość plam piany, czas bąbli, jak szybko robi się ciemno.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    // punkty grzbietu i skrzydeł (x, h, s w modelu) i promień plamy piany
    static readonly (W3 P, float R)[] PunktyToniecia =
    {
        (new(0, 3.3, 1.0), 4), (new(0, 4.3, 5.0), 5), (new(0, 4.4, 9.0), 6), (new(0, 4.0, 13.5), 5), (new(0, 4.0, 18.0), 4), (new(0, 5.0, 22.5), 4),
        (new(-5, 5.0, 8.5), 6), (new(5, 5.0, 8.5), 6), (new(-12, 5.6, 9), 5), (new(12, 5.6, 9), 5),
    };
    readonly bool[] podWoda = new bool[PunktyToniecia.Length]; readonly double[] ostatniPlusk = new double[PunktyToniecia.Length];
    bool toniecieZnane; ColorRect? woda; double gulgot;
    readonly List<(CpuParticles3D P, double Do)> bable = new();

    void ObrazToniecia(double dt, W3 poz, Kw q, W3 oczy)
    {
        var r = new Rama(poz, q, sim.SrodekMasyModelu, vKlatki);
        bool nisko = poz.Y < 1.2 && vKlatki.Dl < 12;   // zwykły postój ma środek masy ok. 1,9 m nad wodą
        for (int i = 0; i < PunktyToniecia.Length; i++)
        {
            var w = r.Swiat(PunktyToniecia[i].P); double eta = nisko ? Fala(w.X, w.Z) : 0; bool pod = nisko && w.Y < eta;
            double minelo = czasGry - ostatniPlusk[i];
            bool wGlab = pod && eta - w.Y < 7 && vKlatki.Y < -0.25;   // idzie w dół: powietrze i piana lecą dalej, dopóki jest płytko
            if (toniecieZnane && (pod && !podWoda[i] && (minelo > 12 || ostatniPlusk[i] == 0) || wGlab && minelo > 5))
            {
                ostatniPlusk[i] = czasGry; var g = new W3(w.X, eta, w.Z); float R = PunktyToniecia[i].R;
                swiat.DodajPianeWybuchu(g, R * 1.8f); Bable(g, R, 28);
                if (gulgot < czasGry) { gulgot = czasGry + 9; dzwiek.Efekt("tonienie_kadluba", 0.8); }
            }
            podWoda[i] = pod;
        }
        toniecieZnane = true;
        if (matBabli != null) { float jas = Mathf.Clamp(swiat.SwiatloNieba.Luminance * 1.5f, 0.03f, 1); matBabli.AlbedoColor = new Color(0.9f * jas, 0.95f * jas, 0.97f * jas, 0.4f); }   // nieoświetlony materiał: w nocy ciemny
        for (int i = bable.Count - 1; i >= 0; i--)
        {
            var (p, k) = bable[i]; if (czasGry > k) p.Emitting = false;
            if (czasGry > k + 4) { p.QueueFree(); bable.RemoveAt(i); continue; }
            p.Position = new Vector3(p.Position.X, (float)Fala(p.Position.X, p.Position.Z) + 0.05f, p.Position.Z);   // rodzic: kotwica cząstek w zerze świata
        }

        double gleb = !KameraPoza ? Ocean.Wysokosc(oczy.X, oczy.Z, czasFal) - oczy.Y : -1; float a = gleb < 0.15 || !nisko ? 0 : 0.55f + 0.45f * Mathf.Clamp((float)(gleb - 1) / 7, 0, 1);
        if (woda == null)
        {
            if (a <= 0) return;
            var war = new CanvasLayer { Layer = 0 }; AddChild(war);
            woda = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore }; woda.SetAnchorsPreset(Control.LayoutPreset.FullRect); war.AddChild(woda);
        }
        float d = Mathf.Clamp(swiat.SwiatloNieba.Luminance * 1.5f, 0.03f, 1) * (1 - 0.8f * Mathf.Clamp((float)gleb / 9, 0, 1));
        woda.Visible = a > 0; woda.Color = new Color(0.02f * d, 0.20f * d, 0.22f * d, a);
    }

    StandardMaterial3D? matBabli;
    /// <summary>Powietrze uchodzące z kadłuba: białe kłęby na powierzchni.</summary>
    void Bable(W3 g, float R, double ile)
    {
        // skala z cząstki: bez tego jeszcze niewypuszczone cząstki pierwszego obiegu rysują się jako ciemne kłęby
        if (matBabli == null) { matBabli = Czastki.Mat(new Color(0.9f, 0.95f, 0.97f, 0.4f)); matBabli.BillboardKeepScale = true; }
        var p = new CpuParticles3D
        {
            Amount = 40, Lifetime = 2.6, LocalCoords = true, Mesh = new QuadMesh { Size = Vector2.One * 2.2f, Material = matBabli },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(R * 0.55f, 0.05f, R * 0.55f),
            Direction = Vector3.Up, Spread = 40, InitialVelocityMin = 0.4f, InitialVelocityMax = 1.5f, Gravity = new Vector3(0, -2.2f, 0),
            ScaleAmountMin = 0.4f, ScaleAmountMax = 1.9f, ScaleAmountCurve = Czastki.Rosnie(0.4f),
            ColorRamp = Czastki.Grad((0, new Color(1, 1, 1, 0)), (0.15f, new Color(1, 1, 1, 0.8f)), (1, new Color(1, 1, 1, 0))), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        Czastki.Kotwica!.AddChild(p); p.Position = SamolotWizual.Wek(g); bable.Add((p, czasGry + ile));
    }
}

/// <summary>Zrzuty i próby: --tonie_ujecia=t,widok,yaw,pitch[,odl];… (t = s od rozbicia kadłuba, przeliczane od razu; stopnie od samolotu
/// do kamery albo względem kierunku na samolot). Widok: oczy (gracz), orb (wokół samolotu), tratwa (wokół tratwy),
/// kab (z miejsca gracza w samolocie, stopnie względem samolotu).
/// --tonie_proba=ogon|dziob: zamiast rozbicia przecieki z jednej strony; kotwica: cały samolot na kotwicy. Tratwa idzie za burtę po 5 s, rozkaz opuszczenia po 60 s.</summary>
public partial class Gra
{
    string tonUjecia = "", tonProba = ""; int tonNr = -1, tonKl; double tonT; bool tonRzut, tonOpusc;
    const int TonKlatek = 60;

    void KrokUjecToniecia()
    {
        if (tonUjecia == "" || !gra || !siec.JestHostem) return;
        GetViewport().Disable3D = zrzut != "" && tonKl < TonKlatek - 6;   // bez rysowania między ujęciami: w chmurze szybciej i mniej pamięci
        if (czasGry < czekaj) return;
        var l = tonUjecia.Split(';');
        if (tonNr < 0)
        {
            sim.UstawNaWodzie(new W3(-32000, 0, 21000), Sim.Pogoda.WiatrZ * Jedn.Deg); sys.PoUstawieniu(sim, false);
            for (int i = 0; i < 2; i++) { sys.Dziala[i] = false; sim.Silniki[i].Pracuje = false; sim.Silniki[i].UstawObroty(0); }
            sys.Misja.Etap = EtapMisji.Patrol; sys.Misja.Czas = 100; sys.LosoweAwarie = false;
            if (tonProba == "kotwica") { sim.Krok(1 / 60.0); GD.Print("UJECIE_KOTW ", sim.KotwicaPrzelacz()); tonOpusc = true; }
            else if (tonProba == "") { sys.KadlubRozbity = true; for (int k = 0; k < 5; k++) sys.Przeciek[k] = 300; }
            else { sys.Przeciek[tonProba == "ogon" ? 3 : 1] = 60; sys.Przeciek[tonProba == "ogon" ? 4 : 0] = 30; }
            tonNr = 0;
        }
        var p = Array.ConvertAll(l[tonNr].Split(','), x => x); double L(int k, double d = 0) => p.Length > k ? double.Parse(p[k], System.Globalization.CultureInfo.InvariantCulture) : d;
        while (tonT < L(0))
        {
            sys.Krok(1 / 60.0, sim); sim.Krok(1 / 60.0); tonT += 1 / 60.0;
            if (!tonRzut && tonT > 5) { tonRzut = true; GD.Print(sys.Ponton.Przelacz(sim)); }
            if (!tonOpusc && tonT > 60) { tonOpusc = true; GD.Print(sys.Ponton.Opusc(sim, IluZalogi())); }
            foreach (var m in sys.Meldunki) GD.Print($"  {tonT:F0} s: {m}"); sys.Meldunki.Clear(); prevPoz = sim.Poz; prevQ = sim.Q;
        }
        hud.Visible = false; kameraZewn = p[1] is not ("oczy" or "kab"); orbitaYaw = (float)(L(2) * Jedn.Deg); orbitaPitch = (float)(-Math.Abs(L(3)) * Jedn.Deg); orbitaOdl = (float)L(4, 30);
        if (p[1] == "tratwa" && tratwaByla) orbitaSwiat = tratwaP; else orbitaSwiat = p[1] == "orb" ? pozKlatki : null;
        if (p[1] == "oczy") { var o = zew is { S: PozaSamolotem.Stan.Tratwa } ? zew.Swiat : pozKlatki; var d = pozKlatki - o; ja.Yaw = Mathf.Wrap((float)(Math.Atan2(-d.X, -d.Z) + L(2) * Jedn.Deg) - KursKlatki(), -Mathf.Pi, Mathf.Pi); ja.Pitch = (float)(L(3) * Jedn.Deg); }
        if (p[1] == "kab") { ja.Yaw = (float)(L(2) * Jedn.Deg); ja.Pitch = (float)(L(3) * Jedn.Deg); }
        if (++tonKl == 3) Array.Clear(podWoda);   // po przewinięciu czasu zegar piany jest stary: pluski jeszcze raz
        if (tonKl < TonKlatek) return;
        tonKl = 0;
        if (zrzut != "") GetViewport().GetTexture().GetImage().SavePng(zrzut.Replace(".png", $"_{tonNr}.png"));
        sim.Q.Katy(out _, out double poch, out double prze);
        GD.Print($"UJECIE_TONIE {tonNr} t={tonT:F0} y={sim.Poz.Y:F1} pochylenie={poch / Jedn.Deg:F0} przechyl={prze / Jedn.Deg:F0} tratwa={sys.Ponton.Stan} {sys.Ponton.Odleglosc(sim):F0} m, ludzi {sys.Ponton.ZalogaNaPontonie}, gracz {zew?.S}, botów {siec.Boty.Count}, kotwica {sim.KotwicaOp}, {sys.Misja.Wynik}");
        if (++tonNr >= l.Length) { GD.Print("ZRZUT tonie koniec"); tonUjecia = ""; GetTree().Quit(); }
    }
    W3? orbitaSwiat;
}
