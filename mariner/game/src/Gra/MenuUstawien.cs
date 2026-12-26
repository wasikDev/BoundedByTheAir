// Okno ustawień (z menu głównego i z menu pod Esc w trakcie lotu): Grafika, Sterowanie, Komfort, Dźwięk, Klawisze.
// Zmiany działają od razu (podgląd); „Zapisz” utrwala w user://ustawienia.cfg, „Anuluj” wraca do stanu sprzed otwarcia.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Ustawienia;

namespace Mariner.Gra;

public partial class MenuUstawien : CenterContainer
{
    UstawieniaDane u = new(), przed = new();
    readonly List<Action> odswiez = new();
    bool wOdswiezaniu;
    OptionButton preset = null!;
    Label info = null!;
    TabContainer zakladki = null!;
    public event Action? Zamkniete;

    public override void _Ready()
    {
        Visible = false;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);   // środek ekranu przy każdej rozdzielczości
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(700, 0) };
        AddChild(panel);
        var styl = new StyleBoxFlat
        {
            BgColor = new Color(0.13f, 0.15f, 0.13f, 0.97f), BorderColor = new Color(0.55f, 0.50f, 0.36f),
            ContentMarginLeft = 18, ContentMarginRight = 18, ContentMarginTop = 14, ContentMarginBottom = 14,
            ShadowColor = new Color(0, 0, 0, 0.5f), ShadowSize = 6,
        };
        styl.SetBorderWidthAll(2); styl.SetCornerRadiusAll(3);
        panel.AddThemeStyleboxOverride("panel", styl);

        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        panel.AddChild(v);
        var tyt = new Label { Text = "USTAWIENIA", HorizontalAlignment = HorizontalAlignment.Center };
        tyt.AddThemeFontSizeOverride("font_size", 22);
        tyt.AddThemeColorOverride("font_color", new Color(0.93f, 0.88f, 0.72f));
        v.AddChild(tyt);

        zakladki = new TabContainer { CustomMinimumSize = new Vector2(660, 470) };
        v.AddChild(zakladki);

        // ---------- Grafika ----------
        var g = Zakladka("Grafika");
        preset = new OptionButton();
        foreach (var n in UstawieniaDane.NazwyPresetow) preset.AddItem(n);
        preset.ItemSelected += i =>
        {
            if (wOdswiezaniu) return;
            if (i < (int)Preset.Wlasne) u.ZastosujPreset((Preset)i); else u.Preset = Preset.Wlasne;
            Zmien(false);
        };
        Wiersz(g, "Jakość grafiki", preset);
        odswiez.Add(() => preset.Selected = (int)u.Preset);
        Wybor(g, "Tryb wyświetlania", new[] { "Okno", "Pełny ekran" }, () => u.PelnyEkran ? 1 : 0, i => u.PelnyEkran = i == 1, false);
        var okna = new List<string>();
        foreach (var (w, h) in UstawieniaDane.Okna) okna.Add($"{w} × {h}");
        Wybor(g, "Rozmiar okna", okna.ToArray(), () => Math.Max(0, Array.FindIndex(UstawieniaDane.Okna, o => o.W == u.OknoSzer && o.H == u.OknoWys)),
            i => (u.OknoSzer, u.OknoWys) = UstawieniaDane.Okna[i], false);
        Suwak(g, "Rozdzielczość renderu", 50, 100, 5, () => u.SkalaRenderu * 100, x => u.SkalaRenderu = x / 100, x => $"{x:F0} %");
        Wybor(g, "Skalowanie obrazu", UstawieniaDane.NazwySkalowania, () => u.Skalowanie, i => u.Skalowanie = i, false);
        Wybor(g, "Cienie", UstawieniaDane.NazwyCieni, () => u.Cienie, i => u.Cienie = i);
        Wybor(g, "Wygładzanie krawędzi", UstawieniaDane.NazwyWygladzania, () => u.Wygladzanie, i => u.Wygladzanie = i);
        Suwak(g, "Zasięg widoczności", 15, 60, 5, () => u.ZasiegKm, x => u.ZasiegKm = (int)x, x => $"{x:F0} km");
        Wybor(g, "Okluzja otoczenia (SSAO)", UstawieniaDane.NazwySsao, () => u.Ssao, i => u.Ssao = i);
        Wybor(g, "Szczegóły oceanu", UstawieniaDane.NazwyOceanu, () => u.Ocean, i => u.Ocean = i);
        Przelacznik(g, "Drobne fale oceanu (FFT na karcie)", () => u.OceanFft, b => u.OceanFft = b);
        Wybor(g, "Chmury objętościowe", UstawieniaDane.NazwyChmur, () => u.JakoscChmur, i => u.JakoscChmur = i);
        Wybor(g, "Cząstki (dym, bryzgi, ogień)", UstawieniaDane.NazwyCzastek, () => u.Czastki, i => u.Czastki = i);
        Przelacznik(g, "Poświata (glow)", () => u.Poswiata, b => u.Poswiata = b);
        Przelacznik(g, "Synchronizacja pionowa (V-Sync)", () => u.Vsync, b => u.Vsync = b);
        var limity = new List<string>();
        foreach (var l in UstawieniaDane.LimityFps) limity.Add(l == 0 ? "bez limitu" : $"{l} kl./s");
        Wybor(g, "Limit klatek", limity.ToArray(), () => Math.Max(0, Array.IndexOf(UstawieniaDane.LimityFps, u.LimitFps)), i => u.LimitFps = UstawieniaDane.LimityFps[i]);
        Wybor(g, "Licznik wydajności na ekranie", UstawieniaDane.NazwyLicznika, () => u.LicznikFps, i => u.LicznikFps = i, false);
        var pomiar = new Button { Text = "Uruchom test (ok. 70 s)", TooltipText = "Lot solo w stałej pogodzie, kabina i widok z zewnątrz; raport do pliku. Esc przerywa." };
        pomiar.Pressed += () =>
        {
            if (!PomiarWydajnosci.Dostepny) { info.Text = "Test wydajności uruchamia się z menu głównego, przed lotem."; return; }
            Zamknij(true);
            PomiarWydajnosci.Popros();
        };
        Wiersz(g, "Test wydajności karty", pomiar);
        var rada = new Label
        {
            Text = "Słabszy komputer: wybierz „Niskie”. Najwięcej dają rozdzielczość renderu (z FSR), cienie, chmury i SSAO. "
                + "Test wydajności zapisuje raport (karta, ustawienia, klatki/s) — wyślij go nam z wynikiem.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(600, 0),
        };
        rada.AddThemeColorOverride("font_color", new Color(0.75f, 0.78f, 0.7f));
        rada.AddThemeFontSizeOverride("font_size", 13);
        g.GetParent<VBoxContainer>().AddChild(rada);

        // ---------- Sterowanie ----------
        var s = Zakladka("Sterowanie");
        Suwak(s, "Czułość myszy (rozglądanie)", 20, 300, 5, () => u.CzuloscMyszy * 100, x => u.CzuloscMyszy = x / 100, x => $"{x / 100:F2}×", false);
        Przelacznik(s, "Odwróć oś pionową myszy", () => u.OdwrocY, b => u.OdwrocY = b, false);
        Suwak(s, "Czułość drążka myszą (` lub 8 w fotelu pilota)", 20, 300, 5, () => u.CzuloscDrazka * 100, x => u.CzuloscDrazka = x / 100, x => $"{x / 100:F2}×", false);
        Suwak(s, "Drążek myszą: powrót na środek po", 0, 300, 10, () => u.PowrotDrazka * 100, x => u.PowrotDrazka = x / 100, x => x < 5 ? "nie wraca" : $"{x / 100:F1} s", false);
        Przelacznik(s, "Drążek myszą: mysz do siebie = nos w dół", () => u.OdwrocDrazek, b => u.OdwrocDrazek = b, false);
        Suwak(s, "Pole widzenia z oczu", 45, 75, 1, () => u.PoleWidzenia, x => u.PoleWidzenia = (int)x, x => $"{x:F0}°", false);
        Suwak(s, "Drgania kabiny (0 = brak)", 0, 150, 10, () => u.SilaDrgan, x => u.SilaDrgan = (int)x, x => $"{x:F0} %", false);

        // ---------- Komfort i napisy ----------
        var k = Zakladka("Komfort i napisy");
        Przelacznik(k, "Tryb nauki (podpowiedzi i podświetlenie kroków)", () => u.TrybNauki, b => u.TrybNauki = b, false);
        Przelacznik(k, "Komfort kamery (bez kołysania głowy i przechyłów, słabsze drgania)", () => u.KomfortKamery, b => u.KomfortKamery = b, false);
        Przelacznik(k, "Objawy strachu (serce, oddech, drżenie rąk)", () => u.ObjawyStresu, b => u.ObjawyStresu = b, false);
        Przelacznik(k, "Boty na wolnych stanowiskach (ustawienie hosta)", () => u.BotyNaWolnych, b => u.BotyNaWolnych = b, false);
        Przelacznik(k, "Napisy meldunków (radio, interkom, ATA)", () => u.Napisy, b => u.Napisy = b, false);
        Przelacznik(k, "Ikony alarmów w rogu ekranu", () => u.IkonyAlarmow, b => u.IkonyAlarmow = b, false);
        Przelacznik(k, "Kontrolki przy wskaźnikach (ułatwienie, nie było ich w PBM-3D)", () => u.Kontrolki, b => u.Kontrolki = b, false);
        Wybor(k, "Rozmiar napisów", new[] { "Małe", "Średnie", "Duże" }, () => u.RozmiarNapisow, i => u.RozmiarNapisow = i, false);

        // ---------- Dźwięk ----------
        var d = Zakladka("Dźwięk");
        Suwak(d, "Głośność ogólna", 0, 100, 5, () => u.GlosOgolna, x => u.GlosOgolna = (int)x, x => $"{x:F0} %", false);
        Suwak(d, "Silniki, wiatr, woda", 0, 100, 5, () => u.GlosSamolot, x => u.GlosSamolot = (int)x, x => $"{x:F0} %", false);
        Suwak(d, "Efekty (trzaski, pluski)", 0, 100, 5, () => u.GlosEfekty, x => u.GlosEfekty = (int)x, x => $"{x:F0} %", false);
        Suwak(d, "Muzyka w menu", 0, 100, 5, () => u.GlosMuzyka, x => u.GlosMuzyka = (int)x, x => $"{x:F0} %", false);
        Przelacznik(d, "Interkom głosowy (mikrofon; mówisz klawiszem z zakładki Klawisze, domyślnie \\)", () => u.Interkom, b => u.Interkom = b, false);
        Suwak(d, "Interkom: głośność głosów załogi", 0, 150, 5, () => u.GlosInterkomu, x => u.GlosInterkomu = (int)x, x => $"{x:F0} %", false);
        Suwak(d, "Interkom: czułość mikrofonu", 25, 400, 5, () => u.CzuloscMikrofonu, x => u.CzuloscMikrofonu = (int)x, x => $"{x:F0} %", false);
        Suwak(d, "Słuchawki radia", 0, 100, 5, () => u.GlosRadio, x => u.GlosRadio = (int)x, x => $"{x:F0} %", false);

        // ---------- Klawisze (przypisywanie; zapis od razu w user://klawisze.cfg, osobno od „Zapisz i wróć”) ----------
        var kl = Zakladka("Klawisze");
        foreach (var (akcja, opis) in Wejscie.Przypisywalne) WierszKlawiszy(kl, akcja, opis);
        var bKlDom = new Button { Text = "Przywróć domyślne klawisze" };
        bKlDom.Pressed += () => { KoniecPrzypisania(); Wejscie.PrzywrocDomyslne(); Odswiez(); info.Text = "Przywrócono domyślne klawisze."; };
        kl.GetParent<VBoxContainer>().AddChild(bKlDom);

        info = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.Arbitrary, CustomMinimumSize = new Vector2(660, 0) };
        info.AddThemeFontSizeOverride("font_size", 12);
        info.AddThemeColorOverride("font_color", new Color(0.8f, 0.85f, 0.75f));
        v.AddChild(info);
        var przyciski = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        przyciski.AddThemeConstantOverride("separation", 14);
        v.AddChild(przyciski);
        var bDom = new Button { Text = "Przywróć domyślne" };
        var bAnul = new Button { Text = "Anuluj" };
        var bZap = new Button { Text = "Zapisz i wróć" };
        przyciski.AddChild(bDom); przyciski.AddChild(bAnul); przyciski.AddChild(bZap);
        bDom.Pressed += () => { u = new UstawieniaDane(); Zmien(false); info.Text = "Przywrócono domyślne (jeszcze niezapisane)."; };
        bAnul.Pressed += () => { Ustawienia.Ustaw(przed.Kopia(), this); Zamknij(); };
        bZap.Pressed += () => Zamknij(true);
    }

    string? czekaAkcja; int czekaSlot; Button? czekaPrzycisk;

    void WierszKlawiszy(GridContainer g, string akcja, string opis)
    {
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 6);
        var b = new Button[2];
        for (int i = 0; i < 2; i++)
        {
            int slot = i;
            b[i] = new Button { CustomMinimumSize = new Vector2(100, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill,
                TooltipText = "Kliknij, potem naciśnij klawisz. Prawy przycisk myszy czyści. Esc przerywa." };
            b[i].GuiInput += e =>
            {
                if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
                { KoniecPrzypisania(); Zmien(akcja, slot, Key.None); b[slot].AcceptEvent(); }
            };
            b[i].Pressed += () =>
            {
                bool to = czekaPrzycisk == b[slot];
                KoniecPrzypisania();
                if (to) return;
                czekaAkcja = akcja; czekaSlot = slot; czekaPrzycisk = b[slot]; Wejscie.Przechwytuje = true;
                b[slot].Text = "naciśnij klawisz…";
            };
            h.AddChild(b[i]);
        }
        odswiez.Add(() =>
        {
            var k = Wejscie.Klawisze(akcja);
            for (int i = 0; i < 2; i++) b[i].Text = i < k.Length ? Wejscie.Nazwa(k[i]) : "—";
        });
        Wiersz(g, opis, h);
    }

    void KoniecPrzypisania()
    {
        if (czekaAkcja == null) return;
        czekaAkcja = null; czekaPrzycisk = null; Wejscie.Przechwytuje = false;
        Odswiez();
    }

    void Zmien(string akcja, int slot, Key nowy)
    {
        var k = new List<Key>(Wejscie.Klawisze(akcja));
        while (k.Count <= slot) k.Add(Key.None);
        k[slot] = nowy;
        k.RemoveAll(x => x == Key.None);
        Wejscie.Przypisz(akcja, k.ToArray());
        var wsp = nowy == Key.None ? System.Array.Empty<string>() : Wejscie.Wspoldzielone(akcja, nowy);
        info.Text = wsp.Length == 0 ? "Zapisano klawisze."
            : $"Uwaga: {Wejscie.Nazwa(nowy)} ma też: {string.Join(", ", wsp)} (bywa celowo: zależy od miejsca, w którym stoisz).";
        Odswiez();
    }

    public override void _Input(InputEvent e)
    {
        if (czekaAkcja == null || e is not InputEventKey { Pressed: true } ek) return;
        var k = ek.PhysicalKeycode != Key.None ? ek.PhysicalKeycode : ek.Keycode;
        GetViewport().SetInputAsHandled();
        if (ek.Echo) return;
        string a = czekaAkcja; int slot = czekaSlot;
        KoniecPrzypisania();
        if (k == Key.Escape) return;
        if (k == Key.Alt) { info.Text = "Alt jest zarezerwowany (rozglądanie i klikanie)."; return; }
        Zmien(a, slot, k);
    }

    public override void _ExitTree() { Wejscie.Przechwytuje = false; }

    /// <summary>Otwiera okno na wybranej zakładce (0 grafika, 1 sterowanie, 2 komfort i napisy, 3 dźwięk, 4 klawisze).</summary>
    public void Otworz(int zakladka = 0)
    {
        przed = Ustawienia.D.Kopia();
        u = Ustawienia.D.Kopia();
        info.Text = "Zmiany działają od razu. Zapis: " + ProjectSettings.GlobalizePath(Ustawienia.Plik);
        zakladki.CurrentTab = Math.Clamp(zakladka, 0, zakladki.GetTabCount() - 1);
        Odswiez();
        Visible = true;
    }

    /// <summary>Zamyka okno; zapis = utrwala bieżące ustawienia w pliku (Esc też zapisuje).</summary>
    public void Zamknij(bool zapisz = true)
    {
        if (!Visible) return;
        if (zapisz) Ustawienia.Zapisz();
        KoniecPrzypisania();
        Visible = false;
        Zamkniete?.Invoke();
    }

    void Odswiez()
    {
        wOdswiezaniu = true;
        foreach (var a in odswiez) a();
        wOdswiezaniu = false;
    }

    void Zmien(bool grafika)
    {
        if (grafika) u.Preset = u.RozpoznajPreset();
        Ustawienia.Ustaw(u.Kopia(), this);
        Odswiez();
    }

    GridContainer Zakladka(string nazwa)
    {
        // przewijanie: zakładka Grafika ma ok. 20 wierszy, w oknie 1280 × 720 nie mieści się w całości
        var sc = new ScrollContainer { Name = nazwa, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var m = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        m.AddThemeConstantOverride("margin_left", 12); m.AddThemeConstantOverride("margin_right", 12);
        m.AddThemeConstantOverride("margin_top", 12); m.AddThemeConstantOverride("margin_bottom", 8);
        var kol = new VBoxContainer();
        kol.AddThemeConstantOverride("separation", 10);
        var g = new GridContainer { Columns = 2 };
        g.AddThemeConstantOverride("h_separation", 24);
        g.AddThemeConstantOverride("v_separation", 8);
        kol.AddChild(g); m.AddChild(kol); sc.AddChild(m);
        zakladki.AddChild(sc);
        return g;
    }

    static void Wiersz(GridContainer g, string opis, Control c)
    {
        g.AddChild(new Label { Text = opis, CustomMinimumSize = new Vector2(270, 0) });
        c.CustomMinimumSize = new Vector2(320, 0);
        c.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        g.AddChild(c);
    }

    void Wybor(GridContainer g, string opis, string[] opcje, Func<int> daj, Action<int> ustaw, bool grafika = true)
    {
        var o = new OptionButton();
        foreach (var x in opcje) o.AddItem(x);
        o.ItemSelected += i => { if (wOdswiezaniu) return; ustaw((int)i); Zmien(grafika); };
        odswiez.Add(() => o.Selected = daj());
        Wiersz(g, opis, o);
    }

    void Przelacznik(GridContainer g, string opis, Func<bool> daj, Action<bool> ustaw, bool grafika = true)
    {
        var c = new CheckButton();
        c.Toggled += b => { if (wOdswiezaniu) return; ustaw(b); Zmien(grafika); };
        odswiez.Add(() => c.ButtonPressed = daj());
        Wiersz(g, opis, c);
    }

    void Suwak(GridContainer g, string opis, double min, double max, double krok, Func<double> daj, Action<double> ustaw, Func<double, string> tekst, bool grafika = true)
    {
        var h = new HBoxContainer();
        var sl = new HSlider { MinValue = min, MaxValue = max, Step = krok, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var w = new Label { CustomMinimumSize = new Vector2(70, 0), HorizontalAlignment = HorizontalAlignment.Right };
        h.AddChild(sl); h.AddChild(w);
        sl.ValueChanged += x => { w.Text = tekst(x); if (wOdswiezaniu) return; ustaw(x); Zmien(grafika); };
        odswiez.Add(() => { sl.Value = daj(); w.Text = tekst(sl.Value); });
        Wiersz(g, opis, h);
    }
}
