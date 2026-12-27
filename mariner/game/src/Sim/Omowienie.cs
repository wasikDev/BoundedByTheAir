// Omówienie po misji (pre-alfa): dziennik lotu zbierany u hosta w trakcie misji i raport dla całej załogi.
// Dziennik (DziennikLotu) liczy się w Misja.Krok: start, wykrycie, meldunek, przyziemienie (opadanie, uderzenie wody,
// odbicia), przeciążenia, uszkodzenia płatowca, awarie (kiedy wystąpiły, czy usunięte albo opanowane, skutek).
// Raport (RaportMisji) to zamrożony obraz dziennika + załoga + wynik nawigatora (liczony u nawigatora, bo arkusz
// nawigacyjny jest lokalny) — pakowany do bajtów i rozsyłany do wszystkich graczy. Oceny to założenia gry (C),
// opis progów w docs/OMOWIENIE_PO_MISJI.md.
using System;
using System.Collections.Generic;
using System.IO;

namespace Mariner.Sim;

/// <summary>Jedna awaria w dzienniku lotu.</summary>
public class WpisAwarii
{
    public Awaria A;
    public double Od = -1;          // s czasu misji
    public double Usunieta = -1;    // s: zniknęła z listy awarii (naprawiona, ugaszona, wymieniona)
    public double Opanowana = -1;   // s: załoga zrobiła to, co trzeba (obejście), choć usterka zostaje
    public string Skutek = "";      // wypełniane przy zamknięciu dziennika
}

/// <summary>Zbieranie danych lotu u hosta. Bez Godota (testy w testy/OmowienieTest.cs).</summary>
public class DziennikLotu
{
    public double CzasStartu = -1;                     // oderwanie od wody
    public double OdlWykryciaM = -1, WysWykryciaFt = -1, ZasiegRadaruM = -1;
    public double MaxNz = 1, MinNz = 1, MaxIasKt;
    public double MaxGlowicC;
    // przyziemienie (pierwsze po starcie)
    public bool Przyziemienie;
    public double PrzyzCzas = -1, PrzyzVyFpm, PrzyzIasKt, PrzyzPochDeg, PrzyzPrzeDeg, PrzyzG, PrzyzOdlBazyM;
    public int Odbicia;
    double odbicieOd = -1, odbicieWys;
    bool naWodziePoprz = true;
    public readonly List<WpisAwarii> Awarie = new();
    readonly HashSet<Awaria> poprz = new();
    public int Depesze;                                // potwierdzenia bazy w czasie lotu
    int potwStart = -1;

    public void Krok(double dt, double czas, Samolot s, Systemy y, Misja m)
    {
        if (potwStart < 0) potwStart = y.PotwierdzeniaBazy;
        Depesze = y.PotwierdzeniaBazy - potwStart;
        bool naWodzie = s.NaWodzie;
        bool wLocie = CzasStartu >= 0;
        if (!naWodzie && CzasStartu < 0 && s.WysNadWoda > 3) { CzasStartu = czas; wLocie = true; }
        if (wLocie && !naWodzie && !Przyziemienie)
        {
            MaxNz = Math.Max(MaxNz, s.Nz); MinNz = Math.Min(MinNz, s.Nz);
            MaxIasKt = Math.Max(MaxIasKt, s.IasKt);
        }
        for (int i = 0; i < 2; i++) MaxGlowicC = Math.Max(MaxGlowicC, y.TempGlowic[i]);
        // przyziemienie: pierwsze zetknięcie z wodą po starcie; uderzenie wody liczymy przez 4 s
        if (wLocie && naWodzie && !naWodziePoprz && !Przyziemienie && s.IasKt > 30)   // F2 (postawienie na wodzie) to nie wodowanie
        {
            Przyziemienie = true; PrzyzCzas = czas;
            PrzyzVyFpm = -s.Vy / Jedn.Ft * 60; PrzyzIasKt = s.IasKt;
            s.Q.Katy(out _, out double poch, out double prze);
            PrzyzPochDeg = poch / Jedn.Deg; PrzyzPrzeDeg = prze / Jedn.Deg;
            PrzyzOdlBazyM = Math.Sqrt(s.Poz.X * s.Poz.X + s.Poz.Z * s.Poz.Z);
            s.MaxUderzenieG = 0;
        }
        if (Przyziemienie && czas - PrzyzCzas < 4) PrzyzG = Math.Max(PrzyzG, s.MaxUderzenieG);
        // odbicie: stępka co najmniej 0,5 m nad wodą i ponad 0,5 s w powietrzu, w ciągu 30 s od przyziemienia. Do 2026-12-22 liczyło się
        // każde pół sekundy bez wody, więc samo muskanie grzbietów fal (przerwy 10–20 cm) dawało kilka „odbić”
        if (Przyziemienie && czas - PrzyzCzas < 30)
        {
            if (!naWodzie) { if (odbicieOd < 0) { odbicieOd = czas; odbicieWys = 0; } odbicieWys = Math.Max(odbicieWys, s.PrzeswitDna); }
            else { if (odbicieOd >= 0 && czas - odbicieOd > 0.5 && odbicieWys > 0.5) Odbicia++; odbicieOd = -1; }
        }
        naWodziePoprz = naWodzie;
        // awarie: nowe, usunięte, opanowane
        foreach (var a in y.Awarie)
            if (!poprz.Contains(a)) Awarie.Add(new WpisAwarii { A = a, Od = czas });
        foreach (var w in Awarie)
        {
            bool jest = y.Awarie.Contains(w.A);
            if (!jest && w.Usunieta < 0) w.Usunieta = czas;
            if (jest && w.Usunieta >= 0) { w.Usunieta = -1; }          // wróciła (np. nowy pożar)
            if (jest && w.Opanowana < 0 && Opanowana(w.A, s, y)) w.Opanowana = czas;
        }
        poprz.Clear(); foreach (var a in y.Awarie) poprz.Add(a);
    }

