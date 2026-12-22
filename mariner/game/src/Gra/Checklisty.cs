// Checklisty na podkładce (klawisz L, 2026-12-19): kartka maszynopisu przypięta do podkładki, kolejne strony co L,
// po ostatniej znika. Pierwsza strona to rozruch Twojego stanowiska z odhaczeniem na żywo (Sim/ListaRozruchu.cs),
// dalej stałe fazy lotu wg AN 01-35ED-1 (uproszczone do tego, co ma gra). Przy otwartej mapie/kartce depesz L nie działa
// (na arkuszu nawigatora L czyści namiary).
using System.Collections.Generic;
using System.Text;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Checklisty : CanvasLayer
{
    PanelContainer kartka = null!;
    RichTextLabel tekst = null!;
    int strona = -1;   // −1 schowane
    bool zablokowane;
    string stanowisko = "";
    StanKabiny? kab; float[]? tel;

    static readonly (string Tytul, string Tresc)[] pilot =
    {
        ("KOŁOWANIE I START", """
            1. Klapy 20° (pulpit 26 DOWN, wskaźnik), trymer steru wys. lekko na nos w górę
            2. Śmigła AUTO, regulatory obrotów do przodu (2600)
            3. Tarcie kwadrantu dokręcone, sprzęgło tarcia — tarcie działa
            4. Mieszanka AUTO RICH (mechanik), sprężarka LOW, klapy chłodnic otwarte
            5. Wiatr w nos, wolant do siebie, gaz płynnie do pełna
            6. Na redanie: wolant lekko oddać, trzymać 6–7° na ślizgu
            7. Oderwanie ok. 70–76 kt — nie podrywać, rozpędzić do 90 kt
            8. Klapy UP powyżej 300 ft i 100 kt; moc wznoszenia 2300 obr./min
            """),
        ("PRZELOT I PATROL", """
            1. Moc przelotowa 2000–2100 obr./min, ciśnienie ładowania wg tabeli
            2. Mieszanka AUTO LEAN (mechanik), klapy chłodnic wg temp. głowic < 230 °C
            3. Autopilot: żyroskopy UNCAGED, zawory serw otwarte, AP ON
            4. Światła: pozycyjne nocą, rozpoznawcze OFF poza sygnałem
            5. Odbiornik ARA na 355 kHz MCW — radiolatarnia BZ w słuchawkach
            6. Paliwo: co 30 min stan zbiorników od mechanika
            """),
        ("ATAK TORPEDOWY / ZRZUT", """
            1. Przelicznik torpedowy (pulpit 19) ON, kamera (pulpit 33) ON
            2. Klucz odpalania w gnieździe torpedy (pulpit 13)
            3. Podejście z burty celu, ok. 1000–1500 jardów
            4. Zrzut: najwyżej 800 ft i 200 kt, lot poziomy, bez ślizgu
            5. Osłona w górę, przełącznik ZRZUT (pulpit 14) L lub P
            6. Odejście zakrętem, poza zasięg działek okrętu
            ---
            BOMBY: klucz w gnieździe bomb (pulpit 32) = uzbrojone.
            Zrzut salwą: gałka awaryjnego zrzutu (tablica 24).
            Bez klucza bomby spadają na bezpiecznik.
            Zrzut z celownika: bombardier przygotowuje tablicę bomb.
            """),
        ("PODEJŚCIE I WODOWANIE", """
            1. Fale i wiatr: wodować wzdłuż grzbietów fal, pod wiatr
            2. Mieszanka AUTO RICH, regulatory obrotów do przodu
            3. Klapy 20° poniżej 130 kt, potem pełne
            4. Podejście 90–95 kt, opadanie 200–300 ft/min
            5. Przyziemienie na redanie, ok. 3,5° na nos w górę
            6. Gaz na jałowy po przyziemieniu, wolant do siebie
            7. Nocą: reflektory lądowania, flary na wodzie (pulpit 22)
            """),
        ("PULPIT: SZYBY, ŁĄCZNOŚĆ, ŚWIATŁA", """
            SZYBY: wycieraczki WYCIER L/P zbierają wodę (rozbieg, chmura,
              deszcz); w chmurze poniżej 0 °C szron — grzanie szyb pulpit 12
              (BEZP12_5) albo nagrzewnica mechanika
            PITOT: w chmurze poniżej 0 °C zamarza — grzanie BEZP12_7;
              prędkościomierz kłamie = Pitot
            ŁĄCZNOŚĆ ATA (pulpit 2): radio pilota BEZP12_4, głośność > 5 %;
              kanał 1 wieża (QNH, zgoda), 2 patrol, 3 tender (boja), 4 awaryjny
            INTERKOM: BEZP12_2; przycisk = brzęczyk u całej załogi
            IFF przed powrotem (25 Mm od bazy): zasilanie, nadawanie,
              tryb = kod dnia z rozkazu — bez odpowiedzi alarm bazy
            ŚWIATŁA: cumownicze (11) przy podejściu do boi, reflektory
              lądowania 1–2 (20 A każdy)
            WYŁĄCZNIKI D8–D10 (mechanik): celownik/P.D.I., ATA/interkom,
              grzanie szyb — gdy nic nie działa, sprawdź je
            """),
        ("AWARIE", """
            SILNIK STAJE: gaz zamknąć, CHORĄGIEWKA (osłona, pulpit 17/21),
              zapłon OFF, mieszanka IDLE CUT-OFF, trymer kierunku na sprawny
            POŻAR SILNIKA: chorągiewka, paliwo silnika OFF (mechanik),
              gaśnica stała — mechanik; nie włączać ponownie
            POŻAR W KADŁUBIE: gaśnica ręczna (bombardier, mechanik, przejście)
            PRĄD: woltomierz < 24 V — mechanik: prądnice, agregat
            KADŁUB PRZECIEKA: pompa zęzowa, czopy, lekko na nos w górę
            """),
    };
    static readonly (string, string)[] mechanik =
    {
        ("W LOCIE", """
            1. Temp. głowic < 230 °C przelot (260 °C max 5 min)
            2. Ciśnienie oleju 70–85 psi, temp. oleju 60–85 °C
            3. Zbiorniki skrzydeł AUTOMATIC, lampka FUEL TRANSFER
            4. Napięcie 28 V, prądy prądnic równe
            5. Co 30 min stan paliwa do pilota
            """),
        ("AWARIE", """
            POŻAR SILNIKA: paliwo silnika OFF, gaśnica stała
            SPADA CIŚNIENIE OLEJU: zgłosić pilotowi — chorągiewka
            PRĄDNICA: pole OFF/ON, agregat i AUX GEN
            WYCIEK PALIWA: odciąć zbiornik, przetłoczyć
            INSTALACJE PO OSTRZALE: J przy uszkodzeniu
            """),
    };

    public override void _Ready()
    {
        Layer = 6;
        var nazwy = new[] { "Courier New", "Courier Prime", "Nimbus Mono PS", "FreeMono", "Liberation Mono", "monospace" };
        var styl = new StyleBoxFlat
        {
            BgColor = new Color(0.93f, 0.9f, 0.8f), BorderColor = new Color(0.36f, 0.26f, 0.16f), BorderWidthTop = 28, BorderWidthBottom = 10,
            BorderWidthLeft = 10, BorderWidthRight = 10, CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6, CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6,
            ContentMarginLeft = 22, ContentMarginRight = 22, ContentMarginTop = 18, ContentMarginBottom = 16, ShadowSize = 12, ShadowColor = new Color(0, 0, 0, 0.45f),
        };
        kartka = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        kartka.AddThemeStyleboxOverride("panel", styl);
        kartka.SetAnchorsPreset(Control.LayoutPreset.CenterRight);
        kartka.CustomMinimumSize = new Vector2(560, 0);
        kartka.Position = new Vector2(-600, -280);
        tekst = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(516, 0) };
        tekst.AddThemeFontOverride("normal_font", new SystemFont { FontNames = nazwy, FontWeight = 500 });
        tekst.AddThemeFontOverride("bold_font", new SystemFont { FontNames = nazwy, FontWeight = 800 });
        tekst.AddThemeFontSizeOverride("normal_font_size", 15);
        tekst.AddThemeFontSizeOverride("bold_font_size", 17);
        tekst.AddThemeColorOverride("default_color", new Color(0.12f, 0.1f, 0.09f));
        kartka.AddChild(tekst);
        AddChild(kartka);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (zablokowane || e is not InputEventKey { Pressed: true, Echo: false } k || k.PhysicalKeycode != Key.L) return;
        Dalej();
        GetViewport().SetInputAsHandled();
    }

    bool podPoprz;

    /// <summary>Kolejna strona (jak klawisz L): po ostatniej chowa.</summary>
    void Dalej()
    {
        strona = strona + 1 >= Strony().Count ? -1 : strona + 1;
        Odswiez();
    }

    public void Aktualizuj(StanKabiny k, float[]? t, int fotel, bool zajete)
    {
        kab = k; tel = t;
        zablokowane = zajete;
        if (zajete && strona >= 0) { strona = -1; kartka.Visible = false; }
        // klik w podkładkę na burcie (PODKLADKA_L / _P w kabinie pilotów) działa jak L
        bool pod = k.Wl(Kabina.I("PODKLADKA_L")) || k.Wl(Kabina.I("PODKLADKA_P"));
        if (pod && !podPoprz && !zajete) Dalej();
        podPoprz = pod;
        string st = fotel >= 0 && fotel < Gra.KluczeFoteli.Count ? Gra.KluczeFoteli[fotel] : "pilot";
        if (st != stanowisko) { stanowisko = st; if (strona >= Strony().Count) strona = -1; }
        if (strona == 0) Odswiez();   // rozruch odhacza się na żywo
    }

    List<(string, string)> Strony()
    {
        var l = new List<(string, string)> { ("ROZRUCH", "") };
        if (stanowisko is "pilot" or "copilot") l.AddRange(pilot);
        else if (stanowisko == "engineer") l.AddRange(mechanik);
        return l;
    }

    void Odswiez()
    {
        kartka.Visible = strona >= 0;
        if (strona < 0) return;
        var strony = Strony();
        var (tyt, tresc) = strony[strona];
        var sb = new StringBuilder();
        sb.Append($"[b]PBM-3D · CHECKLISTA · {tyt}[/b]\n[color=#5a4a3a]{NazwaSt()} · strona {strona + 1}/{strony.Count} · L dalej[/color]\n\n");
        if (strona == 0)
        {
            int n = 0;
            if (kab != null && tel != null && tel.Length >= Tel.Ile)
            {
                var w = new ListaRozruchu.Wsk
                {
                    Napiecie = tel[Tel.Napiecie], Go9Grzanie = tel[Tel.Go9Grzanie], RadarGrzanie = tel[Tel.RadarGrzanie], ApuCisnOleju = tel[Tel.ApuCisnOl],
                    DzialaL = tel[Tel.Dziala0] > 0.5f, DzialaP = tel[Tel.Dziala1] > 0.5f, PradPrzyrz = tel[Tel.PradPrzyrz] > 0.5f,
                    AntenaWl = tel[Tel.AntenaWl], BazaOdlM = tel[Tel.BazaOdl], KodIff = (int)tel[Tel.Atak] >> 4, Noc = Mariner.Sim.Pogoda.Ciemno(tel[Tel.Zegar]),
                };
                foreach (var (t, ok) in ListaRozruchu.Kroki(stanowisko, kab, w))
                    sb.Append(ok ? $"[color=#2d6a2d][X][/color] [color=#6b6358]{++n}. {t}[/color]\n" : $"[ ] {++n}. {t}\n");
            }
            if (n == 0) sb.Append("To stanowisko nie ma listy rozruchu.\nUsiądź (F) przy pilotach, mechaniku, radiu, radarze albo nawigatorze.\n");
        }
        else foreach (var linia in tresc.Split('\n')) sb.Append(linia.Trim() == "---" ? "\n" : linia + "\n");
        tekst.Text = sb.ToString();
    }

    string NazwaSt() => stanowisko switch
    {
        "pilot" => "pilot", "copilot" => "drugi pilot", "engineer" => "mechanik", "radio" => "radiooperator",
        "radar" => "radarzysta", "navigator" => "nawigator", _ => stanowisko,
    };
}
