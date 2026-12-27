// Checklisty na podkładce (kropka, 2026-12-19; wcześniej L, które jest teraz latarką): kartka maszynopisu przypięta do podkładki, kolejne strony co kropkę,
// po ostatniej znika. Pierwsza strona to rozruch Twojego stanowiska z odhaczeniem na żywo (Sim/ListaRozruchu.cs),
// dalej stałe fazy lotu wg AN 01-35ED-1 (uproszczone do tego, co ma gra). Przy otwartej mapie/kartce depesz L nie działa
// (na arkuszu nawigatora L czyści namiary).
using System;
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
    int startStrona = -1;
    bool zablokowane;
    string stanowisko = "";
    StanKabiny? kab; float[]? tel;

    static readonly (string Tytul, string Tresc)[] pilot =
    {
        ("KOŁOWANIE I START", """
            1. Klapy 20° (pulpit 26 DOWN, wskaźnik), trymer steru wys. lekko na nos w górę
            2. Śmigła AUTO, regulatory obrotów do przodu (2800)
            3. Tarcie kwadrantu dokręcone, sprzęgło tarcia — tarcie działa
            4. Mieszanka AUTO RICH (mechanik), sprężarka LOW, klapy chłodnic otwarte
            5. Wiatr w nos, wolant do siebie, gaz płynnie do pełna
            6. Na redanie: wolant lekko oddać, trzymać 6–7° na ślizgu
            7. Oderwanie ok. 70–76 kt — nie podrywać, rozpędzić do 90 kt
            8. Klapy UP od 100 kt, wznoszenie 120 kt
            9. Jak najszybciej 2400 obr./min i 38,5 inHg (bez limitu)
               49 inHg / 2800: najwyżej 5 min, 40,5 / 2600: następne 5
            """),
        ("PRZELOT I PATROL", """
            1. Moc przelotowa 2150 obr./min / 33,5 inHg
               albo oszczędna 1975 / 32; pomiędzy śmigło drga
            2. Mieszanka AUTO LEAN (mechanik), klapy chłodnic głowice do 205 °C
            3. Autopilot: żyroskopy UNCAGED, zawory serw otwarte, AP ON
            4. Światła: pozycyjne nocą, rozpoznawcze OFF poza sygnałem
            5. Odbiornik ARA na 355 kHz MCW — radiolatarnia BZ w słuchawkach
            6. Paliwo: co 30 min stan zbiorników od mechanika
            """),
        ("ATAK TORPEDOWY / ZRZUT", """
            Torpedy zrzucają PILOCI, bomby bombardier.
            1. Przelicznik torpedowy (pulpit 19) na ON, kamera (pulpit 33) ON
            2. Klucz odpalania w gnieździe torpedy (pulpit 13)
            3. Podejście z burty celu, zrzut z 900–1500 m;
               celować przed dziób okrętu (wiersz TY podaje kąt)
            4. Zrzut: najwyżej 800 ft i 200 kt, lot poziomy, bez ślizgu
            5. Osłona w górę, przełącznik ZRZUT (pulpit 14) L lub P
            6. Odejście zakrętem, poza zasięg działek okrętu
            ---
            BOMBY: klucz w gnieździe bomb (pulpit 32) = uzbrojone.
            Zrzut salwą: gałka awaryjnego zrzutu (tablica 24).
            RACK LOCK (tablica 18) w górę = UNLOCK, inaczej nic nie spadnie.
            Bez klucza bomby spadają na bezpiecznik.
            Zrzut z celownika: bombardier przygotowuje tablicę bomb.
            """),
        ("PODEJŚCIE I WODOWANIE", """
            1. Fale i wiatr: wodować wzdłuż grzbietów fal, pod wiatr
            2. Mieszanka AUTO RICH, regulatory obrotów do przodu
            3. Schodzenie 120 kt; klapy dopiero poniżej 108 kt: 20°, potem pełne
            4. Podejście 95–100 kt, opadanie najwyżej 200 ft/min
            5. Przyziemienie na redanie, ok. 3,5° na nos w górę
            6. Gaz na jałowy po przyziemieniu, wolant do siebie
            7. Nocą: reflektory lądowania, flary na wodzie (pulpit 22)
            """),
        ("PULPIT: SZYBY, ŁĄCZNOŚĆ, ŚWIATŁA", """
            SZYBY: wycieraczki WYCIER L/P zbierają wodę (rozbieg, chmura,
              deszcz); w chmurze poniżej 0 °C szron: mechanik włącza
              nagrzewnicę, u nas otwarty wywietrznik na prawej burcie
            PITOT: w chmurze poniżej 0 °C zamarza, prędkościomierz kłamie;
              PITOT HEATER LEFT i RIGHT (pulpit 25) wciśnięte
            ŁĄCZNOŚĆ ATA (pulpit 2): TRANS. POWER ON, VOICE;
              kanał 1 wieża (QNH, zgoda), 2 patrol, 3 tender (boja), 4 awaryjny
            INTERKOM (pulpit 15), suwak: 1 = ja na ATA, 2 = drugi pilot na ATA,
              3 = obaj interkom i ATA, 4 = sam interkom;
              RADIOMAN RECALL wzywa radiooperatora
            IFF przed powrotem (25 Mm od bazy): zasilanie, nadawanie,
              tryb = kod dnia z rozkazu — bez odpowiedzi alarm bazy
            ŚWIATŁA (pulpit 18): reflektory lądowania DOWN (wysuwają się,
              20 A każdy), RUN. LIGHTS BRIGHT/DIM, na boi ANCHOR
            U MECHANIKA: RADIO POWER, obwody U10 (celownik), L8 (interkom,
              ATA), L11 (Pitot, wycieraczki, gniazda) — gdy nic nie działa
            """),
        ("AWARIE", """
            SILNIK STAJE: gaz zamknąć, CHORĄGIEWKA (osłona, pulpit 17/21),
              zapłon OFF, mieszanka IDLE CUT-OFF, trymer kierunku na sprawny
            POŻAR SILNIKA: paliwo silnika OFF i osłony CLOSE (mechanik),
              CHORĄGIEWKA (pilot), zapłon OFF, gdy śmigło stanie;
              nie włączać ponownie; gaśnicy w gondoli nie ma
            OGIEŃ ZBIORNIKA W SKRZYDLE: nurkować, ponad 160 kt
              płomień gaśnie; po ok. 2 min grozi utrata skrzydła
            POŻAR W KADŁUBIE: gaśnica ręczna (bombardier, mechanik, przejście)
            PRĄD: woltomierz < 24 V — mechanik: prądnice, agregat
            KADŁUB PRZECIEKA: pompa zęzowa, czopy, lekko na nos w górę
            """),
    };
    static readonly (string, string)[] mechanik =
    {
        ("W LOCIE", """
            1. Głowice: przelot 205 °C, ciągle do 218, godzina do 235
               (przy starcie do 248)
            2. Ciśnienie oleju 75–90 psi, temp. oleju 70–85 °C (max 102)
            3. Zbiorniki skrzydeł AUTOMATIC, lampka FUEL TRANSFER
            4. Napięcie 28 V, prądy prądnic równe
            5. Co 30 min stan paliwa do pilota
            6. Olej 30 °C, zanim pilot doda gazu
            7. 49 inHg / 2800 i 40,5 / 2600: najwyżej po 5 min
               38,5 / 2400: bez limitu
            8. Sprężarka HIGH od 11 500 ft; zmiana przy 1700 obr.,
               najwyżej raz na 5 min
            """),
        ("AWARIE", """
            POŻAR SILNIKA: paliwo silnika OFF, gaśnica stała
            SPADA CIŚNIENIE OLEJU: zgłosić pilotowi — chorągiewka
            PRĄDNICA: pole OFF/ON, agregat i AUX GEN
            PRZED WALKĄ: pociągnąć CO₂ przedziałów zbiorników
            WYCIEK PALIWA: zużywać najpierw cieknący zbiornik
            INSTALACJE PO OSTRZALE: J przy uszkodzeniu
            """),
    };

    static readonly (string, string)[] radar =
    {
        ("SZUKANIE OKRĘTU", """
            1. POWER, ANTENNA ROTATE, po 60 s TRANSMITTER OPERATE
            2. FUNCTION na SEARCH, TUNING ok. 30, RANGE 50 Mm
            3. Lot do sektora (wiersz MISJA mówi, gdzie jest)
            4. Środek ekranu = my, góra = dziób. Okręt to kropka,
               która wraca przy każdym obrocie w to samo miejsce.
               Plamki koło środka to fale
            5. Wyżej = dalej: z 1500 ft ok. 30 Mm, z 200 ft ok. 26 Mm
            6. Jest echo: B = namiar i odległość dla całej załogi
            7. W ataku: B co minutę, RANGE 20, potem 5 Mm
            8. Powrót: FUNCTION BEACON, TUNING ok. 62 = baza
            """),
    };
    static readonly (string, string)[] nawigator =
    {
        ("NAWIGACJA", """
            M = arkusz. Pasek TERAZ mówi, co zrobić, a żółty
            przycisk pokazuje czym. Samolotu na mapie nie ma:
            trójkąt ZL to miejsce, które sam wyliczasz.
            1. Przed startem: PODAJ KURS PILOTOM do sektora
            2. W locie na wprost: ZMIERZ WIATR, co ok. 20 min
            3. Nie zgadza się z kartką: POPROŚ RADIO O NOWĄ
            4. POPROŚ RADAR: z bazy albo atolu na ekranie wychodzi
               wasza pozycja. PRZYJMIJ ją, trójkąt przeskoczy
            5. Radio: namiar na BZ też daje pozycję
            6. W sektorze: TRASA SZUKANIA, na każdym zakręcie
               podaj nowy kurs
            7. Jest okręt: cel OKRĘT, podaj kurs. Potem cel BAZA
            """),
    };
    static readonly (string, string)[] radio =
    {
        ("NASŁUCH I NAMIAR OKRĘTU", """
            Okręt nadaje telegrafią na 380–520 kHz, co kilka minut
            przez ok. 45 s. Namiar pomaga, zanim złapie go radar.
            1. RAX LOW (dolny odbiornik): CW, TEL B, zakres 2 lub 3
            2. Kręć strojeniem, aż usłyszysz obcą telegrafię;
               odczytaj częstotliwość
            3. DZ: POWER, zakres, ta sama częstotliwość, CW ON, LOOP
            4. Kręć ramą (wał pod sufitem), aż sygnał zniknie
            5. B = linia na mapie nawigatora
            6. Po ok. 5 min drugi namiar: przecięcie = okręt
            """),
        ("MELDUNKI DO BAZY", """
            1. GO-9: FILAMENT, 30 s, PLATE, kanał 2 (4235 kHz)
            2. Kontakt: depesza CONTACT (nr 1–7), PgUp / PgDn, Enter
            3. Odpowiedź bazy: RAX MEDIUM 4235 kHz.
               Dopiero wtedy przychodzi rozkaz ataku
            4. Po ataku: SUNK, DAMAGED albo NO HITS (koniec listy)
            5. Powrót: DZ na 355 kHz, LOOP, minimum = namiar bazy
            """),
    };
    static readonly (string, string)[] bombardier =
    {
        ("ATAK BOMBAMI", """
            Zrzucasz BOMBY. TORPEDY: piloci (pulpit 13 i 14)
            1. MASTER ON zasila celownik i P.D.I.; piloci: klucz bomb (32)
            2. Tablica z lewej: MASTER, STABILIZER, 4 szyny ON
            3. Dźwignia zamków w górę, FUSING na NOSE & TAIL
            4. Osłona w górę, BOMB RELEASE AUTO ON
            5. B = celownik. Mysz na okręt, kółko = powiększenie
            6. LPM = cel zaznaczony, celownik śledzi okręt
            7. Pilot leci wg P.D.I. Drzwi i zrzut idą same, 2 bomby
            8. Pudło: PPM kasuje cel, nowe podejście, znów LPM
            ---
            Bez celownika: MANUAL ON, klucz na przewodzie:
            pierwsze naciśnięcie otwiera drzwi, drugie zrzuca.
            """),
    };

    /// <summary>Rozkaz do wglądu przez cały lot i kto co robi; kroki odhaczają się z etapu misji.</summary>
    string StronaRozkazu()
    {
        if (tel == null || tel.Length < Tel.Ile) return "Brak rozkazu.\n";
        var etap = (EtapMisji)(int)tel[Tel.MisjaEtap];
        int stan = (int)tel[Tel.Atak], atak = stan & 7;
        bool trwa = etap == EtapMisji.Zameldowano && atak == (int)StanAtaku.Trwa;
        var s = Hud.Sytuacja(tel, etap, trwa, kab);
        var sb = new StringBuilder();
        sb.Append($"SEKTOR {tel[Tel.SektorNam]:000}° od bazy, {tel[Tel.SektorOdl]:F0} km ({tel[Tel.SektorOdl] / 1.852f:F0} Mm)\n");
        if (etap == EtapMisji.Patrol && Ustawienia.D.TrybNauki) sb.Append($"[b]{Prowadzenie.GdzieSektor(s)}[/b]\n");
        sb.Append($"IFF tryb {stan >> 4} · ciśnienie przy bazie {tel[Tel.Qnh]:F2}\nOkręt nadaje telegrafią na 380–520 kHz\n\n");
        void K(bool ok, bool teraz, string t) => sb.Append(ok ? $"[color=#2d6a2d][X][/color] [color=#6b6358]{t}[/color]\n" : teraz ? $"[b][>] {t}[/b]\n" : $"[ ] {t}\n");
        bool zameld = etap >= EtapMisji.Zameldowano && atak != 0;
        K(etap > EtapMisji.Odprawa, etap == EtapMisji.Odprawa, "Rozruch i start");
        K(etap > EtapMisji.Patrol, etap == EtapMisji.Patrol, "Lot do sektora i szukanie okrętu:\n    radar SEARCH, radio nasłuch i namiar,\n    nawigator kurs, reszta patrzy na morze");
        K(zameld, etap == EtapMisji.Kontakt, "Radio: depesza CONTACT, czekać na bazę");
        K(atak >= (int)StanAtaku.Zatopiony, trwa, "Atak na okręt\n    BOMBY: bombardier (tablica, B, LPM)\n    TORPEDY: piloci (pulpit 13 i 14)");
        K(atak >= (int)StanAtaku.Zatopiony && (stan & 8) == 0, (stan & 8) != 0, "Radio: depesza o wyniku ataku");
        K(etap == EtapMisji.Koniec, etap == EtapMisji.Powrot || etap == EtapMisji.Zameldowano && !trwa && (stan & 8) == 0, "Powrót: IFF, wodowanie, kotwica przy tenderze");
        return sb.ToString();
    }

    public override void _Ready()
    {
        Layer = 6;
        var nazwy = new[] { "Courier New", "Courier Prime", "Nimbus Mono PS", "FreeMono", "Liberation Mono", "monospace" };
        var styl = new StyleBoxFlat
        {
            BgColor = new Color(0.93f, 0.9f, 0.8f), BorderColor = new Color(0.36f, 0.26f, 0.16f), BorderWidthTop = 28, BorderWidthBottom = 10,
            BorderWidthLeft = 10, BorderWidthRight = 10, CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6, CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6,
            ContentMarginLeft = 22, ContentMarginRight = 22, ContentMarginTop = 38, ContentMarginBottom = 20, ShadowSize = 12, ShadowColor = new Color(0, 0, 0, 0.45f),
        };
        kartka = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        kartka.AddThemeStyleboxOverride("panel", styl);
        kartka.SetAnchorsPreset(Control.LayoutPreset.CenterRight);
        kartka.CustomMinimumSize = new Vector2(560, 0);
        kartka.Position = new Vector2(-600, -240);
        tekst = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(516, 0) };
        tekst.AddThemeFontOverride("normal_font", new SystemFont { FontNames = nazwy, FontWeight = 500 });
        tekst.AddThemeFontOverride("bold_font", new SystemFont { FontNames = nazwy, FontWeight = 800 });
        tekst.AddThemeFontSizeOverride("normal_font_size", 15);
        tekst.AddThemeFontSizeOverride("bold_font_size", 17);
        tekst.AddThemeColorOverride("default_color", new Color(0.12f, 0.1f, 0.09f));
        kartka.AddChild(tekst);
        AddChild(kartka);
        foreach (var f in OS.GetCmdlineUserArgs()) if (f.StartsWith("--checklista=")) startStrona = int.Parse(f[13..]);   // zrzuty: otwarta strona
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (zablokowane || e is not InputEventKey { Pressed: true, Echo: false } || !e.IsAction("checklista_dalej")) return;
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
        if (startStrona >= 0 && t != null && t.Length >= Tel.Ile) { strona = Math.Min(startStrona, Strony().Count - 1); Odswiez(); }
        zablokowane = zajete;
        if (zajete && strona >= 0) { strona = -1; kartka.Visible = false; }
        // klik w podkładkę na burcie (PODKLADKA_L / _P w kabinie pilotów) działa jak L
        bool pod = k.Wl(Kabina.I("PODKLADKA_L")) || k.Wl(Kabina.I("PODKLADKA_P"));
        if (pod && !podPoprz && !zajete) Dalej();
        podPoprz = pod;
        string st = fotel >= 0 && fotel < Gra.KluczeFoteli.Count ? Gra.KluczeFoteli[fotel] : "pilot";
        if (st != stanowisko) { stanowisko = st; if (strona >= Strony().Count) strona = -1; }
        if (strona >= 0 && Strony()[strona].Item1 is Rozruch or Rozkaz or Wiatr) Odswiez();   // odhaczają się na żywo
    }

    const string Rozruch = "ROZRUCH", Rozkaz = "ROZKAZ I ZADANIA", Wiatr = "WIATR NA DZIŚ";

    List<(string, string)> Strony()
    {
        // na wodzie przed startem najpierw rozruch, w powietrzu rozkaz i instrukcja stanowiska
        bool odprawa = tel == null || tel.Length < Tel.Ile || (int)tel[Tel.MisjaEtap] == (int)EtapMisji.Odprawa;
        var l = new List<(string, string)> { (Rozkaz, "") };
        l.Insert(odprawa ? 0 : 1, (Rozruch, ""));
        var st = stanowisko switch { "pilot" or "copilot" => pilot, "engineer" => mechanik, "radar" => radar, "radio" => radio, "bombardier" => bombardier, "navigator" => nawigator, _ => null };
        if (st != null) l.InsertRange(odprawa ? 2 : 1, st);
        if (stanowisko is "navigator" or "pilot" or "copilot") l.Add((Wiatr, ""));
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
        if (tyt == Rozkaz) sb.Append(StronaRozkazu());
        else if (tyt == Wiatr) sb.Append(StronaWiatru());
        else if (tyt == Rozruch)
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

    /// <summary>Rozpiska wiatru na kolejne godziny (Sim/WiatrDnia.cs), ta sama co na stole nawigatora.</summary>
    string StronaWiatru()
    {
        if (tel == null || tel.Length < Tel.Ile || WiatrDnia.Kartka.ZKodu((int)tel[Tel.KartkaWiatru]) is not { Jest: true } k) return "Brak rozpiski.\n";
        var sb = new StringBuilder($"Wydana {k.Wydana}. Skąd wieje, prędkość w węzłach.\nIm później po wydaniu, tym mniej pewna.\nNową daje baza: radio, WEATHER REPORT REQUEST\n\n");
        sb.Append("godz.  skąd    woda  1500 ft  5000 ft\n");
        int g = (int)(tel[Tel.Zegar] / 3600);
        for (int i = 0; i < 12; i++)
        {
            var w = WiatrDnia.Wiersz(k, Mariner.Sim.Pogoda.Ziarno, g + i);
            string l = $"{w.Godz}   {w.Kier}  {w.Woda,5}  {w.Ft1500,7}  {w.Ft5000,7}";
            sb.Append(i == 0 ? $"[b]{l}  teraz[/b]\n" : l + "\n");
        }
        return sb.ToString();
    }

    string NazwaSt() => stanowisko switch
    {
        "pilot" => "pilot", "copilot" => "drugi pilot", "engineer" => "mechanik", "radio" => "radiooperator",
        "radar" => "radarzysta", "navigator" => "nawigator", "bombardier" => "bombardier", _ => stanowisko,
    };
}