    /// <summary>Wykrycie celu (wołane z Misja przy przejściu do etapu Kontakt).</summary>
    public void Wykrycie(Samolot s, Systemy y, Misja m)
    {
        OdlWykryciaM = m.OdlCelu(s.Poz); WysWykryciaFt = s.Poz.Y / Jedn.Ft;
        ZasiegRadaruM = y.ZasiegEchaCelu(s);
    }

    static int I(string id) => Kabina.I(id);

    /// <summary>Czy załoga zrobiła obejście z katalogu awarii (usterka zostaje, ale jest pod kontrolą).</summary>
    public static bool Opanowana(Awaria a, Samolot s, Systemy y)
    {
        var K = y.K;
        int str = a.ToString().EndsWith("P") ? 1 : 0;
        string LP = str == 0 ? "L" : "P";
        return a switch
        {
            Awaria.WyciekOlejuL or Awaria.WyciekOlejuP => K.Wl(I("CHOR_" + LP)) && !s.Silniki[str].Zatarty,
            Awaria.PompaPaliwaL or Awaria.PompaPaliwaP => K.Poz(I("FE_BOOST_" + LP)) == 2,
            Awaria.RegulatorL or Awaria.RegulatorP => K.Poz(I("SMIG_TRYB_" + LP)) == 1 || K.Wl(I("CHOR_" + LP)),
            Awaria.IskrownikL or Awaria.IskrownikP => K.Poz(I("ZAP_" + LP)) == 2,
            Awaria.PompaPrzetlL or Awaria.PompaPrzetlP => K.Poz(I("FE_PAL_KRZYZ")) == 1,
            Awaria.Przetwornica => K.Wl(I("FE_INWERTER_WYB")),
            Awaria.SilnikKlap => K.Poz(I("KLAPY_KORBA")) > 0,
            Awaria.PrzeciekKadluba => y.Uszczelnienie >= 1,
            _ => false,
        };
    }

    public static string Nazwa(Awaria a) => a switch
    {
        Awaria.WyciekOlejuL => "Wyciek oleju, silnik L", Awaria.WyciekOlejuP => "Wyciek oleju, silnik P",
        Awaria.PompaPaliwaL => "Pompa paliwa silnika L", Awaria.PompaPaliwaP => "Pompa paliwa silnika P",
        Awaria.PradnicaL => "Prądnica L", Awaria.PradnicaP => "Prądnica P",
        Awaria.PompaPodcisnienia => "Pompa podciśnienia L", Awaria.PompaPodcisnieniaP => "Pompa podciśnienia P",
        Awaria.RegulatorL => "Regulator śmigła L", Awaria.RegulatorP => "Regulator śmigła P",
        Awaria.SilnikKlap => "Silnik klap", Awaria.WyciekPaliwa => "Wyciek paliwa",
        Awaria.IskrownikL => "Iskrownik silnika L", Awaria.IskrownikP => "Iskrownik silnika P",
        Awaria.PompaPrzetlL => "Pompa przetłaczająca L", Awaria.PompaPrzetlP => "Pompa przetłaczająca P",
        Awaria.Przetwornica => "Przetwornica główna",
        Awaria.PozarSilnikaL => "Pożar silnika L", Awaria.PozarSilnikaP => "Pożar silnika P", Awaria.PozarKadluba => "Pożar w kadłubie",
        Awaria.KlapyUszkodzone => "Klapy uszkodzone (prędkość)", Awaria.PrzeciekKadluba => "Przeciek dna",
        Awaria.LampaNadajnika => "Lampa nadajnika GO-9", Awaria.OdbiornikRadia => "Odbiornik radiowy",
        Awaria.Radar => "Radar", Awaria.OlejAutopilota => "Olej autopilota", Awaria.SzybaPeknieta => "Pęknięta szyba",
        Awaria.WodaWPaliwie => "Woda w paliwie", Awaria.PozarZbiornikaL => "Pożar zbiornika, skrzydło L", Awaria.PozarZbiornikaP => "Pożar zbiornika, skrzydło P",
        _ => a.ToString(),
    };

