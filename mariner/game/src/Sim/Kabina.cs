// Stan kabiny pilotów: położenia wszystkich przełączników, dźwigni, pokręteł i kół trymerów (bez Godota).
// Jeden wspólny stan na samolot, liczony u hosta: kliknięcie gracza (stojącego albo siedzącego) idzie do hosta,
// host zmienia wartość i rozsyła cały stan. Fizyka (Systemy.cs) czyta stąd dźwignie silników, klapy i trymery.
// Opisy i źródła: docs/KOKPIT_GRA.md; pozycje i osie ruchu z modelu panelu v1.1 (pivots.csv), w grze v1.2 (25 cm do przodu).
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public enum RodzajEl
{
    Przelacznik,   // stany dyskretne 0..N−1 (LPM w górę / następny, PPM w dół / poprzedni)
    Ciagly,        // wartość Min..Max (kółko myszy albo przeciąganie z wciśniętym LPM)
    Chwilowy,      // 1 tylko póki trzymasz LPM (test lampek, klucz sygnałowy)
}

public class DefEl
{
    public string Id = "";
    public string Nazwa = "";          // po polsku, do podpowiedzi nad celownikiem
    public RodzajEl Rodzaj;
    public string[] Stany = Array.Empty<string>();
    public float Min, Max = 1, Domyslna;
    public string Jednostka = "";      // dla ciągłych: format podpowiedzi
    public Func<float, string>? Opis;  // dla ciągłych: tekst wartości
    public bool Nieaktywny;            // tylko się przełącza (i pobiera prąd), bez działania w świecie — na razie
    public string Oslona = "";         // id osłony, która musi być podniesiona (feather, zrzut torped, flary)
    public int Sprezyna = -1;          // stan, z którego sprężyna wraca po puszczeniu przycisku myszy (np. MANUAL przełącznika zbiornika)
    public int SprezynaDo = -1;        // …do tego stanu
    public string Stanowisko = "pilot"; // pilot / mechanik / … (do opisu i testów)
    public int N => Stany.Length;
}

public static partial class Kabina
{
    public static readonly List<DefEl> Def = new();
    static readonly Dictionary<string, int> indeks = new();

    static void P(string id, string nazwa, float dom, params string[] stany) => Dodaj(new DefEl { Id = id, Nazwa = nazwa, Rodzaj = RodzajEl.Przelacznik, Stany = stany, Domyslna = dom, Max = stany.Length - 1 });
    static void C(string id, string nazwa, float min, float max, float dom, Func<float, string> opis) => Dodaj(new DefEl { Id = id, Nazwa = nazwa, Rodzaj = RodzajEl.Ciagly, Min = min, Max = max, Domyslna = dom, Opis = opis });
    static void M(string id, string nazwa) => Dodaj(new DefEl { Id = id, Nazwa = nazwa, Rodzaj = RodzajEl.Chwilowy, Stany = new[] { "puszczony", "wciśnięty" } });
    static void Dodaj(DefEl d) { indeks[d.Id] = Def.Count; Def.Add(d); }

    public static int I(string id) => indeks.TryGetValue(id, out var i) ? i : throw new KeyNotFoundException("Kabina: brak elementu " + id);
    public static bool Jest(string id) => indeks.ContainsKey(id);
    public static int Ile => Def.Count;

    static string Proc(float v) => $"{v * 100:F0}%";
    static string WlWyl(float v) => v > 0.01f ? $"wł., {v * 100:F0}%" : "WYŁ.";

