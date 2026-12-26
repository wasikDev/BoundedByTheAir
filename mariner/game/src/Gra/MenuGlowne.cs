// Menu główne i pauza (styl odprawy US Navy 1944: khaki, oliwka, czcionka maszynowa, kartka z nagłówkiem).
// Strony: główna → misja (solo/host) | dołączanie | ustawienia (MenuUstawien, okno obok) | ściągawka (F1).
// W trakcie lotu (Esc) ta sama kontrolka jest pauzą: wróć do lotu, ustawienia, ściągawka, wyjście do menu.
// Pauza NIE zatrzymuje symulacji — w sieci świat idzie dalej (napis na stronie to mówi).
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class MenuGlowne : Control
{
    // ---- zdarzenia dla Hud/Gra ----
    public event Action<int, string>? Start;      // 0 solo, 1 host, 2 dołącz (adres)
    public event Action? OtworzUstawienia, Pomoc, Wznow, WyjdzDoMenu, Wyjscie, OkretBlisko, UrwijCzesc;

    // ---- wartości wybrane przez gracza ----
    public string Imie => nazwa.Text;
    public int WybranaPora => poraWyb.Selected >= Pogoda.PoryNazwy.Length ? -1 : poraWyb.Selected;
    public int WybranaPogoda => pogodaWyb.Selected > 3 ? -1 : pogodaWyb.Selected;
    /// <summary>Klucz stanowiska (np. "pilot", "navigator") albo "" = bez fotela (start na nogach).</summary>
    public string Stanowisko => stanowiskoWyb.Selected <= 0 || stanowiskoWyb.Selected - 1 >= klucze.Length ? "" : klucze[stanowiskoWyb.Selected - 1];
    /// <summary>Zaznaczone „wypełnij wolne stanowiska botami” (ustawienie hosta).</summary>
    public bool Boty => boty.ButtonPressed;
    /// <summary>Misja od odprawy w bazie na lądzie (Gra/GraBaza.cs).</summary>
    public bool StartWBazie => poczatek.Selected == 0;

    static readonly Color Khaki = new(0.82f, 0.76f, 0.58f), Oliwka = new(0.16f, 0.18f, 0.13f), Stal = new(0.55f, 0.50f, 0.36f), Tekst = new(0.93f, 0.88f, 0.72f);

    ColorRect tlo = null!;
    Control[] strony = new Control[3];   // 0 główna, 1 misja, 2 dołącz
    LineEdit nazwa = null!, adres = null!;
    OptionButton poraWyb = null!, pogodaWyb = null!, stanowiskoWyb = null!, stanowiskoWyb2 = null!;
    OptionButton poczatek = null!, poczatek2 = null!;
    CheckButton boty = null!, boty2 = null!;
    Label status = null!, tytulStrony = null!, uwagaPauza = null!;
    Button wznow = null!, bWyjdz = null!, bNowa = null!, bDolacz = null!, bWyj = null!, bOkret = null!, bUrwij = null!;
    // muzyka menu głównego: dwa utwory (po 60 s) naprzemiennie, na szynie „Muzyka” (głośność w Ustawieniach → Dźwięk)
    static readonly string[] Utwory = { "res://assets/audio/menu/muzyka_menu_spokojna.ogg", "res://assets/audio/menu/muzyka_menu_napieta.ogg" };
    AudioStreamPlayer muzyka = null!;
    int utwor;
    string[] klucze = Array.Empty<string>();
    bool wGrze, synch;

    public override void _Ready()
    {
        Visible = true;   // na starcie gry widać menu główne
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        muzyka = new AudioStreamPlayer { Bus = Mariner.Gra.Ustawienia.SzynaMuzyka };
        Mariner.Gra.Ustawienia.Szyna(Mariner.Gra.Ustawienia.SzynaMuzyka);
        muzyka.Finished += () => { utwor = (utwor + 1) % Utwory.Length; GrajMuzyke(); };
        AddChild(muzyka);
        tlo = new ColorRect { Color = new Color(0.06f, 0.08f, 0.06f, 1f) };
        tlo.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        tlo.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(tlo);

        var srodek = new CenterContainer();
        srodek.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(srodek);
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(560, 0) };
        var styl = new StyleBoxFlat
        {
            BgColor = new Color(Oliwka, 0.97f), BorderColor = Stal,
            ContentMarginLeft = 26, ContentMarginRight = 26, ContentMarginTop = 18, ContentMarginBottom = 20,
            ShadowColor = new Color(0, 0, 0, 0.55f), ShadowSize = 8,
        };
        styl.SetBorderWidthAll(2); styl.SetCornerRadiusAll(2);
        panel.AddThemeStyleboxOverride("panel", styl);
        srodek.AddChild(panel);

        var font = new SystemFont { FontNames = new[] { "Courier New", "Consolas", "DejaVu Sans Mono", "Liberation Mono", "monospace" } };
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 9);
        panel.AddChild(v);

        Label Nap(string t, int rozm, Color k, HorizontalAlignment w = HorizontalAlignment.Center)
        {
            var l = new Label { Text = t, HorizontalAlignment = w, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            l.AddThemeFontOverride("font", font); l.AddThemeFontSizeOverride("font_size", rozm); l.AddThemeColorOverride("font_color", k);
            return l;
        }
        // nagłówek jak na formularzu Navy
        v.AddChild(Nap("U.S. NAVY — PATROL BOMBING SQUADRON", 12, Stal));
        v.AddChild(Nap("PBM-3D MARINER", 34, Tekst));
        v.AddChild(Nap("Pacyfik, Wyspy Marshalla, styczeń 1944", 14, Khaki));
        v.AddChild(Linia());
        tytulStrony = Nap("", 15, Khaki);
        v.AddChild(tytulStrony);

        // ---------- strona główna ----------
        var g = new VBoxContainer(); g.AddThemeConstantOverride("separation", 8);
        wznow = Przycisk("Wróć do lotu", font); wznow.Pressed += () => Wznow?.Invoke();
        bNowa = Przycisk("Nowa misja", font); bNowa.Pressed += () => Strona(1);
        bDolacz = Przycisk("Dołącz do gry", font); bDolacz.Pressed += () => Strona(2);
        var bUst = Przycisk("Ustawienia", font); bUst.Pressed += () => OtworzUstawienia?.Invoke();
        var bPom = Przycisk("Ściągawka (F1)", font); bPom.Pressed += () => Pomoc?.Invoke();
        bOkret = Przycisk("Test: okręt wroga przed dziobem", font); bOkret.Pressed += () => { Wznow?.Invoke(); OkretBlisko?.Invoke(); };
        bOkret.TooltipText = "Okręt ok. 4 Mm przed nami, rozkaz ataku i pełny ładunek. Z wody samolot od razu trafia w powietrze.";
        bUrwij = Przycisk("Test: urwij kolejną część", font); bUrwij.Pressed += () => { Wznow?.Invoke(); UrwijCzesc?.Invoke(); };
        bUrwij.TooltipText = "Kolejno: lewy statecznik pionowy, prawy silnik, lewy poziomy, prawa gondola, całe lewe skrzydło. Szóste naciśnięcie naprawia samolot.";
        bWyjdz = Przycisk("Wyjdź do menu głównego", font); bWyjdz.Pressed += () => WyjdzDoMenu?.Invoke();
        bWyj = Przycisk("Wyjście z gry", font); bWyj.Pressed += () => Wyjscie?.Invoke();
        nazwa = new LineEdit { Text = "Pilot", PlaceholderText = "Twoje imię", MaxLength = 20 };
        var hImie = new HBoxContainer();
        hImie.AddChild(Nap("Imię:", 15, Tekst, HorizontalAlignment.Left)); hImie.GetChild<Label>(0).CustomMinimumSize = new Vector2(70, 0);
        nazwa.SizeFlagsHorizontal = SizeFlags.ExpandFill; hImie.AddChild(nazwa);
        g.AddChild(hImie);
        foreach (var b in new[] { wznow, bNowa, bDolacz, bUst, bPom, bOkret, bUrwij, bWyjdz, bWyj }) g.AddChild(b);
        uwagaPauza = Nap("Pauza nie zatrzymuje lotu: świat działa dalej (także w sieci).", 12, Stal);
        g.AddChild(uwagaPauza);
        strony[0] = g; v.AddChild(g);

        // ---------- nowa misja (solo / host) ----------
        var m = new VBoxContainer(); m.AddThemeConstantOverride("separation", 8);
        poraWyb = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var n in Pogoda.PoryNazwy) poraWyb.AddItem(n);
        poraWyb.AddItem("Losowo");
        pogodaWyb = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var n in Pogoda.Nazwy) pogodaWyb.AddItem(n);
        pogodaWyb.AddItem("Losowo (jak w styczniu)");
        m.AddChild(Wiersz("Pora dnia:", poraWyb, Nap)); m.AddChild(Wiersz("Pogoda:", pogodaWyb, Nap));
        stanowiskoWyb = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        m.AddChild(Wiersz("Stanowisko:", stanowiskoWyb, Nap));
        poczatek = Poczatek_(); m.AddChild(Wiersz("Początek:", poczatek, Nap));
        boty = Boty_();
        m.AddChild(Wiersz("Boty:", boty, Nap));
        var bSolo = Przycisk("Lot solo", font); var bHost = Przycisk($"Hostuj grę (port UDP {Siec.Port})", font);
        bSolo.Pressed += () => Start?.Invoke(0, ""); bHost.Pressed += () => Start?.Invoke(1, "");
        m.AddChild(bSolo); m.AddChild(bHost);
        var bWr1 = Przycisk("« Wróć", font); bWr1.Pressed += () => Strona(0); m.AddChild(bWr1);
        strony[1] = m; v.AddChild(m);

        // ---------- dołącz ----------
        var d = new VBoxContainer(); d.AddThemeConstantOverride("separation", 8);
        adres = new LineEdit { Text = "127.0.0.1", PlaceholderText = "Adres IP hosta (Hamachi: 25.x.x.x)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        d.AddChild(Wiersz("Adres hosta:", adres, Nap));
        stanowiskoWyb2 = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        d.AddChild(Wiersz("Stanowisko:", stanowiskoWyb2, Nap));
        poczatek2 = Poczatek_(); d.AddChild(Wiersz("Początek:", poczatek2, Nap));
        poczatek.ItemSelected += i => poczatek2.Selected = (int)i; poczatek2.ItemSelected += i => poczatek.Selected = (int)i;
        boty2 = Boty_(); boty2.Visible = false;   // dołączający nie decyduje o botach — robi to host
        d.AddChild(Nap($"Port UDP {Siec.Port}. Stanowisko zajmiesz po wejściu, jeśli jest wolne.", 12, Stal));
        var bPol = Przycisk("Dołącz do hosta", font); bPol.Pressed += () => Start?.Invoke(2, adres.Text.Trim()); d.AddChild(bPol);
        var bWr2 = Przycisk("« Wróć", font); bWr2.Pressed += () => Strona(0); d.AddChild(bWr2);
        strony[2] = d; v.AddChild(d);

        // dwa pola stanowiska pokazują to samo
        stanowiskoWyb.ItemSelected += i => { if (synch) return; synch = true; stanowiskoWyb2.Selected = (int)i; synch = false; };
        stanowiskoWyb2.ItemSelected += i => { if (synch) return; synch = true; stanowiskoWyb.Selected = (int)i; synch = false; };

        v.AddChild(Linia());
        status = Nap("", 13, Khaki);
        v.AddChild(status);
        UstawStanowiska(Array.Empty<string>(), Array.Empty<string>());
        int ip = Mariner.Gra.Ustawienia.D.PoraDnia, ig = Mariner.Gra.Ustawienia.D.Pogoda;
        poraWyb.Selected = ip < 0 || ip >= Pogoda.PoryNazwy.Length ? Pogoda.PoryNazwy.Length : ip;
        pogodaWyb.Selected = ig < 0 || ig > 3 ? 4 : ig;
        poraWyb.ItemSelected += _ => { Mariner.Gra.Ustawienia.D.PoraDnia = WybranaPora; Mariner.Gra.Ustawienia.Zapisz(); };
        pogodaWyb.ItemSelected += _ => { Mariner.Gra.Ustawienia.D.Pogoda = WybranaPogoda; Mariner.Gra.Ustawienia.Zapisz(); };
        Pokaz(true, "", false);
    }

    static OptionButton Poczatek_()
    {
        var o = new OptionButton { TooltipText = "Odprawa w baraku, spacer na molo i motorówka, albo od razu na pokładzie." };
        o.AddItem("Odprawa w bazie na lądzie"); o.AddItem("Od razu w samolocie");
        o.Selected = Mariner.Gra.Ustawienia.D.StartWBazie ? 0 : 1;
        o.ItemSelected += i => { Mariner.Gra.Ustawienia.D.StartWBazie = i == 0; Mariner.Gra.Ustawienia.Zapisz(); };
        return o;
    }

    CheckButton Boty_()
    {   // boty na wolnych stanowiskach (Gra/Boty.cs): ustawienie hosta, to samo co w Ustawieniach
        var c = new CheckButton { Text = "Wypełnij wolne stanowiska botami", ButtonPressed = Mariner.Gra.Ustawienia.D.BotyNaWolnych };
        c.Toggled += on => { Mariner.Gra.Ustawienia.D.BotyNaWolnych = on; Mariner.Gra.Ustawienia.Zapisz(); };
        return c;
    }

    static HBoxContainer Wiersz(string opis, Control c, Func<string, int, Color, HorizontalAlignment, Label> nap)
    {
        var h = new HBoxContainer();
        var l = nap(opis, 15, Tekst, HorizontalAlignment.Left); l.CustomMinimumSize = new Vector2(120, 0);
        h.AddChild(l); c.SizeFlagsHorizontal = SizeFlags.ExpandFill; h.AddChild(c);
        return h;
    }

    static HSeparator Linia() => new();

    static Button Przycisk(string t, Font font)
    {
        var b = new Button { Text = t, CustomMinimumSize = new Vector2(0, 38), FocusMode = FocusModeEnum.None };
        b.AddThemeFontOverride("font", font); b.AddThemeFontSizeOverride("font_size", 16);
        StyleBoxFlat S(Color tlo, Color ramka) { var s = new StyleBoxFlat { BgColor = tlo, BorderColor = ramka }; s.SetBorderWidthAll(1); s.ContentMarginLeft = 12; s.ContentMarginRight = 12; return s; }
        b.AddThemeStyleboxOverride("normal", S(new Color(0.24f, 0.26f, 0.18f), Stal));
        b.AddThemeStyleboxOverride("hover", S(new Color(0.34f, 0.35f, 0.22f), Khaki));
        b.AddThemeStyleboxOverride("pressed", S(new Color(0.42f, 0.40f, 0.26f), Khaki));
        b.AddThemeStyleboxOverride("disabled", S(new Color(0.15f, 0.16f, 0.12f), new Color(0.3f, 0.3f, 0.24f)));
        b.AddThemeColorOverride("font_color", Tekst); b.AddThemeColorOverride("font_hover_color", Colors.White);
        b.AddThemeColorOverride("font_disabled_color", new Color(0.45f, 0.45f, 0.38f));
        return b;
    }

    /// <summary>Lista foteli do wyboru: klucze (SEAT_) i polskie nazwy; pozycja 0 to „bez fotela”.</summary>
    public void UstawStanowiska(string[] kl, string[] nazwy)
    {
        klucze = kl;
        foreach (var o in new[] { stanowiskoWyb, stanowiskoWyb2 })
        {
            if (o == null) continue;
            o.Clear(); o.AddItem("Dowolne (stoję w kadłubie)");
            foreach (var n in nazwy) o.AddItem(n);
            o.Selected = 0;
        }
    }

    void GrajMuzyke()
    {
        if (ResourceLoader.Load<AudioStream>(Utwory[utwor]) is not AudioStream s) return;
        muzyka.Stream = s; muzyka.Play();
    }

    void Strona(int i)
    {
        for (int k = 0; k < strony.Length; k++) strony[k].Visible = k == i;
        tytulStrony.Text = i switch { 1 => "— NOWA MISJA —", 2 => "— DOŁĄCZ DO GRY —", _ => wGrze ? "— PAUZA —" : "— MENU GŁÓWNE —" };
    }

    /// <summary>Pokazuje lub chowa menu; wGrze = pauza w locie (bez wyboru misji, tło przezroczyste).</summary>
    public void Pokaz(bool widoczne, string st, bool w)
    {
        wGrze = w;
        Visible = widoczne;
        status.Text = st ?? "";
        tlo.Color = new Color(0.06f, 0.08f, 0.06f, w ? 0.72f : 1f);
        wznow.Visible = w; bWyjdz.Visible = w; bOkret.Visible = bUrwij.Visible = w; uwagaPauza.Visible = w;
        bNowa.Visible = bDolacz.Visible = !w;
        nazwa.Editable = !w;
        if (widoczne && !w) { if (!muzyka.Playing) GrajMuzyke(); }   // muzyka tylko w menu głównym, nie w pauzie ani w locie
        else muzyka.Stop();
        Strona(0);
    }
}