    /// <summary>Kto ma się tym zająć (skrót stanowiska jak w katalogu awarii).</summary>
    public static string Kto(Awaria a) => a switch
    {
        Awaria.RegulatorL or Awaria.RegulatorP or Awaria.IskrownikL or Awaria.IskrownikP or Awaria.SilnikKlap
            or Awaria.KlapyUszkodzone or Awaria.OlejAutopilota or Awaria.SzybaPeknieta or Awaria.PompaPodcisnienia or Awaria.PompaPodcisnieniaP
            or Awaria.PozarZbiornikaL or Awaria.PozarZbiornikaP => "PIL",
        Awaria.LampaNadajnika or Awaria.OdbiornikRadia => "RAD",
        Awaria.Radar => "NAW",
        Awaria.PozarKadluba or Awaria.PrzeciekKadluba => "ZAŁ",
        Awaria.PozarSilnikaL or Awaria.PozarSilnikaP or Awaria.WyciekOlejuL or Awaria.WyciekOlejuP => "PIL+MECH",
        _ => "MECH",
    };

    /// <summary>Zamknięcie dziennika: skutki awarii na koniec lotu.</summary>
    public void Zamknij(double czas, Samolot s, Systemy y)
    {
        foreach (var w in Awarie)
        {
            int str = w.A.ToString().EndsWith("P") ? 1 : 0;
            string sil = str == 0 ? "lewy" : "prawy";
            w.Skutek = w.A switch
            {
                Awaria.WyciekOlejuL or Awaria.WyciekOlejuP or Awaria.PozarSilnikaL or Awaria.PozarSilnikaP or Awaria.RegulatorL or Awaria.RegulatorP
                    or Awaria.PompaPaliwaL or Awaria.PompaPaliwaP or Awaria.IskrownikL or Awaria.IskrownikP or Awaria.WodaWPaliwie
                    => s.Silniki[str].Zatarty ? $"{sil} silnik zatarty" : y.K.Wl(Kabina.I(str == 0 ? "CHOR_L" : "CHOR_P")) ? $"{sil} w chorągiewce"
                       : y.Dziala[str] ? $"{sil} pracował" : $"{sil} stanął",
                Awaria.PradnicaL or Awaria.PradnicaP => $"akumulator {y.Akumulator * 100:F0}%",
                Awaria.WyciekPaliwa => $"zostało {SumaGal(y):F0} gal",
                Awaria.PrzeciekKadluba => $"woda {SumaWody(y):F1} t",
                Awaria.KlapyUszkodzone => $"klapy {s.KlapyKat * 100:F0}%",
                _ => "",
            };
        }
    }

    public static double SumaGal(Systemy y) { double g = 0; foreach (var z in y.ZbiornikGal) g += z; return g; }
    public static double SumaWody(Systemy y) { double w = 0; foreach (var z in y.Woda) w += z; return w; }
}

/// <summary>Raport z lotu dla całej załogi: zamrożony dziennik + załoga + nawigacja. Pakowany do sieci.</summary>
public class RaportMisji
{
    public const int Wersja = 4;
    public bool Koncowy;                    // misja zakończona (false = raport wstępny w trakcie lotu)
    public int Etap;
    public int Ziarno;
    public double SektorNam, SektorOdlKm;
    public double Zegar;                     // godzina wystawienia (s od północy)
    public double CzasMisji, CzasStartu = -1, CzasKontaktu = -1, CzasMeldunku = -1, CzasWodowania = -1;
    public string Wykrycie = "";             // "radar" / "wzrok" / ""
    public double OdlWykryciaKm = -1, WysWykryciaFt = -1, ZasiegRadaruKm = -1;
    public double PaliwoZuzyteGal, PaliwoZostaloGal, ZrzuconoGal;
    public double OdlBazyKm;
    public double MaxNz, MinNz, MaxIasKt, MaxGlowicC;
    public bool Przyziemienie;
    public double PrzyzVyFpm, PrzyzIasKt, PrzyzPochDeg, PrzyzPrzeDeg, PrzyzG, PrzyzOdlBazyKm;
    public int Odbicia;
    public bool SkrzydloUrwane, PlywakUrwany, KadlubRozbity, OgonUrwany, SilnikUrwany;
    public int SilnikiZniszczone;
    public double PogiecieCm, WodaT;
    public int Depesze, LampyZuzyte;
    public bool RadarSlaby;
    // atak na okręt (Misja.KrokAtaku)
    public StanAtaku Atak; public bool WynikZameldowany;
    public int BombyZrzucone, BombyTrafione, BombyBliskie, TorpedyZrzucone, TorpedyTrafione;
    public readonly List<(int A, double Od, double Usunieta, double Opanowana, string Skutek)> Awarie = new();
    // wodowanie awaryjne na morzu (Misja.KrokAwaryjny): URATOWANI / ZATONĘLI / NIEODNALEZIENI
    public bool Awaryjne, Zatonal; public string WynikAwaryjny = "";
    public bool Uratowani => Awaryjne && WynikAwaryjny == "URATOWANI";
    /// <summary>Stan = stopień ran na koniec lotu (RanyZalogi: 0 zdrowy … 3 zabity).</summary>
    public readonly List<(string Stanowisko, string Nazwa, int Stan)> Zaloga = new();
    public int IluWStanie(int od, int doStanu) { int n = 0; foreach (var z in Zaloga) if (z.Stan >= od && z.Stan <= doStanu) n++; return n; }
    // nawigator (liczy jego komputer)
    public bool NawJest;
    public string NawKto = "";
    public float NawSredniKm = -1, NawMaxKm = -1, NawKoncowyKm = -1, NawPrzyKontakcieKm = -1;
    public int NawFixy;