    static Kabina()
    {
        // ---- pulpit środkowy (AN rys. 16) ----
        P("ZAP_L", "Zapłon silnika L (pulpit 1)", 3, "OFF", "L (iskrownik lewy)", "R (iskrownik prawy)", "BOTH");
        P("ZAP_P", "Zapłon silnika P (pulpit 1)", 3, "OFF", "L (iskrownik lewy)", "R (iskrownik prawy)", "BOTH");
        P("ZAP_GL", "Gałka PULL OFF — wyłącza zapłon obu silników (pulpit 1)", 0, "wciśnięta (zapłon działa)", "WYCIĄGNIĘTA — zapłon odcięty");
        P("ATA_KANAL", "Nadajnik ATA — kanał (pulpit 2)", 0, "kanał 1", "kanał 2", "kanał 3", "kanał 4");
        C("ATA_GLOS", "Nadajnik ATA — głośność (pulpit 2)", 0, 1, 0.5f, Proc);
        P("FILTR", "Filtr pasma radia (pulpit 23)", 0, "VOICE", "BOTH", "RANGE");
        M("TEST_PALIWA", "Test lampek poziomu paliwa (pulpit 24)");
        string[] rozp = { "biała", "czerwona", "zielona", "bursztynowa" };
        for (int i = 0; i < 4; i++) P($"ROZP_{i + 1}", $"Światło rozpoznawcze {rozp[i]} (pulpit 4)", 1, "STEADY", "OFF", "KEY");
        P("WYCIER_L", "Wycieraczka lewa (pulpit 5)", 0, "OFF", "ON");
        P("WYCIER_P", "Wycieraczka prawa (pulpit 5)", 0, "OFF", "ON");
        M("KLUCZ_SYG", "Klucz sygnałowy świateł rozpoznawczych (pulpit 16)");
        P("RADIO_ZAS", "Zasilanie radia pilota (pulpit 6)", 1, "OFF", "ON");
        string[] tryby = { "DEC RPM (zwiększ skok)", "STAŁY SKOK (ręcznie)", "AUTOMAT (regulator)", "INC RPM (zmniejsz skok)" };
        P("SMIG_TRYB_L", "Przełącznik śmigła L (pulpit 7)", 2, tryby);
        P("SMIG_BEZP_L", "Bezpiecznik termiczny śmigła L (pulpit 8) — wciśnij, żeby skasować", 1, "WYSKOCZYŁ (pasek biało-czerwony)", "w normie");
        P("CHOR_OSL_L", "Klapka osłony chorągiewkowania L", 0, "zamknięta", "podniesiona");
        P("CHOR_L", "Chorągiewkowanie śmigła L (pulpit 17)", 0, "NORMAL", "FEATHER");
        P("AP_BLOKADA", "Blokada autopilota (pulpit 20)", 0, "OFF", "ON (sprzęgło autopilota)");
        C("PRZELICZNIK", "Przelicznik torpedowy — wyłącznik i jasność (pulpit 19)", 0, 1, 0, WlWyl);
        for (int i = 1; i <= 2; i++)
        {
            P($"FLARY_OSL_{i}", $"Osłona zrzutu flary {i}", 0, "zamknięta", "podniesiona");
            P($"FLARY_{i}", $"Zrzut flary {i} (pulpit 22)", 0, "SAFE", "ZRZUT");
        }
        string[] b25 = { "silnik klap", "pompa paliwa w skrzydle L", "pompa paliwa w skrzydle P", "przyrządy elektryczne (zakrętomierze, temp., wys. radiowy, kompasy zdalne)" };
        for (int i = 0; i < 4; i++) P($"BEZP25_{i + 1}", $"Wyłącznik automatyczny: {b25[i]} (pulpit 25)", 1, "WYSUNIĘTY / wył.", "wciśnięty / wł.");
        P("CHOR_OSL_P", "Klapka osłony chorągiewkowania P", 0, "zamknięta", "podniesiona");
        P("CHOR_P", "Chorągiewkowanie śmigła P (pulpit 21)", 0, "NORMAL", "FEATHER");
        P("KLAPY", "Klapy (pulpit 26)", 1, "UP", "OFF", "DOWN");
        P("SMIG_TRYB_P", "Przełącznik śmigła P (pulpit 27)", 2, tryby);
        P("SMIG_BEZP_P", "Bezpiecznik termiczny śmigła P (pulpit 28) — wciśnij, żeby skasować", 1, "WYSKOCZYŁ (pasek biało-czerwony)", "w normie");
        string[] sw = { "reflektor lądowania L", "reflektor lądowania P", "światła sekcji", "światła formacji", "pozycyjne skrzydeł", "pozycyjne ogona",
                        "kotwiczne", "dziobowe", "kołowania", "sygnalizacyjne", "cumownicze — reflektor na dziobie w dół i do przodu (przypuszczalnie; w samolocie zapasowy, niepodłączony)" };
        for (int i = 0; i < sw.Length; i++) P($"SWIATLA_{i + 1}", $"Światła zewnętrzne: {sw[i]} (pulpit 18)", 0, "OFF", "ON");
        C("PODSW_DOL", "Podświetlenie dolnej tablicy (pulpit 9)", 0, 1, 0, WlWyl);
        C("PODSW_GORA", "Podświetlenie górnej tablicy (pulpit 30)", 0, 1, 0, WlWyl);
        P("PDI", "Wskaźnik kierunku od bombardiera P.D.I. — zasilanie (pulpit 34)", 0, "OFF", "ON");
        P("CELOWNIK", "Celownik bombowy bombardiera — zasilanie (pulpit 35)", 0, "OFF", "ON");
        C("UV_L", "Lampa UV pilota (pulpit 11)", 0, 1, 0, WlWyl);
        C("UV_P", "Lampa UV drugiego pilota (pulpit 31)", 0, 1, 0, WlWyl);
        P("GNIAZDO", "Gniazda użytkowe — kombinezony grzewcze pilotów (pulpit 10)", 0, "OFF", "ON");
        string[] b12 = { "oświetlenie kabiny", "interkom", "radar ASG", "nadajniki radiowe", "ogrzewanie szyb", "autopilot", "grzanie rurki Pitota" };
        for (int i = 0; i < 7; i++) P($"BEZP12_{i + 1}", $"Wyłącznik automatyczny: {b12[i]} (pulpit 12)", 1, "OFF", "ON");
        P("AP", "Wyłącznik autopilota (pulpit 29)", 0, "OFF", "ON");
        P("KAMERA", "Kamera torpedowa (pulpit 33)", 0, "OFF", "ON");
        P("KLUCZ_TORP", "Gniazdo klucza odpalania torpedy (pulpit 13)", 0, "pusto", "klucz włożony");
        P("KLUCZ_BOMB", "Gniazdo klucza odpalania bomb (pulpit 32)", 0, "pusto", "klucz włożony");
        for (int i = 1; i <= 2; i++)
        {
            P($"TORP_OSL_{i}", $"Osłona zrzutu torpedy {(i == 1 ? "L" : "P")}", 0, "zamknięta", "podniesiona");
            P($"TORP_{i}", $"Zrzut torpedy {(i == 1 ? "L" : "P")} (pulpit 14)", 0, "SAFE", "ZRZUT");
        }
        C("ICS_1", "Interkom: głośność 1. pilota (pulpit 15)", 0, 1, 0.6f, Proc);
        C("ICS_2", "Interkom: głośność 2. pilota (pulpit 15)", 0, 1, 0.6f, Proc);
        M("ICS_PULL", "Interkom: rączka PULL — nadawanie (pulpit 15)");
        M("ICS_PRZYCISK", "Interkom: przycisk wywołania (pulpit 15)");
        // ---- koła trymerów (AN rys. 14) ----
        C("TRYM_W", "Trymer steru wysokości (koło przy pilocie)", -1, 1, 0, v => v > 0.01f ? $"nos w górę {v * 100:F0}%" : v < -0.01f ? $"nos w dół {-v * 100:F0}%" : "neutralnie");
        C("TRYM_L", "Trymer lotek (koło przy pilocie)", -1, 1, (float)Samolot.TrymLotPrzelot, v => v > 0.01f ? $"w prawo {v * 100:F0}%" : v < -0.01f ? $"w lewo {-v * 100:F0}%" : "neutralnie");
        C("TRYM_K", "Trymer steru kierunku (koło przy 2. pilocie)", -1, 1, 0, v => v > 0.01f ? $"w prawo {v * 100:F0}%" : v < -0.01f ? $"w lewo {-v * 100:F0}%" : "neutralnie");
        // ---- kwadrant sufitowy (AN rys. 22) ----
        C("PRZEP_L", "Przepustnica L (kwadrant)", 0, 1, 0.05f, v => v < 0.03f ? "IDLE" : Proc(v));
        C("PRZEP_P", "Przepustnica P (kwadrant)", 0, 1, 0.05f, v => v < 0.03f ? "IDLE" : Proc(v));
        C("OBR_L", "Regulator obrotów śmigła L (kwadrant)", 0, 1, 1, v => $"{1200 + 1600 * v:F0} obr/min");
        C("OBR_P", "Regulator obrotów śmigła P (kwadrant)", 0, 1, 1, v => $"{1200 + 1600 * v:F0} obr/min");
        C("TARCIE", "Gałka tarcia dźwigni (kwadrant)", 0, 1, 0.3f, Proc);
        P("TARCIE_ZW", "Sprzęgło zwalniania tarcia (kwadrant)", 0, "tarcie działa", "tarcie zwolnione");
        for (int i = 1; i <= 2; i++)
        {
            C($"ARA{i}_STROJ", $"Odbiornik ARA {i} — strojenie (kwadrant)", 0, 1, 0.3f, v => $"{190 + 360 * v:F0} kHz");
            C($"ARA{i}_A", $"Odbiornik ARA {i} — głośność", 0, 1, 0.5f, Proc);
            P($"ARA{i}_B", $"Odbiornik ARA {i} — tryb", 1, "CW", "MCW", "VOICE");
        }
        // ---- tablica przyrządów (AN rys. 15): pokrętła ----
        C("ZEGAR", "Zegar — nastawa (tablica 5)", 0, 1, 0, v => "obróć, żeby przestawić");
        C("KURS_AP", "Żyrokompas — indeks kursu autopilota (tablica 6)", 0, 359.9f, 70, v => $"kurs {v:000}°");
        C("BARO_L", "Wysokościomierz pilota — nastawa ciśnienia (tablica 19)", 28.5f, 31.0f, 29.92f, v => $"{v:F2} inHg");
        C("BARO_P", "Wysokościomierz 2. pilota — nastawa ciśnienia (tablica 13)", 28.5f, 31.0f, 29.92f, v => $"{v:F2} inHg");
        C("RA_PROG", "Próg wysokościomierza radiowego (tablica 20)", 0, 500, 50, v => $"{v:F0} ft");
        P("RA_ZAKRES", "Zakres wysokościomierza radiowego (tablica 4)", 0, "0–400 ft", "0–4000 ft");
        P("AP_KLATKA_K", "Blokada żyroskopu kursu autopilota (tablica 26)", 0, "CAGED (zablokowany)", "UNCAGED");
        P("AP_KLATKA_H", "Blokada horyzontu autopilota (tablica 29)", 0, "CAGED (zablokowany)", "UNCAGED");
        string[] zaw = { "lotek", "steru wysokości", "steru kierunku" };
        for (int i = 0; i < 3; i++) C($"AP_ZAWOR_{i + 1}", $"Zawór prędkości serwa {zaw[i]} (tablica 27)", 0, 3, 0, v => v < 0.1f ? "zamknięty" : $"otwarty {v:F1} obrotu");
        P("DRZWI_BOMB", "Ręczny przełącznik drzwi komór bombowych (tablica 22)", 0, "DOORS", "EMERGENCY");
        P("ZRZUT_AWAR", "Ręczny awaryjny zrzut (tablica 24)", 0, "wsunięty", "WYCIĄGNIĘTY");
        // ---- panele boczne (AN rys. 18/19) ----
        foreach (var (s, n) in new[] { ("L", "lewy"), ("P", "prawy") })
        {
            P($"REFL_{s}", $"Reflektorek {n} — wyłącznik", 0, "OFF", "ON");
            C($"REFL_{s}_AZ", $"Reflektorek {n} — obrót", -60, 60, 0, v => $"{v:F0}°");
            C($"REFL_{s}_EL", $"Reflektorek {n} — pochylenie", -20, 70, 0, v => $"{v:F0}°");
            C($"STACJA_{s}", $"Stanowisko interkomu {n} — głośność", 0, 1, 0.5f, Proc);
            P($"TECZKA_{s}", s == "L" ? "Teczka z dokumentami (lewa ściana)" : "Teczka na mapy (prawa ściana)", 0, "zamknięta", "otwarta");
        }
        for (int i = 1; i <= 3; i++)
        {
            P($"IFF_OSL_{i}", $"IFF — osłona przełącznika {i}", 0, "zamknięta", "podniesiona");
            P($"IFF_{i}", $"IFF — przełącznik {i} ({(i == 3 ? "DESTRUCT" : i == 1 ? "zasilanie" : "nadawanie")})", 0, "OFF", "ON");
        }
        P("IFF_TRYB", "IFF — tryb", 0, "1", "2", "3", "4");
        M("PODKLADKA_L", "Podkładka z checklistą (lewa burta, pilot) — klik: kolejna strona, po ostatniej chowa (jak kropka)");
        M("PODKLADKA_P", "Podkładka z checklistą (prawa burta, drugi pilot) — klik: kolejna strona, po ostatniej chowa (jak kropka)");

        Def[I("CHOR_L")].Oslona = "CHOR_OSL_L"; Def[I("CHOR_P")].Oslona = "CHOR_OSL_P";
        for (int i = 1; i <= 2; i++) { Def[I($"FLARY_{i}")].Oslona = $"FLARY_OSL_{i}"; Def[I($"TORP_{i}")].Oslona = $"TORP_OSL_{i}"; }
        for (int i = 1; i <= 3; i++) Def[I($"IFF_{i}")].Oslona = $"IFF_OSL_{i}";

        // bez działania w świecie (decyzja użytkownika 2026-12-10: na razie zostawić, oznaczyć na tabliczce)
        string[] nieaktywne = { "ATA_", "FILTR", "RADIO_ZAS", "ROZP_", "KLUCZ_", "WYCIER_", "SWIATLA_", "ARA", "IFF", "TORP",
            "DRZWI_BOMB", "ZRZUT_AWAR", "KAMERA", "ICS", "PRZELICZNIK", "CELOWNIK", "PDI", "GNIAZDO", "TARCIE", "STACJA_",
            "BEZP12_1", "BEZP12_2", "BEZP12_4", "BEZP12_5", "BEZP12_7" };
        foreach (var d in Def) d.Nieaktywny = Array.Exists(nieaktywne, n => d.Id.StartsWith(n, StringComparison.Ordinal));
        // 2026-12-19: działają już (SystemyUzbrojenie.cs, Gra/SwiatlaZewnetrzne.cs, Gra/DzwiekAra.cs, tarcie kwadrantu)
        // 2026-12-19 (SystemyPulpit.cs): ATA, interkom, IFF, wycieraczki, celownik i P.D.I., gniazda, BEZP12 1/2/4/5/7
        string[] dzialaja = { "FILTR", "RADIO_ZAS", "ROZP_", "KLUCZ_SYG", "KLUCZ_TORP", "KLUCZ_BOMB", "ARA", "TORP", "DRZWI_BOMB", "ZRZUT_AWAR",
            "KAMERA", "PRZELICZNIK", "TARCIE", "ATA_", "ICS", "STACJA_", "IFF", "WYCIER_", "CELOWNIK", "PDI", "GNIAZDO", "BEZP12_" };
        foreach (var d in Def)
            if (Array.Exists(dzialaja, n => d.Id.StartsWith(n, StringComparison.Ordinal)) || d.Id.StartsWith("SWIATLA_", StringComparison.Ordinal))
                d.Nieaktywny = false;

        // stanowisko mechanika pokładowego (KabinaMechanik.cs) — po pętli wyżej, bo ma własne oznaczenia „nieaktywny”
        DodajMechanika();
        DodajRadio();
        DodajNawigatora();
        DodajRadar();
        DodajAwarie();
        DodajWlazy();
        DodajLampki();    // KabinaLampki.cs — na końcu, żeby nie przesuwać indeksów starszych elementów
        DodajBombardiera();   // KabinaBombardier.cs
        DodajPilotow();   // KabinaPiloci.cs
        ZbudujObwody();   // KabinaObwody.cs — po wszystkich stanowiskach
    }

