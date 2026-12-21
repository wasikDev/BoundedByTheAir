// HUD lotu testowego (telemetria tekstowa, odświeżana 10×/s — tanio), pomoc pod F1 i menu startowe.
using System;
using System.Text;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Hud : CanvasLayer
{
    Label misjaL = null!;
    Label radioL = null!;   // stanowisko radia: Morse nadawany i odbierany, lista depesz
    Label tel = null!, kom = null!, pomoc = null!, podpowiedz = null!, siecInfo = null!, celownikOpis = null!, meldunkiL = null!;
    Control celownik = null!;
    PanelContainer dymek = null!;          // podpowiedź nad kursorem: tabliczka jak papierowa etykieta z epoki
    ColorRect kreska = null!;
    Label dymekNazwa = null!, dymekStan = null!, dymekGdzie = null!, dymekJak = null!;
    PanelContainer menu = null!;
    LineEdit nazwa = null!, adres = null!;
    Label status = null!;
    Button przyciskWznow = null!;
    double odswiez;
    public bool MenuWidoczne => menu.Visible || Pisze || ustawienia.Visible;
    MenuUstawien ustawienia = null!;      // okno ustawień (src/Gra/MenuUstawien.cs)
    Label fps = null!;
    // zgłoszenie błędu / notatka (F12): okienko z polem tekstu; zapis robi Gra (zrzut + stan)
    PanelContainer zgl = null!;
    LineEdit zglTekst = null!;
    public bool Pisze => zgl != null && zgl.Visible;
    public event Action<string>? Zgloszenie;
    public void OtworzZgloszenie()
    {
        zgl.Visible = true; zglTekst.Text = ""; zglTekst.GrabFocus();
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }
    public void ZamknijZgloszenie() { zgl.Visible = false; zglTekst.ReleaseFocus(); }
    public event Action<int, string>? Start;
    /// <summary>Czysty ekran (N): bez telemetrii, misji, graczy, komunikatów, meldunków, celownika, tabliczek i podpisów nad postaciami.
    /// Klikanie w kabinie działa dalej. Menu, ustawienia, pomoc F1, F12, mapa i omówienie otwierane ręcznie pokazują się normalnie.</summary>
    public bool Czysty;
    /// <summary>Stan km na stanowisku strzelca (amunicja, zacięcie) — w miejscu podpowiedzi, gdy gracz stoi przy broni.</summary>
    public string KmOpis = "";
    public string NaprawaOpis = "";   // naprawa instalacji w locie (Gra.NaprawaLokalna)

    public override void _Ready()
    {
        var font = new SystemFont { FontNames = new[] { "Consolas", "DejaVu Sans Mono", "Liberation Mono", "monospace" } };
        Label L(Vector2 poz, int rozm, HorizontalAlignment wyr = HorizontalAlignment.Left)
        {
            var l = new Label { Position = poz, HorizontalAlignment = wyr };
            l.AddThemeFontOverride("font", font);
            l.AddThemeFontSizeOverride("font_size", rozm);
            l.AddThemeColorOverride("font_color", new Color(0.92f, 1f, 0.88f));
            l.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.85f));
            l.AddThemeConstantOverride("shadow_offset_x", 1); l.AddThemeConstantOverride("shadow_offset_y", 1);
            AddChild(l);
            return l;
        }
        tel = L(new Vector2(16, 12), 15);
        siecInfo = L(new Vector2(16, 0), 14);
        kom = L(new Vector2(0, 120), 26, HorizontalAlignment.Center);
        kom.AnchorLeft = kom.AnchorRight = 0.5f; kom.AnchorTop = kom.AnchorBottom = 0;
        kom.OffsetLeft = -620; kom.OffsetRight = 620; kom.OffsetTop = 120; kom.OffsetBottom = 160;
        kom.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        kom.AddThemeColorOverride("font_color", new Color(1f, 0.55f, 0.35f));
        podpowiedz = L(new Vector2(0, -80), 20, HorizontalAlignment.Center);
        podpowiedz.AnchorLeft = podpowiedz.AnchorRight = 0.5f; podpowiedz.AnchorTop = podpowiedz.AnchorBottom = 1;
        podpowiedz.OffsetLeft = -620; podpowiedz.OffsetRight = 620; podpowiedz.OffsetTop = -80; podpowiedz.OffsetBottom = -50;
        podpowiedz.GrowVertical = Control.GrowDirection.Begin; podpowiedz.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        pomoc = L(new Vector2(-560, 12), 14);
        pomoc.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        pomoc.Text = TekstPomocy;
        pomoc.Visible = false;
        zgl = new PanelContainer { Visible = false };
        zgl.SetAnchorsPreset(Control.LayoutPreset.Center);
        zgl.Position = new Vector2(-330, -60); zgl.Size = new Vector2(660, 0);
        var zv = new VBoxContainer();
        var zt = new Label { Text = "ZGŁOSZENIE / NOTATKA (F12) — opisz, co się stało. Enter = zapisz, Esc = anuluj.\nZapisuje się też zrzut ekranu i stan samolotu." };
        zt.AddThemeFontOverride("font", font); zt.AddThemeFontSizeOverride("font_size", 15);
        zglTekst = new LineEdit { CustomMinimumSize = new Vector2(640, 34), PlaceholderText = "np. lewy silnik zgasł po przełączeniu zbiornika" };
        zglTekst.AddThemeFontOverride("font", font); zglTekst.AddThemeFontSizeOverride("font_size", 16);
        zglTekst.TextSubmitted += t => { ZamknijZgloszenie(); Zgloszenie?.Invoke(t); };
        zv.AddChild(zt); zv.AddChild(zglTekst); zgl.AddChild(zv);
        AddChild(zgl);
        // celownik kabiny: kropka na środku i opis elementu pod nią
        celownik = new ColorRect { Color = new Color(1, 1, 1, 0.75f), Size = new Vector2(4, 4), Position = new Vector2(-2, -2), MouseFilter = Control.MouseFilterEnum.Ignore };   // Ignore: inaczej kropka na środku zjada ruch myszy (rozglądanie)
        celownik.SetAnchorsPreset(Control.LayoutPreset.Center);
        celownik.Position = new Vector2(-2, -2);
        AddChild(celownik);
        celownikOpis = L(new Vector2(-400, 18), 17, HorizontalAlignment.Center);
        celownikOpis.SetAnchorsPreset(Control.LayoutPreset.Center);
        celownikOpis.Position = new Vector2(-400, 16);
        celownikOpis.Size = new Vector2(800, 60);
        // dymek: kremowy papier, ciemnobrązowa ramka, maszynopis; stan jak pieczątka
        var maszyna = new SystemFont { FontNames = new[] { "Courier New", "Courier Prime", "Nimbus Mono PS", "FreeMono", "Liberation Mono", "monospace" }, FontWeight = 600 };
        var styl = new StyleBoxFlat
        {
            BgColor = new Color(0.91f, 0.86f, 0.72f, 0.96f), BorderColor = new Color(0.30f, 0.23f, 0.14f),
            ShadowColor = new Color(0, 0, 0, 0.45f), ShadowSize = 3, ShadowOffset = new Vector2(1, 2),
            ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 4, ContentMarginBottom = 5,
        };
        styl.SetBorderWidthAll(1); styl.SetCornerRadiusAll(2);
        dymek = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        dymek.AddThemeStyleboxOverride("panel", styl);
        var kol = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        kol.AddThemeConstantOverride("separation", 1);
        dymek.AddChild(kol);
        Label D(int rozm, Color c)
        {
            var l = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
            l.AddThemeFontOverride("font", maszyna);
            l.AddThemeFontSizeOverride("font_size", rozm);
            l.AddThemeColorOverride("font_color", c);
            kol.AddChild(l);
            return l;
        }
        dymekNazwa = D(12, new Color(0.13f, 0.10f, 0.06f));
        dymekGdzie = D(10, new Color(0.38f, 0.32f, 0.22f));
        kreska = new ColorRect { Color = new Color(0.30f, 0.23f, 0.14f, 0.6f), CustomMinimumSize = new Vector2(0, 1), MouseFilter = Control.MouseFilterEnum.Ignore };
        kol.AddChild(kreska);
        dymekStan = D(12, new Color(0.58f, 0.10f, 0.06f));
        dymekJak = D(10, new Color(0.38f, 0.32f, 0.22f));
        AddChild(dymek);
        misjaL = L(new Vector2(-560, 10), 15, HorizontalAlignment.Right);
        misjaL.AnchorLeft = misjaL.AnchorRight = 1; misjaL.AnchorTop = misjaL.AnchorBottom = 0;
        misjaL.OffsetLeft = -640; misjaL.OffsetRight = -16; misjaL.OffsetTop = 10; misjaL.OffsetBottom = 130;
        misjaL.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        misjaL.AddThemeColorOverride("font_color", new Color(0.85f, 0.95f, 1f));
        meldunkiL = L(new Vector2(-500, -260), 19, HorizontalAlignment.Center);
        // kotwice w środku dołu ekranu, prostokąt 1000 px przez przesunięcia (samo Position po presecie dawało ujemne x
        // przy innych rozdzielczościach — tekst wychodził za lewą krawędź); rośnie w górę, gdy meldunków przybywa
        meldunkiL.AnchorLeft = meldunkiL.AnchorRight = 0.5f; meldunkiL.AnchorTop = meldunkiL.AnchorBottom = 1f;
        meldunkiL.OffsetLeft = -500; meldunkiL.OffsetRight = 500; meldunkiL.OffsetTop = -360; meldunkiL.OffsetBottom = -190;   // nad panelami radia/radaru (prawy dół)
        meldunkiL.GrowVertical = Control.GrowDirection.Begin;
        meldunkiL.VerticalAlignment = VerticalAlignment.Bottom;
        meldunkiL.AutowrapMode = TextServer.AutowrapMode.WordSmart;   // długie meldunki zawijają się zamiast wychodzić za ekran
        meldunkiL.AddThemeColorOverride("font_color", new Color(1f, 0.92f, 0.6f));
        radioL = L(new Vector2(-660, -16), 16);
        radioL.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        radioL.OffsetLeft = -680; radioL.OffsetRight = -16; radioL.OffsetTop = -150; radioL.OffsetBottom = -16;
        radioL.GrowVertical = Control.GrowDirection.Begin;
        radioL.VerticalAlignment = VerticalAlignment.Bottom;
        radioL.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        radioL.AddThemeColorOverride("font_color", new Color(0.8f, 1f, 0.75f));
        siecInfo.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        siecInfo.Position = new Vector2(16, -120);
        siecInfo.GrowVertical = Control.GrowDirection.Begin;   // lista rośnie w górę od dołu ekranu
        siecInfo.OffsetTop = -12; siecInfo.OffsetBottom = -12;

        // menu
        menu = new PanelContainer();
        menu.SetAnchorsPreset(Control.LayoutPreset.Center);
        menu.CustomMinimumSize = new Vector2(460, 0);
        menu.Position = new Vector2(-230, -200);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        menu.AddChild(v);
        var tyt = new Label { Text = "PBM-3D Mariner — lot testowy\nPacyfik, Wyspy Marshalla, styczeń 1944", HorizontalAlignment = HorizontalAlignment.Center };
        tyt.AddThemeFontSizeOverride("font_size", 20);
        v.AddChild(tyt);
        nazwa = new LineEdit { Text = "Pilot", PlaceholderText = "Twoje imię" };
        v.AddChild(new Label { Text = "Imię gracza:" }); v.AddChild(nazwa);
        // pora dnia i pogoda: wybiera host (albo gracz solo); klienci dostają je od hosta
        var hPora = new HBoxContainer(); var hPog = new HBoxContainer();
        poraWyb = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foreach (var n in Mariner.Sim.Pogoda.PoryNazwy) poraWyb.AddItem(n);
        poraWyb.AddItem("Losowo");
        pogodaWyb = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foreach (var n in Mariner.Sim.Pogoda.Nazwy) pogodaWyb.AddItem(n);
        pogodaWyb.AddItem("Losowo (jak w styczniu)");
        int ip = Ustawienia.D.PoraDnia, ig = Ustawienia.D.Pogoda;
        poraWyb.Selected = ip < 0 || ip >= Mariner.Sim.Pogoda.PoryNazwy.Length ? Mariner.Sim.Pogoda.PoryNazwy.Length : ip;
        pogodaWyb.Selected = ig < 0 || ig > 3 ? 4 : ig;
        poraWyb.ItemSelected += i => { Ustawienia.D.PoraDnia = WybranaPora; Ustawienia.Zapisz(); };
        pogodaWyb.ItemSelected += i => { Ustawienia.D.Pogoda = WybranaPogoda; Ustawienia.Zapisz(); };
        hPora.AddChild(new Label { Text = "Pora dnia:", CustomMinimumSize = new Vector2(90, 0) }); hPora.AddChild(poraWyb);
        hPog.AddChild(new Label { Text = "Pogoda:", CustomMinimumSize = new Vector2(90, 0) }); hPog.AddChild(pogodaWyb);
        var bSolo = new Button { Text = "Lot solo" };
        var bHost = new Button { Text = $"Hostuj grę (port UDP {Siec.Port})" };
        adres = new LineEdit { Text = "127.0.0.1", PlaceholderText = "Adres IP hosta" };
        var bDol = new Button { Text = "Dołącz do hosta" };
        przyciskWznow = new Button { Text = "Wróć do lotu", Visible = false };
        var bUst = new Button { Text = "Ustawienia (grafika, mysz, dźwięk)" };
        var bWyj = new Button { Text = "Wyjście" };
        status = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        v.AddChild(przyciskWznow); v.AddChild(hPora); v.AddChild(hPog); v.AddChild(bSolo); v.AddChild(bHost); v.AddChild(new Label { Text = "Adres hosta:" }); v.AddChild(adres); v.AddChild(bDol); v.AddChild(bUst); v.AddChild(bWyj); v.AddChild(status);
        var siec = () => GetNode<Siec>("../Siec");
        bSolo.Pressed += () => { siec().NazwaLokalna = nazwa.Text; Start?.Invoke(0, ""); };
        bHost.Pressed += () => { siec().NazwaLokalna = nazwa.Text; Start?.Invoke(1, ""); };
        bDol.Pressed += () => { siec().NazwaLokalna = nazwa.Text; Start?.Invoke(2, adres.Text.Trim()); };
        przyciskWznow.Pressed += () => { menu.Visible = false; Input.MouseMode = Input.MouseModeEnum.Captured; };
        bWyj.Pressed += () => GetTree().Quit();
        AddChild(menu);
        ustawienia = new MenuUstawien { Name = "MenuUstawien" };
        AddChild(ustawienia);
        bUst.Pressed += () => OtworzUstawienia();
        ustawienia.Zamkniete += () => menu.Visible = true;
        fps = L(new Vector2(-110, 0), 14, HorizontalAlignment.Right);
        fps.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        fps.Position = new Vector2(-110, -26); fps.Size = new Vector2(100, 20);
        fps.Visible = false;
    }

    /// <summary>Okno ustawień zamiast menu (po zamknięciu wraca menu).</summary>
    public void OtworzUstawienia(int zakladka = 0)
    {
        menu.Visible = false;
        ustawienia.Otworz(zakladka);
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    /// <summary>Esc przy otwartych ustawieniach: zapis i powrót do menu (true = obsłużone).</summary>
    public bool ZamknijUstawienia()
    {
        if (!ustawienia.Visible) return false;
        ustawienia.Zamknij();
        return true;
    }

    public override void _Process(double delta)
    {
        tel.Visible = siecInfo.Visible = podpowiedz.Visible = misjaL.Visible = meldunkiL.Visible = celownikOpis.Visible = !Czysty;
        fps.Visible = Ustawienia.D.LicznikFps && !Czysty;
        if (fps.Visible) fps.Text = $"{Engine.GetFramesPerSecond():F0} kl./s";
    }

    public void PokazMenu(bool widoczne, string st, bool wGrze = false)
    {
        if (!widoczne && ustawienia.Visible) ustawienia.Zamknij();   // zapisuje; Zamkniete pokaże menu, ale zaraz je chowamy
        menu.Visible = widoczne;
        status.Text = st;
        przyciskWznow.Visible = wGrze;
        foreach (var c in menu.GetChild(0).GetChildren())
            if (c is Button b && b != przyciskWznow && b.Text != "Wyjście" && !b.Text.StartsWith("Ustawienia")) b.Disabled = wGrze;
        poraWyb.Disabled = pogodaWyb.Disabled = wGrze;
    }

    OptionButton poraWyb = null!, pogodaWyb = null!;
    /// <summary>Indeks pory (Pogoda.PoryGodz) albo −1 = losowo.</summary>
    public int WybranaPora => poraWyb.Selected >= Mariner.Sim.Pogoda.PoryNazwy.Length ? -1 : poraWyb.Selected;
    /// <summary>RodzajPogody albo −1 = losowo.</summary>
    public int WybranaPogoda => pogodaWyb.Selected > 3 ? -1 : pogodaWyb.Selected;

    public void PrzelaczPomoc() => pomoc.Visible = !pomoc.Visible;

    /// <summary>Panel radiooperatora (pusty tekst = ukryty).</summary>
    public void PokazRadio(string tekst) { radioL.Text = tekst; radioL.Visible = tekst != "" && !Czysty && !menu.Visible; }

    /// <summary>Celownik i opis elementu kabiny pod wzrokiem; meldunki mechanika.</summary>
    /// <summary>Stały wiersz misji u góry ekranu (etap i to, co teraz zrobić).</summary>
    /// <summary>Zwraca element kabiny do podświetlenia (tryb nauki) albo −1.</summary>
    public int PokazMisje(float[]? t, string stanowisko = "", StanKabiny? kab = null)
    {
        if (t == null || t.Length < Tel.Ile || menu.Visible) { misjaL.Text = ""; return -1; }
        int e = (int)t[Tel.MisjaEtap];
        var etap = (Mariner.Sim.EtapMisji)e;
        string sektor = $"sektor {t[Tel.SektorNam]:000}° od bazy, {t[Tel.SektorOdl]:F0} km (±15 km)";
        string wspolne = etap switch
        {
            Mariner.Sim.EtapMisji.Odprawa or Mariner.Sim.EtapMisji.Patrol => sektor,
            Mariner.Sim.EtapMisji.Kontakt => "kontakt radarowy — zameldować bazie",
            Mariner.Sim.EtapMisji.Zameldowano or Mariner.Sim.EtapMisji.Powrot => "powrót do bazy, wodowanie ≤ 5 km od tendera",
            _ => "koniec lotu",
        };
        int kotw = t.Length > Tel.Kotwica ? (int)t[Tel.Kotwica] : 0;   // bit 0 opuszczona, 1 napięta, 2 wodowano (czeka kotwiczenie)
        if (etap == Mariner.Sim.EtapMisji.Powrot && (kotw & 4) != 0)
            wspolne = (kotw & 2) != 0 ? "kotwica trzyma — utrzymać 15 s przy tenderze" : (kotw & 1) != 0 ? "kotwica rzucona, lina luźna — poczekać na napięcie"
                : "wodowano — podejść do tendera (≤ 1,2 km), zwolnić < 6 kt, rzucić kotwicę (Insert)";
        int awar = t.Length > Tel.Awaryjne ? (int)t[Tel.Awaryjne] : 0;   // 1 wodowanie awaryjne, 2 kadłub zalewa, 4 załoga w pontonie, 8 samolot zatonął
        if ((awar & 1) != 0 && etap != Mariner.Sim.EtapMisji.Koniec)
        {
            float za = t[Tel.RatunekZa];
            string rat = za < 0 ? "SOS nie potwierdzony (radio: SOS DITCHING 4235 kHz)" : $"Dumbo za {(int)(za / 60)}:{(int)(za % 60):00}";
            wspolne = $"WODOWANIE AWARYJNE — {rat}" + ((awar & 8) != 0 ? ", samolot zatonął" : (awar & 2) != 0 ? ", KADŁUB ZALEWA: ponton End, opuść Kp0" : (awar & 4) != 0 ? "" : "; ponton End, opuszczenie Kp0");
        }
        bool szukanie = etap is Mariner.Sim.EtapMisji.Odprawa or Mariner.Sim.EtapMisji.Patrol;
        bool powrot = etap is Mariner.Sim.EtapMisji.Zameldowano or Mariner.Sim.EtapMisji.Powrot;
        bool kontakt = etap == Mariner.Sim.EtapMisji.Kontakt;
        string ty = stanowisko switch
        {
            "pilot" or "copilot" => szukanie ? $"start pod wiatr ({Mariner.Sim.Pogoda.WiatrZ:000}°), kurs od nawigatora, 1000–2000 ft, przelot 30 inHg / 2300 obr/min"
                : kontakt ? "trzymaj kurs i wysokość, czekaj na meldunek radia"
                : powrot && (kotw & 4) != 0 ? "kołuj do tendera (ok. 790 m od bazy), mała prędkość, Insert — kotwica; po zakotwiczeniu silniki na stop"
                : powrot ? "kurs na bazę od nawigatora, wodowanie pod wiatr, klapy ≤ 108 kt"
                : "F2 — nowy lot od bazy",
            "navigator" => szukanie ? (etap == Mariner.Sim.EtapMisji.Patrol ? "M: trasa do sektora, znos z dryfometru; czerwone linie od radia = namiar okrętu — dwie się przetną, tam kurs" : "M: wykreśl trasę do sektora, podaj kurs pilotom, sprawdzaj znos (dryfometr)")
                : kontakt ? "M: zaznacz pozycję okrętu z namiaru i odległości radaru"
                : powrot ? "M: kurs do bazy; fix z radaru (BEACON) albo radia (namiar BZ)"
                : "M: omówienie — zielony = prawdziwy ślad",
            "radar" => szukanie ? "SEARCH, OPERATE, ROTATE, strojenie ok. 30 %, zakres 20–50 Mm — szukaj echa okrętu"
                : kontakt ? "podaj namiar od dziobu i odległość echa nawigatorowi i radiu"
                : powrot ? "BEACON, strojenie ok. 62 % — odległość i namiar bazy dla nawigatora"
                : "radar STANDBY",
            "radio" => etap == Mariner.Sim.EtapMisji.Patrol ? "NASŁUCH WROGA: RAX LOW na CW, szukaj obcej telegrafii 380–520 kHz (okręt nadaje co kilka min); potem DZ ta sama częst., CW, LOOP, rama na minimum, B = namiar dla nawigatora"
                : szukanie ? "nasłuch bazy 4235 kHz: RAX MEDIUM na CW, zakres 3, strojenie ok. 20 %, TEL B (lampy grzeją się ok. 15 s); GO-9 zasilanie (rozgrzanie 30 s), kanał 2"
                : kontakt ? "depesza CONTACT do bazy: GO-9 rozgrzany, wysokie napięcie ON, kanał 2; Morse Spacją albo przycisk NADAJ (Enter / kartka M); odpowiedź na RAX"
                : powrot ? "radiolatarnia BZ 355 kHz — namiar ramą DZ (LOOP, minimum); zwiń antenę wleczoną przed wodowaniem"
                : "radio OFF",
            "waist_L" or "waist_P" => "obserwuj swoją burtę (morze, samoloty); LPM — ogień, R — rączka zamka / nowa skrzynka; krótkie serie, lufa się grzeje",
            "engineer" => szukanie ? "silniki i paliwo: temp. głowic < 260 °C, zbiorniki (lampka FUEL TRANSFER), napięcie 28 V"
                : powrot ? "czy paliwa starczy do bazy? przed wodowaniem mieszanka AUTO RICH"
                : "pilnuj silników i paliwa, meldunki u góry ekranu",
            _ => "usiądź przy stanowisku (F) — zadanie pojawi się tutaj",
        };
        // zimny samolot: na odprawie wiersz TY prowadzi przez rozruch stanowiska (ListaRozruchu.cs), potem zwykłe zadanie;
        // w locie radar i radio mają procedury etapu. Tryb nauki (Ustawienia): „BRAK: …” i podświetlenie elementu.
        int el = -1;
        if (kab != null)
        {
            var w = new ListaRozruchu.Wsk
            {
                Napiecie = t[Tel.Napiecie], Go9Grzanie = t[Tel.Go9Grzanie], RadarGrzanie = t[Tel.RadarGrzanie], ApuCisnOleju = t[Tel.ApuCisnOl],
                DzialaL = t[Tel.Dziala0] > 0.5f, DzialaP = t[Tel.Dziala1] > 0.5f, PradPrzyrz = t[Tel.PradPrzyrz] > 0.5f,
                AntenaWl = t[Tel.AntenaWl], BazaOdlM = t[Tel.BazaOdl],
            };
            ListaRozruchu.Podpowiedz? p = null;
            if (etap == Mariner.Sim.EtapMisji.Odprawa)
            {
                if (!(w.DzialaL && w.DzialaP)) wspolne = "rozruch z zimnego samolotu · " + wspolne;
                p = ListaRozruchu.Rozruch(stanowisko, kab, w);
            }
            else if (Ustawienia.D.TrybNauki) p = ListaRozruchu.WLocie(stanowisko, etap, kab, w);
            if (p is { } pp)
            {
                ty = Ustawienia.D.TrybNauki ? pp.Pelna : pp.Tekst;
                if (Ustawienia.D.TrybNauki) el = pp.Element;
            }
        }
        misjaL.Text = $"MISJA: {Mariner.Sim.Misja.OpisEtapu(e)} · {wspolne}\nTY: {ty}";
        return el;
    }

    public void PokazKabine(int el, StanKabiny k, bool zewn, System.Collections.Generic.List<(string Tekst, double Czas)> meldunki, Vector2 poz, bool kursor)
    {
        celownik.Visible = !zewn && !menu.Visible && !kursor && !Czysty;
        celownik.Modulate = el >= 0 ? new Color(1f, 0.85f, 0.3f) : new Color(1, 1, 1, 0.5f);
        if (el >= 0 && !Czysty)
        {
            var d = Kabina.Def[el];
            string jak = d.Rodzaj switch
            {
                RodzajEl.Ciagly => "przeciągnij LPM",
                RodzajEl.Chwilowy => "trzymaj LPM",
                _ => d.N == 2 ? "LPM przełącz" : "LPM / PPM",
            };
            if (d.Oslona != "" && k.W[Kabina.I(d.Oslona)] < 0.5f) jak = "najpierw podnieś osłonę";
            int naw = d.Nazwa.LastIndexOf(" (", StringComparison.Ordinal);
            string nazwa = naw > 0 && d.Nazwa.EndsWith(")") ? d.Nazwa[..naw] : d.Nazwa;
            string gdzie = naw > 0 && d.Nazwa.EndsWith(")") ? d.Nazwa[(naw + 2)..^1] : "";
            dymekNazwa.Text = nazwa.ToUpperInvariant();
            dymekGdzie.Text = gdzie;
            dymekGdzie.Visible = gdzie != "";
            dymekStan.Text = "▸ " + Kabina.Tekst(el, k.W[el]);
            dymekJak.Text = jak;
            // nazwa i aktualny stan (prośba użytkownika 2026-12-12; wcześniej 2026-12-10 tylko nazwa), bez podpowiedzi klawiszy
            dymekStan.Visible = true;
            dymekJak.Visible = kreska.Visible = false;
            dymekGdzie.Text = "nieaktywny";
            dymekGdzie.Visible = d.Nieaktywny;
            dymekNazwa.Modulate = d.Nieaktywny ? new Color(1, 1, 1, 0.6f) : Colors.White;
            dymek.Visible = true;
            dymek.ResetSize();
            var r = dymek.GetCombinedMinimumSize();
            var ekr = dymek.GetViewportRect().Size;
            var p = poz - new Vector2(r.X / 2, r.Y + (kursor ? 16 : 12));
            dymek.Position = new Vector2(Mathf.Clamp(p.X, 6, ekr.X - r.X - 6), Mathf.Clamp(p.Y, 6, ekr.Y - r.Y - 6));
        }
        else dymek.Visible = false;
        celownikOpis.Text = "";
        var sb = new StringBuilder();
        foreach (var (t, _) in meldunki) sb.Append(t).Append('\n');
        meldunkiL.Text = sb.ToString();
    }

    public void Pokaz(float[]? t, Siec siec, int fotel, InfoGracza ja, bool zewn, string komunikat, int bliskiFotel = -1, bool wazny = false)
    {
        kom.Text = komunikat;
        kom.Visible = !Czysty || wazny;   // stan połączenia (ponawianie, czekanie na hosta) widać też na czystym ekranie
        podpowiedz.Text = fotel < 0 && NaprawaOpis != "" ? NaprawaOpis : bliskiFotel >= 0 ? $"F — {(Gra.KluczeFoteli[bliskiFotel].StartsWith("waist") ? "stań przy km" : "usiądź")} ({Gra.NazwyFoteli[bliskiFotel]})"
            : fotel >= 0 ? KmOpis : "Chodzisz po kadłubie (WASD). Podejdź do stanowiska (fotel pilota, radio, nawigator, wieżyczki…) i naciśnij F.  C — kamera zewnętrzna,  V — widok z 3. osoby";
        odswiez -= GetProcessDeltaTime();
        if (odswiez > 0) return;
        odswiez = 0.1;
        var sb = new StringBuilder();
        foreach (var g in siec.Gracze.Values)
            sb.Append($"{g.Nazwa}{(g.Id == siec.MojeId ? " (ty)" : "")}{(g.Fotel >= 0 ? " — " + Gra.NazwyFoteli[g.Fotel] : "")}\n");
        if (siec.Gracze.Count > 1)
        {   // wolne stanowiska pre-alfy (żeby dołączający wiedział, gdzie iść)
            var zajete = new System.Collections.Generic.HashSet<int>();
            foreach (var g in siec.Gracze.Values) zajete.Add(g.Fotel);
            var wolne = new System.Collections.Generic.List<string>();
            foreach (var k in new[] { "pilot", "copilot", "engineer", "radio", "navigator", "radar" })
            {
                int i = Gra.KluczeFoteli.IndexOf(k);
                if (i >= 0 && !zajete.Contains(i)) wolne.Add(Gra.NazwyFoteli[i]);
            }
            if (wolne.Count > 0) sb.Append("wolne: ").Append(string.Join(", ", wolne)).Append('\n');
        }
        if (siec.Boty.Count > 0)
        {   // boty na wolnych stanowiskach (Gra/Boty.cs): usiądź (F), a bot ustąpi
            var l = new System.Collections.Generic.List<string>();
            foreach (var f in siec.Boty.Keys) if (f >= 0 && f < Gra.NazwyFoteli.Count) l.Add(Gra.NazwyFoteli[f]);
            l.Sort();
            sb.Append("boty: ").Append(string.Join(", ", l)).Append('\n');
        }
        siecInfo.Text = $"{siec.Status} · graczy: {siec.Gracze.Count}\n{sb}";
        if (t == null || t.Length < Tel.Ile) { tel.Text = ""; return; }
        string Wl(float x) => x > 0.5f ? "wł." : "WYŁ";
        string sil = Wejscie.WybranySilnik == 2 ? "oba" : (Wejscie.WybranySilnik == 0 ? "lewy" : "prawy");
        tel.Text =
            $"IAS {t[Tel.Ias],5:F0} kt   TAS {t[Tel.Tas],4:F0} kt   wys. {t[Tel.Wys] / Jedn.Ft,6:F0} ft   Vy {t[Tel.Vy] / Jedn.Ft * 60,6:F0} ft/min\n" +
            $"kurs {t[Tel.Kurs] / Jedn.Deg,4:F0}°   pochylenie {t[Tel.Poch] / Jedn.Deg,5:F1}°   przechylenie {t[Tel.Prze] / Jedn.Deg,6:F1}°\n" +
            $"przeciążenie {t[Tel.Nz],5:F2} g (maks. {t[Tel.MaxG]:F2})   α {t[Tel.Alfa] / Jedn.Deg,5:F1}°   ślizg {t[Tel.Beta] / Jedn.Deg,5:F1}°\n" +
            $"\nSILNIKI (przepustnica: {sil})        lewy      prawy\n" +
            $"  przepustnica              {t[Tel.Przep0] * 100,5:F0}%    {t[Tel.Przep1] * 100,5:F0}%\n" +
            $"  ciśn. ładowania [inHg]    {t[Tel.Mp0],6:F1}    {t[Tel.Mp1],6:F1}\n" +
            $"  obroty [obr/min]          {t[Tel.Obr0],6:F0}    {t[Tel.Obr1],6:F0}\n" +
            $"  regulator [obr/min]       {1200 + 1600 * t[Tel.Dzw0],6:F0}    {1200 + 1600 * t[Tel.Dzw1],6:F0}\n" +
            $"  moc [KM]                  {t[Tel.Moc0],6:F0}    {t[Tel.Moc1],6:F0}\n" +
            $"  ciąg [kN]                 {t[Tel.Ciag0] / 1000,6:F1}    {t[Tel.Ciag1] / 1000,6:F1}\n" +
            $"  kąt łopat [°]             {t[Tel.Kat0],6:F1}    {t[Tel.Kat1],6:F1}\n" +
            $"  pracuje / chorągiewka     {(t[Tel.Dziala0] > 0.5f ? "tak" : "STOI")}/{(t[Tel.Chor0] > 0.5f ? "TAK" : "nie")}   {(t[Tel.Dziala1] > 0.5f ? "tak" : "STOI")}/{(t[Tel.Chor1] > 0.5f ? "TAK" : "nie")}\n" +
            $"  olej [psi / °C]          {t[Tel.CisnOl0],4:F0}/{t[Tel.TempOl0],3:F0}    {t[Tel.CisnOl1],4:F0}/{t[Tel.TempOl1],3:F0}\n" +
            $"  ciśn. paliwa [psi]        {t[Tel.CisnPal0],6:F0}    {t[Tel.CisnPal1],6:F0}\n" +
            $"elektryka {t[Tel.Napiecie],4:F1} V, akumulator {t[Tel.Akum] * 100:F0}%   podciśnienie {t[Tel.Podcisnienie]:F1} inHg   autopilot {(t[Tel.ApWl] > 0.5f ? "WŁ." : "wył.")}\n" +
            $"losowe awarie: {(t[Tel.LosoweAwarie] > 0.5f ? "wł." : "wył.")}   (F10 — ukryj te dane, N — cały ekran)\n" +
            $"\nklapy {t[Tel.KlapyKat] * 40,4:F0}° (nastawa {t[Tel.KlapyNast] * 40:F0}°)   trymer wys. {t[Tel.TrymW] * 100,4:F0}%   kier. {t[Tel.TrymK] * 100,4:F0}%\n" +
            $"masa {t[Tel.Masa],6:F0} lb   paliwo {t[Tel.Paliwo],6:F0} lb\n" +
            $"ugięcie końcówek L/P {t[Tel.UgL],5:F2} / {t[Tel.UgR],5:F2} m (limit 1,20; złom 1,80){(t[Tel.PogL] + t[Tel.PogR] != 0 ? "  POGIĘTE" : "")}\n" +
            (t[Tel.NaWodzie] > 0.5f ? $"NA WODZIE: zanurzenie {t[Tel.Zanurz]:F2} m   trym {t[Tel.Poch] / Jedn.Deg:F1}°   maks. uderzenie {t[Tel.Uderz]:F2} g\n" : $"nad wodą {t[Tel.NadWoda],6:F1} m\n") +
            $"stan morza ×{t[Tel.Morze]:F1}   wiatr {Mariner.Sim.Pogoda.WiatrZ:000}° {Mariner.Sim.Pogoda.WiatrKt:F0} kt   {Mariner.Sim.Pogoda.NazwyKrotkie[(int)Mariner.Sim.Pogoda.Rodzaj]}{(t[Tel.Pauza] > 0.5f ? "   PAUZA" : "")}\n" +
            (fotel >= 0 ? $"\nsiedzisz: {Gra.NazwyFoteli[fotel]} (F — wstań)" : "\nstoisz") + (zewn ? "   [kamera zewnętrzna]" : "") + "   F1 — pomoc";
    }

    const string TekstPomocy =
@"STEROWANIE (w fotelu pilota)
 W / S          drążek od siebie / do siebie
 A / D          lotki (przechylenie)
 Q / E          pedały (ster kierunku)
 Shift / Ctrl   przepustnice + / −
 1 / 2 / 3      przepustnica: lewy / prawy / oba
 Y / H          obroty śmigieł (regulator) + / −
 ] / [          klapy: przełącznik DOWN / UP, póki trzymasz
 T / G          trymer wysokości: nos w górę / w dół
 Z / X          trymer kierunku
 K              chorągiewka wybranego śmigła
 I              zapłon wybranego silnika (OFF / BOTH)
 U              mechanik: rozruch wybranego silnika
 M              nawigator: arkusz nawigacyjny (przy stole nawigatora); przy radiu: kartka ze spisem depesz
 Spacja         radio: klucz telegraficzny (Morse)
 PgUp / PgDn    radio: wybór depeszy z listy (albo klik na kartce, M)
 Enter          radio: NADAJ wybraną depeszę kluczem automatycznym; Backspace = przerwij
 O              omówienie lotu (raport dla całej załogi; w locie wstępny)
 F12            zgłoszenie błędu / notatka (zapis + zrzut ekranu)

KABINA (w fotelu kursor myszy, stojąc celownik na środku ekranu)
 Alt (trzymaj)  w fotelu: rozglądanie myszą
 kółko          przybliżenie / oddalenie     środkowy  bez przybliżenia
 Num 8/2/4/6    przesuń głowę góra/dół/lewo/prawo (trzymaj)   Num 5  głowa na środek
 LPM            przełącz / następna pozycja; przy dźwigniach i
                pokrętłach przytrzymaj i przeciągnij (kółko w trakcie = dokładnie)
 PPM            poprzednia pozycja
 przełączniki pod klapką: najpierw podnieś klapkę (osobny klik)
 joystick: drążek = lotki i ster wys., prawa gałka X = pedały

GRACZ
 F              usiądź / wstań (piloci, radio, radar, nawigator, mechanik, bombardier, wieżyczki, burty)
 WASD + mysz    chodzenie po kadłubie (stojąc)
 C              kamera zewnętrzna (mysz obraca, kółko przybliża)
 V              widok z 3. osoby: za samolotem (mysz rozgląda się, kółko oddala, środkowy przycisk — za ogon)
 Esc            menu (tam: Ustawienia — grafika, mysz, dźwięk)
 L              checklisty na podkładce (kolejne strony, po ostatniej chowa)

LOT TESTOWY (pilot lub host)
 F2  na wodę     F3  w powietrze (3000 ft, 140 kt)
 F4  masa 44/50/56 tys. lb    F5  stan morza    P  pauza
 F6  losowe awarie wł./wył.   F7  awaria teraz   F8  napraw wszystko
 F9  zimny start (silniki stoją)   F10 dane na ekranie   F11 lista awarii
 N   czysty ekran: chowa wszystkie napisy (klikanie w kabinie działa dalej)

START Z WODY wg instrukcji: klapy 20°, trymer lekko na nos w górę,
pełna moc (52,5 inHg, 2800 obr/min), przez ""garb"" pozwól łodzi
wybrać trym, na redanie lekko ściągnij, oderwanie ok. 70–80 kt.
Klapy ≤ 108 kt, Vne 210 kt, przechylenie do 60° tylko ≤ 48 000 lb.";
}