    public static RaportMisji Z(Misja m, Samolot s, Systemy y)
    {
        var d = m.Dziennik;
        var r = new RaportMisji
        {
            Koncowy = m.Etap == EtapMisji.Koniec, Etap = (int)m.Etap, Ziarno = m.Ziarno,
            SektorNam = m.SektorNamiarDeg, SektorOdlKm = m.SektorOdlKm, Zegar = y.Zegar,
            CzasMisji = m.Czas, CzasStartu = d.CzasStartu, CzasKontaktu = m.CzasKontaktu, CzasMeldunku = m.CzasMeldunku, CzasWodowania = m.CzasWodowania,
            Wykrycie = m.CzasKontaktu < 0 ? "" : m.WykrytyRadarem ? "radar" : "wzrok",
            OdlWykryciaKm = d.OdlWykryciaM < 0 ? -1 : d.OdlWykryciaM / 1000, WysWykryciaFt = d.WysWykryciaFt,
            ZasiegRadaruKm = d.ZasiegRadaruM < 0 ? -1 : d.ZasiegRadaruM / 1000,
            PaliwoZostaloGal = DziennikLotu.SumaGal(y), ZrzuconoGal = y.ZrzuconoGal,
            OdlBazyKm = Math.Sqrt(s.Poz.X * s.Poz.X + s.Poz.Z * s.Poz.Z) / 1000,
            MaxNz = d.MaxNz, MinNz = d.MinNz, MaxIasKt = d.MaxIasKt, MaxGlowicC = d.MaxGlowicC,
            Przyziemienie = d.Przyziemienie, PrzyzVyFpm = d.PrzyzVyFpm, PrzyzIasKt = d.PrzyzIasKt, PrzyzPochDeg = d.PrzyzPochDeg,
            PrzyzPrzeDeg = d.PrzyzPrzeDeg, PrzyzG = d.PrzyzG, PrzyzOdlBazyKm = d.PrzyzOdlBazyM / 1000, Odbicia = d.Odbicia,
            OgonUrwany = s.OgonMaska != 0, SilnikUrwany = s.SilnikUrwany[0] || s.SilnikUrwany[1], SkrzydloUrwane = s.Urwane[0] || s.Urwane[1], PlywakUrwany = s.PlywakUrwany[0] || s.PlywakUrwany[1],
            KadlubRozbity = y.KadlubRozbity, SilnikiZniszczone = (y.SilnikZniszczony[0] ? 1 : 0) + (y.SilnikZniszczony[1] ? 1 : 0),
            PogiecieCm = Math.Max(s.Pogiecie[0], s.Pogiecie[1]) * 100, WodaT = DziennikLotu.SumaWody(y),
            Depesze = d.Depesze, LampyZuzyte = 3 - y.LampyZapasowe, RadarSlaby = y.RadarJakosc < 0.9,
            Awaryjne = m.Awaryjne, Zatonal = m.Zatonal, WynikAwaryjny = m.Wynik,
            Atak = m.Atak, WynikZameldowany = m.WynikZameldowany, BombyZrzucone = y.ZrzuconeBomby, BombyTrafione = y.TrafieniaBomb, BombyBliskie = y.BliskieBomby,
            TorpedyZrzucone = y.ZrzuconeTorpedy, TorpedyTrafione = y.TrafieniaTorped,
        };
        double start = m.PaliwoStart < 0 ? r.PaliwoZostaloGal : m.PaliwoStart;
        r.PaliwoZuzyteGal = Math.Max(0, start - r.PaliwoZostaloGal);
        foreach (var w in d.Awarie) r.Awarie.Add(((int)w.A, w.Od, w.Usunieta, w.Opanowana, w.Skutek));
        return r;
    }

    public void UstawNawigacje(string kto, float sredni, float max, float koncowy, float przyKontakcie, int fixy)
    {
        NawJest = true; NawKto = kto; NawSredniKm = sredni; NawMaxKm = max; NawKoncowyKm = koncowy; NawPrzyKontakcieKm = przyKontakcie; NawFixy = fixy;
    }

    // ---------------- oceny (założenia gry) ----------------
    public enum Ocena { Brak = 0, BardzoDobrze = 1, Dobrze = 2, Dostatecznie = 3, Niedostatecznie = 4 }
    public static string Slownie(Ocena o) => o switch
    {
        Ocena.BardzoDobrze => "BARDZO DOBRZE", Ocena.Dobrze => "DOBRZE", Ocena.Dostatecznie => "DOSTATECZNIE",
        Ocena.Niedostatecznie => "NIEDOSTATECZNIE", _ => "—",
    };

