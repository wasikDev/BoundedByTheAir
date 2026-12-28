// Początek misji na lądzie: gracz stoi w baraku odpraw na Darrit, słucha oficera, idzie na molo i motorówką płynie do samolotu (GraRejs.cs).
// Chodzenie: Sim/PozaSamolotem.cs (NaLadzie) z podłogami i ścianami z Sim/BazaLadowa.cs. Każdy gracz liczy siebie; do innych idzie
// zwykła poza „stoi na lądzie” (postawa 16, położenie w świecie). Treść: Sim/Odprawa.cs. Opis: docs/BAZA_LADOWA.md.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    bool bazaCzeka;                 // po starcie: postaw w baraku, gdy przyjdzie pierwszy stan misji
    bool naBazie;                   // od startu w baraku do wejścia do motorówki
    bool fotelPoBazie;              // stanowisko wybrane w menu zajmuje dopiero po dopłynięciu
    List<ZdanieOdprawy>? odprawa; int zdanieNr = -1; double zdanieT, zdanieCzeka; bool odprawaByla;
    string bazaUjecia = ""; int bazaUjNr = -1, bazaUjKlatki;
    Node3D? ujecieSiedzi;
    Label? napisOdprawy;
    readonly GlosOficera glosOficera = new();

    ZdanieOdprawy? MowiOficer => odprawa != null && zdanieNr >= 0 && zdanieNr < odprawa.Count ? odprawa[zdanieNr] : null;

    /// <summary>Nowa gra z menu: czy zacząć w bazie (wybór w menu albo --baza); wywoływane w Rozpocznij.</summary>
    void BazaStart(bool zMenu)
    {
        odprawa = null; zdanieNr = -1; odprawaByla = false; naBazie = false; glosOficera.Cisza();
        bazaCzeka = BazaLadowa.Jest && zew != null && (bazaFlaga || zMenu && hud.StartWBazie);
        // samolot czeka na kotwicy za okrętami, w zasięgu motorówki (Sim/Rejs.cs); UstawPogodeIPore zaraz obróci go do wiatru i zakotwiczy
        startSamolotu = bazaCzeka ? BazaLadowa.Swiat(Laguna.Samolot) : W3.Zero;
        if (bazaCzeka && siec.JestHostem && sim.KotwicaOp) { sim.Poz = new W3(startSamolotu.X, sim.Poz.Y, startSamolotu.Z); sim.ZakotwiczPrzedLotem(); prevPoz = sim.Poz; }
        if (bazaCzeka && startFotel) { startFotel = false; fotelPoBazie = true; } else fotelPoBazie = false;
    }
    bool bazaFlaga, bazaPoLocie;     // --baza_po_locie: zrzuty baraku z omówieniem
    W3 startSamolotu;                // gdzie zaczyna misję samolot (host): punkt zerowy albo laguna przy bazie
    const float AdaptacjaBaraku = 1.8f;   // oko w baraku otwiera się jak w jasnym przedziale kadłuba (zgadnięte)

    void KrokBazy(double dt)
    {
        if (zew == null || ostatniaTel is not { } t || t.Length < Tel.Ile) return;
        KrokProbyRejsu(dt);
        KrokTablic(dt, t);   // GraWnetrza.cs
        KrokPowrotu(dt, t);   // GraPowrot.cs: motorówka po załogę
        if (bazaCzeka)
        {
            bazaCzeka = false;
            // dołączający do trwającego lotu trafia od razu na pokład
            if ((int)t[Tel.MisjaEtap] != (int)EtapMisji.Odprawa) { if (fotelPoBazie) startFotel = true; fotelPoBazie = false; Meldunek("Lot już trwa, wchodzisz od razu na pokład."); return; }
            naBazie = true; zew.PostawNaLadzie(BazaLadowa.Swiat(BazaLadowa.StartGracza + new W3(0.7 * ((siec.MojeId % 4) - 1.5) * (siec.Gracze.Count > 1 ? 1 : 0), 0, 0)), RamaKlatki());
            kursPoprz = KursKlatki();   // KrokPoza poprawia patrzenie o obrót samolotu od ostatniej klatki, tu ma być zero
            ja.Poz = V3(zew.M); ja.Yaw = Mathf.Wrap(-(float)BazaLadowa.KursStartu - KursKlatki(), -Mathf.Pi, Mathf.Pi); ja.Pitch = 0; zdanieCzeka = 2.5;
        }
        hud.WBazie = naBazie;
        if (!naBazie) return;
        RejsUjeciaStart();
        if (!NaZewnatrz) { naBazie = false; zdanieNr = -1; PokazNapis(""); glosOficera.Cisza(); return; }
        bool wBaraku = BazaLadowa.WBaraku(zew.Swiat);
        if (odprawaPoLocie != PoLocie) { odprawaPoLocie = PoLocie; WyczyscOdprawe(); }   // lot się skończył albo przyszedł nowy rozkaz
        wyspy.Budynki.PoLocie = odprawaPoLocie ? OmowienieOficera.Tablica(raport!) : null;
        if (odprawaPoLocie && odprawa == null)
        {
            if (wBaraku) odprawa = OmowienieOficera.Zdania(raport!);
        }
        else if (odprawa == null)
        {
            odprawa = Odprawa.Zdania(t[Tel.SektorNam], t[Tel.SektorOdl], (int)t[Tel.Atak] / 16, Pogoda.Cel, Pogoda.WiatrZ, Pogoda.WiatrKt, t[Tel.Zegar]);
            zdanieNr = -1;
        }
        if (!wBaraku && zdanieNr >= 0) { zdanieNr = -1; zdanieCzeka = 1e9; }        // wyszedł: oficer przestaje mówić do niego
        if (wBaraku && odprawa != null && zdanieNr < 0 && !odprawaByla && (zdanieCzeka -= dt) <= 0) { zdanieNr = 0; zdanieT = 0; }
        bool klaw = !hud.Pisze && !hud.MenuWidoczne && !Zewnatrz && przejscieT < 0;
        if (klaw && wBaraku && Input.IsActionJustPressed("wlaz"))
        {
            if (omow.Visible) omow.Pokaz(false);
            else if (odprawaPoLocie && odprawaByla && zdanieNr < 0) { if (siec.JestHostem) { if (MozeNastepnyLot()) { NastepnyLot(); return; } } else Meldunek("Następny lot zaczyna gospodarz gry."); }
            else if (zdanieNr < 0) { zdanieNr = 0; zdanieT = 0; } else { zdanieNr++; zdanieT = 0; }
        }
        if (MowiOficer is { } m) { zdanieT += dt; if (!glosOficera.Mowi(m) && zdanieT > (glosOficera.Nagrane(m) ? 0 : m.Czas)) { zdanieNr++; zdanieT = 0; } }
        if (odprawa != null && zdanieNr >= odprawa.Count) { zdanieNr = -1; odprawaByla = true;
            if (odprawaPoLocie) { mapa.Otworz(false); omow.Pokaz(true); Meldunek(siec.JestHostem ? "Koniec omówienia. E w baraku — następny lot." : "Koniec omówienia. Następny lot zaczyna gospodarz gry."); }
            else Meldunek("Koniec odprawy. Wyjdź z baraku i idź ścieżką na molo do motorówki. Zawiezie cię do naszego samolotu za niszczycielami."); }
        ZglosOmowienie();
        glosOficera.Krok(MowiOficer, wyspy.Budynki, dt);
        PokazNapis(MowiOficer is { } mz ? "Oficer odpraw: " + mz.Tekst : "");
    }

    /// <summary>Podpowiedź na dole ekranu, gdy gracz jest w bazie; null = nie w bazie.</summary>
    string? PodpowiedzBazy()
    {
        if (!naBazie || zew is not { S: PozaSamolotem.Stan.NaLadzie }) return null;
        if (rejs != null) return PodpowiedzRejsu();
        if (omow.Visible) return "E albo O — odłóż raport";
        if (odprawaPoLocie)
        {
            if (MowiOficer != null) return "E — następne zdanie   ·   WASD — idź, Shift — biegnij";
            if (BazaLadowa.WBaraku(zew.Swiat)) return !odprawaByla ? "E — posłuchaj omówienia" : (siec.JestHostem ? "E — następny lot   ·   " : "Następny lot zaczyna gospodarz gry   ·   ") + "O — raport z lotu";
            var q = BazaLadowa.Lokalnie(zew.Swiat); double dq = Math.Sqrt((q.X - 76) * (q.X - 76) + (q.Z - 40) * (q.Z - 40));
            return $"Oficer czeka w baraku odpraw, {dq:F0} m, z mola ścieżką w głąb wyspy   ·   WASD — idź, Shift — biegnij";
        }
        if (BazaLadowa.PrzyLodzi(zew.Swiat)) return "E — wsiądź do motorówki i płyń do samolotu";
        if (MowiOficer != null) return "E — następne zdanie   ·   WASD — idź, Shift — biegnij";
        if (BazaLadowa.WBaraku(zew.Swiat)) return (odprawaByla ? "E — posłuchaj odprawy jeszcze raz   ·   " : "E — posłuchaj odprawy   ·   ") + "wyjście za tobą";
        var b = BazaLadowa.Lokalnie(zew.Swiat); double d = Math.Sqrt((b.X + 18) * (b.X + 18) + (b.Z - 63) * (b.Z - 63));
        return $"Motorówka czeka przy molo, {d:F0} m   ·   WASD — idź, Shift — biegnij";
    }

    void PokazNapis(string s)
    {
        if (napisOdprawy == null)
        {
            if (s == "") return;
            napisOdprawy = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = Control.MouseFilterEnum.Ignore };
            napisOdprawy.AnchorLeft = 0.12f; napisOdprawy.AnchorRight = 0.88f; napisOdprawy.AnchorTop = 0.70f; napisOdprawy.AnchorBottom = 0.86f;
            napisOdprawy.AddThemeFontSizeOverride("font_size", 24); napisOdprawy.AddThemeColorOverride("font_color", new Color(0.97f, 0.94f, 0.84f));
            napisOdprawy.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.9f)); napisOdprawy.AddThemeConstantOverride("outline_size", 8);
            hud.AddChild(napisOdprawy);
        }
        napisOdprawy.Text = s; napisOdprawy.Visible = s != "" && !hud.MenuWidoczne;
    }

    /// <summary>Zrzuty: --baza_ujecia=x,y,z,kurs,pochylenie,zdanie;… (układ bazy, y = oczy, stopnie, zdanie −1 = cisza) → plik_N.png.</summary>
    bool KrokUjecBazy(out W3 poz, out Basis b)
    {
        poz = default; b = Basis.Identity;
        if (bazaUjecia == "") return false;
        var l = bazaUjecia.Split(';');
        if (bazaUjNr < 0 && czasGry >= czekaj && wyspy.Gotowe) { bazaUjNr = 0; bazaUjKlatki = 0; }
        else if (bazaUjNr >= 0 && ++bazaUjKlatki > 9)
        {
            GetViewport().GetTexture().GetImage().SavePng(zrzut.Replace(".png", $"_{bazaUjNr}.png")); GD.Print($"UJECIE_BAZY {bazaUjNr}"); bazaUjKlatki = 0;
            if (++bazaUjNr >= l.Length) { GD.Print("ZRZUT baza koniec"); bazaUjecia = ""; GetTree().Quit(); return false; }
        }
        hud.Visible = false;
        var p = Array.ConvertAll(l[Math.Max(0, bazaUjNr)].Split(','), x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture));
        poz = BazaLadowa.Swiat(new W3(p[0], p[1], p[2])); b = new Basis(Vector3.Up, (float)(-p[3] * Jedn.Deg)) * new Basis(Vector3.Right, (float)(p[4] * Jedn.Deg));
        if (bazaPoLocie && raport == null) { raport = RaportDemo(); raport.Atak = StanAtaku.Zatopiony; raport.WynikZameldowany = true; omow.R = raport; }
        if (p.Length > 6)
        {   // siódma liczba: ktoś siedzi na miejscu o tym numerze (BazaLadowa.Siedzenia)
            if (ujecieSiedzi == null) { ujecieSiedzi = ZrobAwatar("Kowalski"); wnetrze.AddChild(ujecieSiedzi); }
            int nr = (int)p[6]; AwatarWSwiecie(ujecieSiedzi, PozaSamolotem.KodSiedzi, BazaLadowa.Swiat(BazaLadowa.Siedzenia[nr].Poz), (float)BazaLadowa.Siedzenia[nr].Yaw - KursKlatki() + 0.5f, 0, nr, 1, false);
        }
        int zd = p.Length > 5 ? (int)p[5] : -1; zdanieNr = zd; zdanieT = 0; zdanieCzeka = 1e9;
        return true;
    }
}