    /// <summary>Tekst stanu do podpowiedzi.</summary>
    public static string Tekst(int i, float v)
    {
        var d = Def[i];
        if (d.Rodzaj == RodzajEl.Ciagly) return d.Opis?.Invoke(v) ?? $"{v:F2}";
        int k = Math.Clamp((int)Math.Round(v), 0, d.N - 1);
        return d.Stany[k];
    }
}

/// <summary>Wartości wszystkich elementów kabiny (wspólne dla obu pilotów).</summary>
public class StanKabiny
{
    public readonly float[] W = new float[Kabina.Ile];
    public int Wersja;   // rośnie przy każdej zmianie (host rozsyła stan, gdy się zmieni)

    public StanKabiny() { Domyslne(); }

    public void Domyslne()
    {
        for (int i = 0; i < W.Length; i++) W[i] = Kabina.Def[i].Domyslna;
        Wersja++;
    }

    public float this[string id] => W[Kabina.I(id)];
    public float Wart(int i) => W[i];
    public int Poz(int i) => (int)Math.Round(W[i]);
    /// <summary>Włączony i zasilony: przełącznik za wyłącznikiem obwodu (28-22) działa tylko przy włączonym obwodzie.</summary>
    public bool Wl(int i) => W[i] > 0.5f && (i >= Kabina.ObwodElementu.Length || Kabina.ObwodElementu[i] < 0 || W[Kabina.ObwodElementu[i]] > 0.5f);