    public Ocena OcenaWodowania()
    {
        if (!Przyziemienie) return Ocena.Brak;
        if (SkrzydloUrwane || OgonUrwany || KadlubRozbity || SilnikiZniszczone > 0 || PlywakUrwany || PrzyzG > Systemy.GPekniecieDna || PrzyzVyFpm > 700) return Ocena.Niedostatecznie;
        var o = PrzyzVyFpm <= 200 && PrzyzG <= 2.2 ? Ocena.BardzoDobrze : PrzyzVyFpm <= 400 && PrzyzG <= 2.7 ? Ocena.Dobrze : Ocena.Dostatecznie;
        if (Odbicia > 0 || Math.Abs(PrzyzPrzeDeg) > 5 || PrzyzPochDeg < 0) o = (Ocena)Math.Min(4, (int)o + 1);
        return o;
    }

    public string OpisWodowania()
    {
        if (!Przyziemienie) return "nie wodowano";
        if (PrzyzG > Systemy.GPekniecieDna) return "bardzo twarde — pęknięte dno";
        if (PrzyzVyFpm > 700) return "bardzo twarde";
        if (PrzyzVyFpm > 400 || PrzyzG > 2.7) return "twarde";
        if (Odbicia > 0) return Odbicia == 1 ? "z odbiciem" : $"z {Odbicia} odbiciami";
        return PrzyzVyFpm <= 200 ? "miękkie" : "poprawne";
    }

    public Ocena OcenaMeldunku()
    {
        if (CzasKontaktu < 0) return Ocena.Brak;
        if (CzasMeldunku < 0) return Ocena.Niedostatecznie;
        double min = (CzasMeldunku - CzasKontaktu) / 60;
        return min <= 5 ? Ocena.BardzoDobrze : min <= 10 ? Ocena.Dobrze : min <= 20 ? Ocena.Dostatecznie : Ocena.Niedostatecznie;
    }

    /// <summary>Atak na okręt: zatopiony, trafiony bezpośrednio, tylko bliskie wybuchy, bez trafień; zaniechany = bez oceny.</summary>
    public Ocena OcenaAtaku() => Atak switch
    {
        StanAtaku.Zatopiony => Ocena.BardzoDobrze,
        StanAtaku.Uszkodzony => BombyTrafione + TorpedyTrafione > 0 ? Ocena.Dobrze : Ocena.Dostatecznie,
        StanAtaku.Chybiony => Ocena.Niedostatecznie,
        _ => Ocena.Brak,
    };

    /// <summary>Zadanie jako całość: znaleźć, zameldować, zaatakować.</summary>
    public Ocena OcenaZadania()
    {
        if (CzasStartu < 0 && CzasKontaktu < 0) return Ocena.Brak;
        if (CzasKontaktu < 0 || CzasMeldunku < 0) return Ocena.Niedostatecznie;
        return OcenaAtaku() is var a && a != Ocena.Brak ? (Ocena)Math.Min((int)a, 3) : Ocena.Dostatecznie;   // zameldowany kontakt to już zadanie w części wykonane
    }

    /// <summary>Ocena całego lotu (progi zgadnięte): zadanie liczy się potrójnie, reszta po razie. Utrata samolotu = najwyżej dostatecznie, śmierć kogoś z załogi = najwyżej dobrze.</summary>
    public Ocena OcenaLotu()
    {
        var zad = OcenaZadania(); if (zad == Ocena.Brak) return Ocena.Brak;
        if (Awaryjne && !Uratowani) return Ocena.Niedostatecznie;
        double s = 3 * (int)zad, w = 3;
        foreach (var o in new[] { OcenaWodowania(), OcenaWykrycia(), OcenaMeldunku(), OcenaNawigacji(), OcenaAwarii() }) if (o != Ocena.Brak) { s += (int)o; w++; }
        int r = Math.Clamp((int)Math.Round(s / w), 1, 4);
        if (SkrzydloUrwane || KadlubRozbity || Zatonal) r = Math.Max(r, 3);
        if (IluWStanie(RanyZalogi.Zabity, RanyZalogi.Zabity) > 0) r = Math.Max(r, 2);
        return (Ocena)r;
    }

    public Ocena OcenaNawigacji()
    {
        if (!NawJest) return Ocena.Brak;
        float b = NawPrzyKontakcieKm >= 0 ? Math.Max(NawPrzyKontakcieKm, NawSredniKm) : NawSredniKm;
        return b <= 3 ? Ocena.BardzoDobrze : b <= 8 ? Ocena.Dobrze : b <= 15 ? Ocena.Dostatecznie : Ocena.Niedostatecznie;
    }

