// HUD lotu testowego (telemetria tekstowa, odświeżana 10×/s — tanio), pomoc pod F1 i menu startowe.
using System;
using System.Text;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Hud : CanvasLayer
{
    public bool WBazie;   // gracz jest w bazie albo w łodzi (GraBaza.cs), nie na pokładzie
    Label misjaL = null!;
    Label radioL = null!;   // stanowisko radia: Morse nadawany i odbierany, lista depesz
    Label tel = null!, kom = null!, pomoc = null!, podpowiedz = null!, siecInfo = null!, celownikOpis = null!;
    PanelMeldunkow meldunkiP = null!;
    IkonyAlarmow ikony = null!;
    public KartkaRozkazow Rozkazy = null!;
    public KartkaApteczki Apteczka = null!;
    static readonly Color PapierNoca = new(0.62f, 0.58f, 0.52f);
    Control celownik = null!;
    PanelContainer dymek = null!;          // podpowiedź nad kursorem: tabliczka jak papierowa etykieta z epoki
    ColorRect kreska = null!;
    Label dymekNazwa = null!, dymekStan = null!, dymekGdzie = null!, dymekJak = null!;
    MenuGlowne menu = null!;
    double odswiez;
    public bool MenuWidoczne => menu.Visible || Pisze || ustawienia.Visible;
    MenuUstawien ustawienia = null!;      // okno ustawień (src/Gra/MenuUstawien.cs)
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
    /// <summary>Lornetka przy oczach: bez kropki celownika na środku.</summary>
    public bool Lornetka;
    /// <summary>Czysty ekran (N): bez telemetrii, misji, graczy, komunikatów, meldunków, celownika, tabliczek i podpisów nad postaciami.
    /// Klikanie w kabinie działa dalej. Menu, ustawienia, pomoc F1, F12, mapa i omówienie otwierane ręcznie pokazują się normalnie.</summary>
    public bool Czysty;
    /// <summary>Stan km na stanowisku strzelca (amunicja, zacięcie) — w miejscu podpowiedzi, gdy gracz stoi przy broni.</summary>
    public string KmOpis = "";
    public string AmunicjaOpis = "";  // skrzynki amunicji (Gra.AmunicjaLokalna)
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
            l.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.7f)); l.AddThemeConstantOverride("outline_size", 4);   // jasne płyty (mechanik, szyby) nie zjadają liter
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
        // meldunki (PanelMeldunkow.cs): kartki po lewej nad listą graczy, rosną w górę
        meldunkiP = new PanelMeldunkow { Name = "Meldunki" };
        meldunkiP.AnchorLeft = meldunkiP.AnchorRight = 0; meldunkiP.AnchorTop = meldunkiP.AnchorBottom = 1f;
        meldunkiP.GrowVertical = Control.GrowDirection.Begin;
        AddChild(meldunkiP);
        ikony = new IkonyAlarmow { Name = "Ikony" };
        ikony.AnchorLeft = ikony.AnchorRight = 1;
        ikony.OffsetLeft = -640; ikony.OffsetRight = -16;
        AddChild(ikony);
        Rozkazy = new KartkaRozkazow { Name = "KartkaRozkazow" };
        AddChild(Rozkazy);
        Apteczka = new KartkaApteczki { Name = "KartkaApteczki" };
        AddChild(Apteczka);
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
        siecInfo.AutowrapMode = TextServer.AutowrapMode.WordSmart;   // długa lista botów nie wchodzi pod panel radia (szerokość: Rozmiesc)

        // menu główne / pauza (src/Gra/MenuGlowne.cs)
        menu = new MenuGlowne { Name = "MenuGlowne" };
        AddChild(menu);
        var siec = () => GetNode<Siec>("../Siec");
        menu.Start += (tryb, adr) => { siec().NazwaLokalna = menu.Imie; Start?.Invoke(tryb, adr); };
        menu.Wznow += () => { menu.Visible = false; Input.MouseMode = Input.MouseModeEnum.Captured; };
        menu.Wyjscie += () => GetTree().Quit();
        menu.Pomoc += () => PrzelaczPomoc();
        menu.OkretBlisko += () => OkretBlisko?.Invoke();
        menu.UrwijCzesc += () => UrwijCzesc?.Invoke();
        menu.WyjdzDoMenu += () => WyjdzDoMenu?.Invoke();
        ustawienia = new MenuUstawien { Name = "MenuUstawien" };
        AddChild(ustawienia);
        menu.OtworzUstawienia += () => OtworzUstawienia();
        ustawienia.Zamkniete += () => menu.Visible = true;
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
        tel.Visible = siecInfo.Visible = podpowiedz.Visible = misjaL.Visible = meldunkiP.Visible = celownikOpis.Visible = !Czysty;
        meldunkiP.Visible &= Ustawienia.D.Napisy;
        ikony.Visible = !Czysty && !menu.Visible && Ustawienia.D.IkonyAlarmow;
        Rozmiesc();
        meldunkiP.Rozmiar = Ustawienia.D.RozmiarNapisow switch { 0 => 15, 2 => 25, _ => 19 };
    }

    /// <summary>Napisy nie nachodzą na siebie przy mniejszych oknach: meldunki na prawo od danych lotu (F10 je chowa) i nad listą graczy,
    /// lista graczy i botów na lewo od podpowiedzi.</summary>
    void Rozmiesc()
    {
        float szer = GetViewport().GetVisibleRect().Size.X;
        float lewy = tel.Visible && tel.Text != "" ? Mathf.Min(tel.GetMinimumSize().X + 40, szer * 0.45f) : 28;
        meldunkiP.OffsetLeft = lewy;
        meldunkiP.OffsetRight = lewy + Mathf.Min(560, szer * 0.42f);
        float lista = siecInfo.Visible && siecInfo.Text != "" ? siecInfo.GetMinimumSize().Y - siecInfo.OffsetBottom + 14 : 0;
        meldunkiP.OffsetBottom = -Mathf.Max(150, lista);
        meldunkiP.OffsetTop = meldunkiP.OffsetBottom - meldunkiP.GetCombinedMinimumSize().Y;
        ikony.OffsetTop = misjaL.Text == "" ? 12 : misjaL.OffsetTop + misjaL.GetMinimumSize().Y + 12;   // pod wierszem misji
        ikony.OffsetBottom = ikony.OffsetTop + 160;
        siecInfo.OffsetBottom = podpowiedz.Visible && podpowiedz.Text != "" ? -88 : -12;   // nad wierszem podpowiedzi
        siecInfo.OffsetRight = Mathf.Max(400, szer * 0.28f);   // zawija się na lewo od podpowiedzi F / stanu km i panelu radia
    }

    public void PokazMenu(bool widoczne, string st, bool wGrze = false)
    {
        if (!widoczne && ustawienia.Visible) ustawienia.Zamknij();   // zapisuje; Zamkniete pokaże menu, ale zaraz je chowamy
        menu.Pokaz(widoczne, st, wGrze);
    }

    /// <summary>Lista foteli dla wyboru stanowiska w menu (klucze SEAT_ i nazwy po polsku).</summary>
    public void UstawStanowiska(string[] klucze, string[] nazwy) => menu.UstawStanowiska(klucze, nazwy);
    public string WybraneStanowisko => menu.Stanowisko;
    public bool BotyWolne => menu.Boty;
    public bool StartWBazie => menu.StartWBazie;
    public event Action? WyjdzDoMenu, OkretBlisko, UrwijCzesc;
    /// <summary>Indeks pory (Pogoda.PoryGodz) albo −1 = losowo.</summary>
    public int WybranaPora => menu.WybranaPora;
    /// <summary>RodzajPogody albo −1 = losowo.</summary>
    public int WybranaPogoda => menu.WybranaPogoda;

    public void PrzelaczPomoc() => pomoc.Visible = !pomoc.Visible;

    /// <summary>Jedno zdanie „co teraz” z arkusza nawigatora (Nawigacja.CoTeraz); ustawia Gra.</summary>
    public Func<string>? ZadanieNawigatora;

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
        int stan = (int)t[Tel.Atak], kodIff = stan >> 4, atak = stan & 7;   // Misja.StanAtaku; bit 3 = wynik czeka na depeszę
        bool wAtaku = etap == Mariner.Sim.EtapMisji.Zameldowano && atak == (int)Mariner.Sim.StanAtaku.Trwa, wynik = (stan & 8) != 0 && etap != Mariner.Sim.EtapMisji.Koniec;
        string poAtaku = atak >= (int)Mariner.Sim.StanAtaku.Zatopiony ? Mariner.Sim.Misja.OpisAtaku(atak) + (wynik ? " (radio: zameldować wynik) · " : " · ") : "";
        string wspolne = etap switch
        {
            Mariner.Sim.EtapMisji.Zameldowano when wAtaku => "ATAK NA OKRĘT: bomby zrzuca bombardier, torpedy piloci; rezygnacja = odlecieć 11 Mm od okrętu",
            Mariner.Sim.EtapMisji.Odprawa or Mariner.Sim.EtapMisji.Patrol => sektor,
            Mariner.Sim.EtapMisji.Kontakt => "kontakt radarowy — zameldować bazie",
            Mariner.Sim.EtapMisji.Zameldowano or Mariner.Sim.EtapMisji.Powrot => poAtaku + "powrót do bazy, wodowanie ≤ 5 km od tendera",
            _ when WBazie => "koniec lotu, oficer omawia go w baraku odpraw",
            _ => "koniec lotu; motorówka przy lewym włazie burtowym za skrzydłem (E) zawiezie cię do bazy na omówienie",
        };
        int kotw = t.Length > Tel.Kotwica ? (int)t[Tel.Kotwica] : 0;   // bit 0 opuszczona, 1 napięta, 2 wodowano (czeka kotwiczenie)
        if (etap == Mariner.Sim.EtapMisji.Powrot && (kotw & 4) != 0)
            wspolne = (kotw & 1) != 0 ? "kotwica rzucona — silniki na stop i stać 15 s przy tenderze (≤ 1,2 km)"
                : "wodowano — podejść do tendera (≤ 1,2 km), zwolnić < 6 kt, rzucić kotwicę (4 lub Insert)";
        int awar = t.Length > Tel.Awaryjne ? (int)t[Tel.Awaryjne] : 0;   // 1 wodowanie awaryjne, 2 kadłub zalewa, 4 załoga w pontonie, 8 samolot zatonął
        if ((awar & 1) != 0 && etap != Mariner.Sim.EtapMisji.Koniec)
        {
            float za = t[Tel.RatunekZa];
            string rat = za < 0 ? "SOS nie potwierdzony (radio: SOS DITCHING 4235 kHz)" : $"Dumbo za {(int)(za / 60)}:{(int)(za % 60):00}";
            wspolne = $"WODOWANIE AWARYJNE — {rat}" + ((awar & 8) != 0 ? ", samolot zatonął" : (awar & 2) != 0 ? ", KADŁUB ZALEWA: ponton 5 (End), opuść 0 (num. 0)" : (awar & 4) != 0 ? "" : "; ponton End, opuszczenie Kp0");
        }
        if ((awar & 1) != 0 && etap == Mariner.Sim.EtapMisji.Koniec) wspolne = "koniec lotu, omówienie: O";
        bool szukanie = etap is Mariner.Sim.EtapMisji.Odprawa or Mariner.Sim.EtapMisji.Patrol;
        bool powrot = !wAtaku && etap is Mariner.Sim.EtapMisji.Zameldowano or Mariner.Sim.EtapMisji.Powrot;
        bool kontakt = etap == Mariner.Sim.EtapMisji.Kontakt;
        // gdzie teraz jest sektor i okręt, i co dalej (Sim/Prowadzenie.cs); tylko w trybie nauki
        var syt = Sytuacja(t, etap, wAtaku, kab);
        if (Ustawienia.D.TrybNauki && etap == Mariner.Sim.EtapMisji.Patrol) wspolne = $"sektor {t[Tel.SektorNam]:000}° / {t[Tel.SektorOdl]:F0} km od bazy, {Prowadzenie.GdzieSektor(syt)}";
        string? tyAtak = !wAtaku ? null : stanowisko switch
        {
            "pilot" => "kurs na okręt od nawigatora i radaru, ok. 1000 ft, 140 kt; gdy bombardier zaznaczy cel: skrzydła poziomo, wskazówka P.D.I. na środek. Torpeda: ≤ 800 ft, ≤ 200 kt, z boku, z ok. 1000 m",
            "copilot" => "czytaj pilotowi wysokość i prędkość; torpedy: klucz (pulpit 13), osłona i ZRZUT (pulpit 14)",
            "bombardier" => "tablica gotowa: B — celownik, LPM na okręcie = cel; zrzut idzie sam, seria domyślna 2 bomby. Po pudle nowe podejście",
            "navigator" => "M: kurs na okręt z namiaru radaru; po ataku od razu kurs do bazy",
            "radar" => "SEARCH: podawaj pilotom namiar i odległość okrętu (B = przekaż), zmniejszaj zakres przy zbliżaniu",
            "radio" => "GO-9 gotowy na kanale 2: po ataku depesza o wyniku (koniec listy: SUNK / DAMAGED / NO HITS)",
            "engineer" => "MAIN BUS 6 i prąd dla tablicy bomb; pilnuj temperatur na małej wysokości",
            "waist_L" or "waist_P" or "turret_bow" or "turret_dorsal" or "turret_tail" => "wypatruj okrętu i myśliwców, podawaj „na godzinie”; LPM — ogień, R — zacięcie",
            _ => null,
        };
        string ty = tyAtak ?? stanowisko switch
        {
            "radio" when wynik => $"depesza o wyniku ataku do bazy ({(atak == 2 ? "ENEMY SHIP SUNK" : atak == 3 ? "ENEMY SHIP DAMAGED" : "ATTACK MADE NO HITS")}): kartka M, koniec listy, Enter; potem radiolatarnia BZ 355 kHz",
            "copilot" when szukanie || kontakt => etap == Mariner.Sim.EtapMisji.Odprawa ? "pulpit z pilotem; QNH na wysokościomierzu, klapy na rozbieg, czytaj prędkość pilotowi"
                : "klapy i mieszankę po starcie sprawdź z mechanikiem, czytaj prędkość i wysokość, zmieniaj pilota przy sterach, wypatruj samolotów",
            "pilot" or "copilot" => szukanie ? $"start pod wiatr ({Mariner.Sim.Pogoda.WiatrZ:000}°), kurs od nawigatora, 1000–2000 ft, przelot 30 inHg / 2300 obr/min"
                : kontakt ? "trzymaj kurs i wysokość, czekaj na meldunek radia"
                : powrot && (kotw & 4) != 0 ? "kołuj do tendera (ok. 790 m od bazy), mała prędkość, 4 (Insert) — kotwica; po zakotwiczeniu silniki na stop"
                : powrot ? "kurs na bazę od nawigatora, wodowanie pod wiatr, klapy ≤ 108 kt"
                : WBazie ? "do baraku odpraw, na omówienie lotu" : (awar & 1) != 0 ? "F2 — nowy lot od bazy" : "zejdź do motorówki: lewy właz burtowy za skrzydłem, E (F2 — nowy lot bez powrotu do bazy)",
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
            "engineer" => szukanie ? "silniki i paliwo: temp. głowic < 218 °C, zbiorniki (lampka FUEL TRANSFER), napięcie 28 V"
                : powrot ? "czy paliwa starczy do bazy? przed wodowaniem mieszanka AUTO RICH"
                : "pilnuj silników i paliwa, meldunki u góry ekranu",
            "bombardier" => szukanie ? "obserwacja przed dziobem; B — celownik bombowy (tablica bomb MASTER ON; piloci: klucz bomb, pulpit 32)"
                : kontakt ? "tablica bomb: MASTER, stabilizator, szyny, zamki w górę, zapalniki NOSE & TAIL, AUTO.; B — celownik, LPM na okręcie = cel, piloci lecą według P.D.I.; zrzut idzie sam"
                : "obserwacja przed dziobem",
            "turret_bow" or "turret_dorsal" or "turret_tail" => "obserwuj swój sektor, melduj samoloty „na godzinie”; LPM — ogień, R — przeładowanie / zacięcie; krótkie serie",
            _ when WBazie && etap == Mariner.Sim.EtapMisji.Koniec => "do baraku odpraw, na omówienie lotu",
            _ when etap == Mariner.Sim.EtapMisji.Koniec && (awar & 1) == 0 => "zejdź do motorówki: lewy właz burtowy za skrzydłem, E",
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
                AntenaWl = t[Tel.AntenaWl], BazaOdlM = t[Tel.BazaOdl], Atak = wAtaku, KodIff = kodIff, Bomby = syt.Bomby,
                OkretKhz = etap == Mariner.Sim.EtapMisji.Patrol ? t[Tel.WrogKhz] : 0, OkretKat = t[Tel.CelNam], OkretNadaje = t[Tel.WrogNadT] >= 0, Noc = Mariner.Sim.Pogoda.Ciemno(t[Tel.Zegar]),
            };
            ListaRozruchu.Podpowiedz? p = null;
            if (etap == Mariner.Sim.EtapMisji.Odprawa)
            {
                if (!(w.DzialaL && w.DzialaP)) wspolne = "rozruch z zimnego samolotu · " + wspolne;
                p = ListaRozruchu.Rozruch(stanowisko, kab, w);
            }
            else if (Ustawienia.D.TrybNauki && !(wynik && stanowisko == "radio")) p = ListaRozruchu.WLocie(stanowisko, etap, kab, w);
            if (p is { } pp)
            {
                ty = Ustawienia.D.TrybNauki ? pp.Pelna : pp.Tekst;
                if (Ustawienia.D.TrybNauki) el = pp.Element;
            }
            else if (Ustawienia.D.TrybNauki && !(wynik && stanowisko == "radio") && Prowadzenie.Zadanie(stanowisko, syt, kab) is { } z) (ty, el) = z;
        }
        if (stanowisko == "navigator" && ZadanieNawigatora is { } zn && el < 0 && etap != Mariner.Sim.EtapMisji.Koniec
            && (etap != Mariner.Sim.EtapMisji.Odprawa || kab == null || ListaRozruchu.Rozruch(stanowisko, kab, new ListaRozruchu.Wsk { Napiecie = t[Tel.Napiecie], PradPrzyrz = t[Tel.PradPrzyrz] > 0.5f }) == null)) ty = "M — arkusz. " + zn();
        if (stanowisko is "pilot" or "copilot" && t[Tel.NawKurs] >= 0 && t[Tel.NaWodzie] < 0.5f && !syt.CelownikMaCel)
        {
            double sk = Nawigowanie.Roznica(t[Tel.NawKurs], t[Tel.Kurs] / Jedn.Deg);
            if (etap == Mariner.Sim.EtapMisji.Patrol && stanowisko == "pilot") ty = "1000–2000 ft, przelot 30 inHg / 2300 obr/min";   // po starcie, kurs już jest
            ty = $"KURS NAWIGATORA {t[Tel.NawKurs]:000}°, {(Math.Abs(sk) < 3 ? "trzymasz go" : $"skręć {Math.Abs(sk):F0}° w {(sk > 0 ? "prawo" : "lewo")}")} · {ty}";
        }
        misjaL.Text = $"MISJA: {Mariner.Sim.Misja.OpisEtapu(e)} · {wspolne}\nTY: {ty}" + (Ustawienia.D.TrybNauki && etap != Mariner.Sim.EtapMisji.Koniec ? "   (kropka: rozkaz i instrukcja)" : "");
        return el;
    }

    /// <summary>Położenie sektora i okrętu względem samolotu z telemetrii (Sim/Prowadzenie.cs).</summary>
    public static Prowadzenie.Sytuacja Sytuacja(float[] t, EtapMisji etap, bool atak, StanKabiny? kab)
    {
        double kurs = t[Tel.Kurs] / Jedn.Deg, zasieg = Systemy.ZasiegEcha(t[Tel.Wys]) * (t[Tel.RadarJakosc] > 0 ? t[Tel.RadarJakosc] : 1);
        var (so, sk) = Prowadzenie.Sektor(t[Tel.BazaOdl], t[Tel.BazaNam], kurs, t[Tel.SektorNam], t[Tel.SektorOdl]);
        int uz = (int)t[Tel.Uzbr], bomby = 0;
        for (int i = 2; i < 6; i++) bomby += uz >> i & 1;
        return new Prowadzenie.Sytuacja
        {
            Etap = etap, Atak = atak, SektorOdlM = so, SektorKat = sk, ZasiegEchaM = zasieg,
            Echo = kab != null && t[Tel.CelTonie] < 1 && Systemy.EchoCelu(kab, t[Tel.RadarNadaje] > 0.5f, t[Tel.CelOdl], t[Tel.CelNam], zasieg),
            // samo pole widzialności bez chmur po drodze: nocą i we mgle bliżej
            WidacOkret = t[Tel.CelOdl] < Mariner.Sim.Misja.ZasiegWzroku * (Mariner.Sim.Pogoda.Ciemno(t[Tel.Zegar]) ? 0.3 : 1),
            CelOdlM = t[Tel.CelOdl], CelKat = t[Tel.CelNam], CelKurs = t[Tel.CelKurs], CelKt = t[Tel.CelKt], KursDeg = kurs, WysM = t[Tel.Wys], Kt = t[Tel.Ias],
            CelownikMaCel = ((int)t[Tel.Celownik] & Tel.CelMa) != 0, CelownikT = t[Tel.CelT], Bomby = bomby, Torpedy = uz & 3,
        };
    }

    public void PokazKabine(int el, StanKabiny k, bool zewn, System.Collections.Generic.List<Komunikat> meldunki, string stanowisko, double czasGry, Vector2 poz, bool kursor, string stan = "")
    {
        celownik.Visible = !zewn && !Lornetka && !menu.Visible && !kursor && !Czysty;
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
            dymekStan.Text = "▸ " + (stan != "" ? stan : Kabina.Tekst(el, k.W[el]));   // stan: dokładniejszy opis z telemetrii (pompy)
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
            dymek.Position = new Vector2(Mathf.Clamp(p.X, 6, Mathf.Max(6, ekr.X - r.X - 6)), Mathf.Clamp(p.Y, 6, Mathf.Max(6, ekr.Y - r.Y - 6)));
        }
        else dymek.Visible = false;
        celownikOpis.Text = "";
        meldunkiP.Pokaz(meldunki, stanowisko, czasGry);
    }

    /// <summary>Ikony alarmów w rogu (Sim/Alarmy.cs).</summary>
    public void PokazAlarmy(Alarmy? a, string stanowisko, bool noc)
    {
        ikony.Stan = a; ikony.Stanowisko = stanowisko;
        ikony.Modulate = meldunkiP.Modulate = Rozkazy.Modulate = ikony.Modulate.Lerp(noc ? PapierNoca : Colors.White, 0.03f);   // papier w ciemnej kabinie nie razi
    }

    /// <summary>Podpowiedź ważniejsza niż zwykła z Pokaz (wołać po nim).</summary>
    public void Podpowiedz(string t) => podpowiedz.Text = t;

    public void Pokaz(float[]? t, Siec siec, int fotel, InfoGracza ja, bool zewn, string komunikat, int bliskiFotel = -1, bool wazny = false)
    {
        kom.Text = komunikat;
        kom.Visible = !Czysty || wazny;   // stan połączenia (ponawianie, czekanie na hosta) widać też na czystym ekranie
        podpowiedz.Text = fotel < 0 && NaprawaOpis != "" ? NaprawaOpis : fotel < 0 && AmunicjaOpis != "" ? AmunicjaOpis + (bliskiFotel >= 0 ? $"   ·   F — {Gra.NazwyFoteli[bliskiFotel]}" : "") : bliskiFotel >= 0 ? $"F — {(Gra.KluczeFoteli[bliskiFotel].StartsWith("waist") ? "stań przy km" : "usiądź")} ({Gra.NazwyFoteli[bliskiFotel]})"
            : fotel >= 0 ? KmOpis : "Chodzisz po kadłubie (WASD). Podejdź do stanowiska (fotel pilota, radio, nawigator, wieżyczki…) i naciśnij F.  C — kamera zewnętrzna,  V — widok z 3. osoby";
        odswiez -= GetProcessDeltaTime();
        if (odswiez > 0) return;
        odswiez = 0.1;
        var sb = new StringBuilder();
        foreach (var g in siec.Gracze.Values)
            sb.Append($"{g.Nazwa}{(g.Id == siec.MojeId ? " (ty)" : "")}{(g.Fotel >= 0 ? " — " + Gra.NazwyFoteli[g.Fotel] : "")}{(g.Zdr.Zabity ? " · NIE ŻYJE" : !g.Sprawny ? " · NIEPRZYTOMNY" : g.Zdr.Krwawiacy ? " · KRWAWI" : g.Rana > 0 ? " · ranny" : g.Zdr.Cieplo < 35 ? " · ZMARZNIĘTY" : "")}{(Array.Exists(siec.Apteczki, a => a.Kto == g.Id) ? " · apteczka" : "")}\n");
        if (siec.Gracze.Count > 1)
        {   // wolne stanowiska pre-alfy (żeby dołączający wiedział, gdzie iść)
            var zajete = new System.Collections.Generic.HashSet<int>();
            foreach (var g in siec.Gracze.Values) zajete.Add(g.Fotel);
            var wolne = new System.Collections.Generic.List<string>();
            foreach (var k in new[] { "pilot", "copilot", "engineer", "radio", "navigator", "radar", "bombardier" })
            {
                int i = Gra.KluczeFoteli.IndexOf(k);
                if (i >= 0 && !zajete.Contains(i)) wolne.Add(Gra.NazwyFoteli[i]);
            }
            if (wolne.Count > 0) sb.Append("wolne: ").Append(string.Join(", ", wolne)).Append('\n');
        }
        if (siec.Boty.Count > 0)
        {   // boty na wolnych stanowiskach (Gra/Boty.cs): usiądź (F), a bot ustąpi
            var l = new System.Collections.Generic.List<string>();
            foreach (var (f, b) in siec.Boty)
                if (f >= 0 && f < Gra.NazwyFoteli.Count) l.Add(Gra.NazwyFoteli[f] + (b.Zdr.Zabity ? " (NIE ŻYJE)" : !b.Sprawny ? " (NIEPRZYTOMNY)" : b.Zdr.Krwawiacy ? " (KRWAWI)" : b.Rana > 0 ? " (ranny)" : ""));
            l.Sort();
            sb.Append("boty: ").Append(string.Join(", ", l)).Append('\n');
        }
        siecInfo.Text = $"{siec.Status} · graczy: {siec.Gracze.Count}\n{sb}F1 — pomoc · F10 — dane lotu";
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
            (fotel >= 0 ? $"\nsiedzisz: {Gra.NazwyFoteli[fotel]} (F — wstań)" : "\nstoisz") + (zewn ? "   [kamera zewnętrzna]" : "");
    }

    const string TekstPomocy =