    /// <summary>Ustaw z ograniczeniem do zakresu; zwraca true, jeśli coś się zmieniło.</summary>
    public bool Ustaw(int i, float v)
    {
        if (!UstawBezSladu(i, v)) return false;
        Slad?.Add(i);
        return true;
    }

    /// <summary>Gdy podana, trafiają tu elementy zmienione przez Ustaw: tak host wie, czym ruszył bot (dłonie załogi, Gra/Rece.cs).</summary>
    public List<int>? Slad;

    bool UstawBezSladu(int i, float v)
    {
        var d = Kabina.Def[i];
        if (d.Id == "KURS_AP") v = ((v % 360) + 360) % 360;
        v = d.Rodzaj == RodzajEl.Ciagly ? Math.Clamp(v, d.Min, d.Max) : Math.Clamp(MathF.Round(v), 0, d.N - 1);
        if (Math.Abs(W[i] - v) < 1e-5f) return false;
        // przełącznik pod osłoną: najpierw podnieś klapkę
        if (d.Oslona != "" && W[Kabina.I(d.Oslona)] < 0.5f && v > W[i]) return false;
        // zamknięcie osłony sprowadza przełącznik do zera (jak w samolocie: klapka dociska dźwigienkę)
        W[i] = v;
        foreach (var e in Kabina.Def)
            if (e.Oslona == d.Id && v < 0.5f) W[Kabina.I(e.Id)] = 0;
        Wersja++;
        return true;
    }

    public byte[] Pakuj()
    {
        var b = new byte[W.Length * 4];
        Buffer.BlockCopy(W, 0, b, 0, b.Length);
        return b;
    }

    public void Rozpakuj(byte[] b)
    {
        if (b.Length != W.Length * 4) return;
        Buffer.BlockCopy(b, 0, W, 0, b.Length);
        Wersja++;
    }
}