    public Ocena OcenaWykrycia()
    {
        if (CzasKontaktu < 0) return CzasStartu >= 0 ? Ocena.Niedostatecznie : Ocena.Brak;
        if (Wykrycie == "wzrok") return Ocena.Dostatecznie;   // radar nie znalazł okrętu, zanim było go widać
        double u = ZasiegRadaruKm > 0 ? OdlWykryciaKm / ZasiegRadaruKm : 1;
        return u >= 0.7 ? Ocena.BardzoDobrze : u >= 0.4 ? Ocena.Dobrze : Ocena.Dostatecznie;
    }

    public Ocena OcenaAwarii(string? kto = null)
    {
        int zle = 0, ok = 0;
        foreach (var a in Awarie)
        {
            if (kto != null && !DziennikLotu.Kto((Awaria)a.A).Contains(kto)) continue;
            if (a.Usunieta >= 0 || a.Opanowana >= 0 || Zawsze((Awaria)a.A)) ok++; else zle++;
            if (a.Skutek.Contains("zatarty")) zle += 2;
        }
        if (zle + ok == 0) return Ocena.Brak;
        if ((SkrzydloUrwane || OgonUrwany) && kto == null) zle += 3;
        return zle == 0 ? Ocena.BardzoDobrze : zle <= ok / 2 ? Ocena.Dobrze : zle <= ok ? Ocena.Dostatecznie : Ocena.Niedostatecznie;
    }

    /// <summary>Usterki, których w locie się nie naprawia ani nie obchodzi przełącznikiem (wystarczy dolecieć).</summary>
    public static bool Zawsze(Awaria a) => a is Awaria.PradnicaL or Awaria.PradnicaP or Awaria.PompaPodcisnienia or Awaria.PompaPodcisnieniaP
        or Awaria.OlejAutopilota or Awaria.SzybaPeknieta or Awaria.WyciekPaliwa or Awaria.KlapyUszkodzone;