@"STEROWANIE (w fotelu pilota)
 W / S          drążek od siebie / do siebie
 A / D          lotki (przechylenie)
 Q / E          pedały (ster kierunku)
 ` albo 8       drążek myszą wł./wył.: mysz wychyla drążek (do siebie = nos w górę)
                i po chwili bez ruchu sam wraca, PPM = środek od razu, Alt = rozglądanie i klikanie
 Shift / Ctrl   przepustnice + / −
 1 / 2 / 3      przepustnica: lewy / prawy / oba
 Y / H          obroty śmigieł (regulator) + / −
 ] / [          klapy: przełącznik DOWN / UP, póki trzymasz
 T / G          trymer wysokości: nos w górę / w dół
 Z / X          trymer kierunku
 K              chorągiewka wybranego śmigła
 I              zapłon wybranego silnika (OFF / BOTH)
 U              mechanik: rozruch wybranego silnika
 M              nawigator: arkusz (kurs dla pilotów, wiatr, pozycja); przy radiu: kartka ze spisem depesz
 Spacja         radio: klucz telegraficzny (Morse)
 PgUp / PgDn    radio: wybór depeszy z listy (albo klik na kartce, M)
 Enter          radio: NADAJ wybraną depeszę kluczem automatycznym; Backspace = przerwij
 O              omówienie lotu (raport dla całej załogi; w locie wstępny)
 F12            zgłoszenie błędu / notatka (zapis + zrzut ekranu)
 Tab (Num +)    pytania i rozkazy dla załogi (kurs do bazy, paliwo, wróg…): puść nad pozycją albo stuknij i kliknij

KABINA (w fotelu kursor myszy, stojąc celownik na środku ekranu)
 Alt (trzymaj)  w fotelu: rozglądanie myszą
                w wieżyczce: puszczasz rękojeści i klikasz przełączniki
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
 B              lornetka 7×50 (mysz patrzy, B chowa); w fotelu radia, radaru i bombardiera B działa jak dotąd
 L              latarka: czerwony filtr / białe światło / wyłącz (widzą ją inni)
 R              przy apteczce na ścianie: weź / odwieś (bierze ją też od nieprzytomnego)
 J              z apteczką: otwórz ją i wybierz opatrunek albo lek; bez niej (trzymaj): jeden opatrunek osobisty;
                przy uszkodzonej instalacji: naprawa krok po kroku (kursor = ręka, J albo prawy przycisk = odejdź)
 .              checklisty na podkładce (kolejne strony, po ostatniej chowa)

LOT TESTOWY (pilot lub host)
 F2  na wodę     F3  w powietrze (3000 ft, 140 kt)
 F4  masa 46,5/48/56,5 tys. lb    F5  stan morza    P  pauza
 F6  losowe awarie wł./wył.   F7  awaria teraz   F8  napraw wszystko
 F9  zimny start (silniki stoją)   F10 dane lotu wł./wył.   F11 lista awarii
 N   czysty ekran: chowa wszystkie napisy (klikanie w kabinie działa dalej)

START Z WODY wg instrukcji: klapy 20°, trymer lekko na nos w górę,
pełna moc (49 inHg, 2800 obr/min), przez ""garb"" pozwól łodzi
wybrać trym, na redanie lekko ściągnij, oderwanie ok. 70–80 kt.
Klapy ≤ 108 kt, Vne 210 kt, przechylenie do 60° tylko ≤ 48 000 lb.";
}