    /// <summary>Co poprawić następnym razem (procedury z katalogu awarii i AN), najważniejsze najpierw.</summary>
    public List<string> Wskazowki()
    {
        var l = new List<string>();
        if (KadlubRozbity) l.Add("Kadłub rozbity o wodę: wodować z opadaniem 100–200 ft/min, poniżej 90 kt, nos lekko w górze; zderzenie przy dużej prędkości kończy lot.");
        else if (SilnikiZniszczone > 0) l.Add("Śmigło dotknęło wody albo silnik zalało: na wodzie bez dużych przechyleń, przy kołysaniu skrzydło na pływaku.");
        if (OgonUrwany) l.Add("Usterzenie urwane ostrzałem albo przeciążeniem: z postrzelanym ogonem łagodnie, bez dużej prędkości i gwałtownych sterów.");
        if (SkrzydloUrwane) l.Add("Skrzydło urwane: przeciążenie, pożar albo pocisk 127 mm z okrętu. Ostre manewry poniżej 2,5 g, pożar silnika gasić od razu (F1).");
        foreach (var a in Awarie)
        {
            if (a.Usunieta >= 0 || a.Opanowana >= 0 || Zawsze((Awaria)a.A)) continue;
            string co = (Awaria)a.A switch
            {
                Awaria.WyciekOlejuL or Awaria.WyciekOlejuP => "zdjąć moc, chorągiewka, zapłon OFF, mechanik zamyka zawór paliwa silnika (A1)",
                Awaria.PompaPaliwaL or Awaria.PompaPaliwaP => "mechanik: pompa w skrzydle na EMERGENCY (A2)",
                Awaria.RegulatorL or Awaria.RegulatorP => "przełącznik śmigła: DEC RPM kilka sekund, potem STAŁY SKOK (A5)",
                Awaria.IskrownikL or Awaria.IskrownikP => "próba iskrowników, zostawić zapłon na R (A8)",
                Awaria.PompaPrzetlL or Awaria.PompaPrzetlP => "mechanik: zawór krzyżowy na CROSSOVER (A9)",
                Awaria.Przetwornica => "mechanik: przetwornica na SPARE (F15)",
                Awaria.SilnikKlap => "przełącznik klap OFF i ręczna korba albo wodowanie bez klap (A6, F3)",
                Awaria.PrzeciekKadluba => "uszczelnić przeciek (trzymać LPM), zawór na ten przedział i pompa zęzowa pod tablicą mechanika (F6)",
                Awaria.PozarSilnikaL or Awaria.PozarSilnikaP => "zawór paliwa silnika OFF, chorągiewka, osłony zamknąć, zapłon OFF, gdy śmigło stanie (F1)",
                Awaria.PozarZbiornikaL or Awaria.PozarZbiornikaP => "nurkować, ponad 160 kt pęd powietrza zdmuchuje ogień (F8)",
                Awaria.PozarKadluba => "zdjąć gaśnicę i trzymać LPM na ogniu (F2)",
                Awaria.LampaNadajnika or Awaria.OdbiornikRadia => "radio: urządzenie OFF, lampa ze skrzynki zapasowej (F13)",
                Awaria.Radar => "radar: zasilanie OFF na minutę, potem włączyć i rozgrzać (F14)",
                Awaria.WodaWPaliwie => "mechanik: spust osadnika DRAIN łącznie 25 s (F20)",
                _ => "",
            };
            if (co != "") l.Add($"{DziennikLotu.Nazwa((Awaria)a.A)} — nieopanowane: {co}.");
        }
        if (Przyziemienie)
        {
            if (PrzyzG > Systemy.GPekniecieDna) l.Add($"Uderzenie wody {PrzyzG:F1} g pękło dno. Wyrównać wyżej i przyziemić z opadaniem 100–200 ft/min.");
            else if (PrzyzVyFpm > 400) l.Add($"Opadanie {PrzyzVyFpm:F0} ft/min przy przyziemieniu — wyrównać wcześniej, cel 100–200 ft/min.");
            if (Odbicia > 0) l.Add("Odbicie od wody: po przyziemieniu zdjąć gaz i nie ściągać wolantu, trym 6–8°, nie wodować za szybko.");
            if (Math.Abs(PrzyzPrzeDeg) > 5) l.Add($"Przechylenie {Math.Abs(PrzyzPrzeDeg):F0}° przy wodowaniu — pływak może się oderwać (C4).");
            if (PrzyzPochDeg < 0) l.Add("Przyziemienie na dziób: groźba galopowania, przyziemiać na redanie z nosem lekko w górze.");
        }
        if (CzasKontaktu >= 0 && (CzasMeldunku < 0 || CzasMeldunku - CzasKontaktu > 600))
            l.Add("Meldunek o kontakcie za późno: nadajnik GO-9 rozgrzany i dostrojony na 4235 kHz przed wejściem w sektor.");
        if (Atak == StanAtaku.Chybiony) l.Add("Atak bez trafień: ok. 1000 ft, 20–30 s prosto i poziomo przed zrzutem, wskazówka P.D.I. na środku, stabilizator celownika ON.");
        else if (Atak == StanAtaku.Zaniechany && Koncowy) l.Add("Okręt nie został zaatakowany: tablicę bomb, celownik i klucz bomb przygotować w drodze do celu.");
        if (Koncowy && !WynikZameldowany && (Atak is StanAtaku.Zatopiony or StanAtaku.Uszkodzony or StanAtaku.Chybiony)) l.Add("Wynik ataku niezameldowany: depesza SUNK, DAMAGED albo NO HITS (koniec listy).");
        if (CzasStartu >= 0 && CzasKontaktu < 0 && Koncowy) l.Add("Okrętu nie znaleziono: radar SEARCH, strojenie ok. 30%, zakres 50 Mm; wyżej = dalej widać (horyzont).");
        if (Wykrycie == "wzrok") l.Add("Radar nie wykrył okrętu: SEARCH, strojenie ok. 30%, zakres 50 Mm, nadawanie włączone.");
        if (NawJest && NawSredniKm > 8) l.Add($"Zliczenie drogi odpływało średnio o {NawSredniKm:F0} km: częściej fix (BEACON radaru, namiar radiolatarni), znos z dryfometru.");
        if (MaxGlowicC > Granice.GlowiceStart) l.Add($"Głowice {MaxGlowicC:F0}°C: otworzyć osłony silników, zdjąć moc albo zubożyć mniej (B1).");
        if (l.Count == 0) l.Add(Koncowy ? "Bez uwag. Dobra robota, załoga." : "Lot trwa — pełne omówienie po wodowaniu przy bazie.");
        return l;
    }

    public string Wynik()
    {
        if (Koncowy && Awaryjne) return Uratowani ? Zatonal ? "ZAŁOGA URATOWANA, SAMOLOT UTRACONY" : "ZAŁOGA URATOWANA" : WynikAwaryjny;
        if (SkrzydloUrwane || KadlubRozbity) return "SAMOLOT UTRACONY";
        if (!Koncowy) return CzasKontaktu < 0 ? "LOT TRWA — CELU NIE ZNALEZIONO" : CzasMeldunku < 0 ? "LOT TRWA — KONTAKT NIEZAMELDOWANY" : "LOT TRWA — KONTAKT ZAMELDOWANY";
        return CzasMeldunku >= 0 ? "ZADANIE WYKONANE" : "ZADANIE WYKONANE CZĘŚCIOWO";
    }

    public static string Mm(double s) => s < 0 ? "—" : $"{(int)(s / 60)} min {(int)(s % 60):00} s";
    public static string Godz(double s) { int m = (int)(s / 60) % 1440; return $"{m / 60:00}{m % 60:00}"; }

    // ---------------- sieć ----------------
    public byte[] Pakuj()
    {
        var ms = new MemoryStream(); var w = new BinaryWriter(ms);
        w.Write(Wersja); w.Write(Koncowy); w.Write(Etap); w.Write(Ziarno);
        foreach (var v in new[] { SektorNam, SektorOdlKm, Zegar, CzasMisji, CzasStartu, CzasKontaktu, CzasMeldunku, CzasWodowania,
                     OdlWykryciaKm, WysWykryciaFt, ZasiegRadaruKm, PaliwoZuzyteGal, PaliwoZostaloGal, ZrzuconoGal, OdlBazyKm,
                     MaxNz, MinNz, MaxIasKt, MaxGlowicC, PrzyzVyFpm, PrzyzIasKt, PrzyzPochDeg, PrzyzPrzeDeg, PrzyzG, PrzyzOdlBazyKm, PogiecieCm, WodaT })
            w.Write((float)v);
        w.Write(Wykrycie); w.Write(Przyziemienie); w.Write(Odbicia); w.Write(SkrzydloUrwane); w.Write(PlywakUrwany); w.Write(KadlubRozbity); w.Write(OgonUrwany); w.Write(SilnikUrwany); w.Write(SilnikiZniszczone);
        w.Write(Depesze); w.Write(LampyZuzyte); w.Write(RadarSlaby);
        w.Write((int)Atak); w.Write(WynikZameldowany); foreach (int n in new[] { BombyZrzucone, BombyTrafione, BombyBliskie, TorpedyZrzucone, TorpedyTrafione }) w.Write(n);
        w.Write(Awarie.Count);
        foreach (var a in Awarie) { w.Write(a.A); w.Write((float)a.Od); w.Write((float)a.Usunieta); w.Write((float)a.Opanowana); w.Write(a.Skutek); }
        w.Write(Zaloga.Count);
        foreach (var (st, n, stan) in Zaloga) { w.Write(st); w.Write(n); w.Write((byte)stan); }
        w.Write(Awaryjne); w.Write(Zatonal); w.Write(WynikAwaryjny);
        w.Write(NawJest); w.Write(NawKto); w.Write(NawSredniKm); w.Write(NawMaxKm); w.Write(NawKoncowyKm); w.Write(NawPrzyKontakcieKm); w.Write(NawFixy);
        return ms.ToArray();
    }

    public static RaportMisji? Rozpakuj(byte[] b)
    {
        try
        {
            var r = new BinaryReader(new MemoryStream(b));
            if (r.ReadInt32() != Wersja) return null;
            var x = new RaportMisji { Koncowy = r.ReadBoolean(), Etap = r.ReadInt32(), Ziarno = r.ReadInt32() };
            double F() => r.ReadSingle();
            x.SektorNam = F(); x.SektorOdlKm = F(); x.Zegar = F(); x.CzasMisji = F(); x.CzasStartu = F(); x.CzasKontaktu = F(); x.CzasMeldunku = F(); x.CzasWodowania = F();
            x.OdlWykryciaKm = F(); x.WysWykryciaFt = F(); x.ZasiegRadaruKm = F(); x.PaliwoZuzyteGal = F(); x.PaliwoZostaloGal = F(); x.ZrzuconoGal = F(); x.OdlBazyKm = F();
            x.MaxNz = F(); x.MinNz = F(); x.MaxIasKt = F(); x.MaxGlowicC = F(); x.PrzyzVyFpm = F(); x.PrzyzIasKt = F(); x.PrzyzPochDeg = F(); x.PrzyzPrzeDeg = F();
            x.PrzyzG = F(); x.PrzyzOdlBazyKm = F(); x.PogiecieCm = F(); x.WodaT = F();
            x.Wykrycie = r.ReadString(); x.Przyziemienie = r.ReadBoolean(); x.Odbicia = r.ReadInt32(); x.SkrzydloUrwane = r.ReadBoolean(); x.PlywakUrwany = r.ReadBoolean(); x.KadlubRozbity = r.ReadBoolean(); x.OgonUrwany = r.ReadBoolean(); x.SilnikUrwany = r.ReadBoolean(); x.SilnikiZniszczone = r.ReadInt32();
            x.Depesze = r.ReadInt32(); x.LampyZuzyte = r.ReadInt32(); x.RadarSlaby = r.ReadBoolean();
            x.Atak = (StanAtaku)r.ReadInt32(); x.WynikZameldowany = r.ReadBoolean();
            x.BombyZrzucone = r.ReadInt32(); x.BombyTrafione = r.ReadInt32(); x.BombyBliskie = r.ReadInt32(); x.TorpedyZrzucone = r.ReadInt32(); x.TorpedyTrafione = r.ReadInt32();
            int n = r.ReadInt32();
            for (int i = 0; i < n && i < 64; i++) x.Awarie.Add((r.ReadInt32(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadString()));
            n = r.ReadInt32();
            for (int i = 0; i < n && i < 16; i++) x.Zaloga.Add((r.ReadString(), r.ReadString(), r.ReadByte()));
            x.Awaryjne = r.ReadBoolean(); x.Zatonal = r.ReadBoolean(); x.WynikAwaryjny = r.ReadString();
            x.NawJest = r.ReadBoolean(); x.NawKto = r.ReadString(); x.NawSredniKm = r.ReadSingle(); x.NawMaxKm = r.ReadSingle(); x.NawKoncowyKm = r.ReadSingle();
            x.NawPrzyKontakcieKm = r.ReadSingle(); x.NawFixy = r.ReadInt32();
            return x;
        }
        catch (Exception) { return null; }
    }
}
