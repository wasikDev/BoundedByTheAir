// Katalog depesz radiooperatora (po angielsku, styl łączności US Navy 1944, uproszczony) i odpowiedzi bazy NBZ.
// Samolot: VP2, baza: NBZ, kanał 2 (4235 kHz). Depeszę można nadać ręcznie kluczem (Spacja / LPM na kluczu)
// albo wybrać z listy (PgUp/PgDn) i nadać kluczem automatycznym (Enter). Baza rozpoznaje depeszę po słowach
// kluczowych albo podobieństwie tekstu i odpowiada jednym z kilku wariantów; nierozpoznaną prosi o powtórzenie.
// Sygnały wywoławcze, treści i kody (Q, Z) są założeniem gry, nie kopią prawdziwych tablic kodowych.
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public enum RodzajDepeszy { Kontakt, Pozycja, Pogoda, Paliwo, Awaria, Powrot, Rutyna, Pytanie, Ratunek, Wynik }

public class Depesza
{
    public string Tresc = "";            // treść bez nagłówka (to, co rozpoznaje baza)
    public string[] Klucze = Array.Empty<string>();   // wszystkie słowa muszą się pojawić (ręczne nadawanie, skróty)
    public RodzajDepeszy Rodzaj;
    public int[] Odpowiedzi = Array.Empty<int>();     // indeksy w RadioDepesze.Odpowiedzi
    public string Pelna => $"{RadioDepesze.Baza} DE {RadioDepesze.Samolot} {Tresc} K";   // to nadaje klucz automatyczny
    public string Opis = "";             // znaczenie po polsku (panel radia, docs/DEPESZE.md)
}

public static class RadioDepesze
{
    public const string Baza = "NBZ", Samolot = "VP2";
    public static readonly List<string> Odpowiedzi = new();
    public static readonly List<Depesza> Lista = new();
    /// <summary>Odpowiedzi na depeszę nierozpoznaną (baza prosi o powtórzenie).</summary>
    public static int[] Nierozpoznana = Array.Empty<int>();

    // Prawdziwe dane w odpowiedziach: host liczy je w chwili odpowiedzi (Systemy.DaneOdpowiedzi) i wysyła w telemetrii,
    // więc każdy gracz składa ten sam tekst. Kolejność parametrów:
    public const int PQte = 0, PNm = 1, PWDir = 2, PWKt = 3, PMorze = 4, PCzas = 5, PEta = 6, PEtaR = 7, IleParam = 8;

    /// <summary>Pełny tekst odpowiedzi bazy (z nagłówkiem), jak leci w eterze, z wstawionymi danymi.</summary>
    public static string TekstOdpowiedzi(int i, float[]? p = null) =>
        i >= 0 && i < Odpowiedzi.Count ? $"{Samolot} DE {Baza} {Wypelnij(Odpowiedzi[i], p)} K" : "";

    static string Trzy(double v) => ((int)Math.Round(((v % 360) + 360) % 360) % 360).ToString("000");
    static string Godz(double min) { int m = ((int)Math.Round(min) % 1440 + 1440) % 1440; return $"{m / 60:00}{m % 60:00}"; }

    /// <summary>Wstawia dane: {QTE} namiar samolotu od bazy, {QDM} kurs do bazy, {NM} mile morskie, {WIND} wiatr 070/12,
    /// {WDIR} {WKT}, {SEA} stan morza, {WX} pogoda, {VIS} widzialność [Mm], {CZAS} godzina, {ETA} przylot do bazy, {ETAR} przylot ratunku (Dumbo, 150 kt).</summary>
    public static string Wypelnij(string t, float[]? p)
    {
        if (t.IndexOf('{') < 0) return t;
        p ??= new float[IleParam];
        return t.Replace("{QTE}", Trzy(p[PQte])).Replace("{QDM}", Trzy(p[PQte] + 180))
                .Replace("{NM}", Math.Max(1, (int)Math.Round(p[PNm])).ToString())
                .Replace("{WIND}", $"{Trzy(p[PWDir])}/{(int)Math.Round(p[PWKt])}").Replace("{WDIR}", Trzy(p[PWDir]))
                .Replace("{WKT}", ((int)Math.Round(p[PWKt])).ToString()).Replace("{SEA}", ((int)Math.Round(p[PMorze])).ToString())
                .Replace("{WX}", WxBazy[(int)Pogoda.Rodzaj]).Replace("{VIS}", Math.Max(1, (int)Math.Round(Pogoda.Widzialnosc / 1852)).ToString())
                .Replace("{CZAS}", Godz(p[PCzas])).Replace("{ETA}", Godz(p[PEta])).Replace("{ETAR}", Godz(p[PEtaR]));
    }

    /// <summary>Pogoda przy bazie w skrócie depeszy (układ z Pogoda.cs — host i klienci mają ten sam).</summary>
    static readonly string[] WxBazy = { "FAIR SCATTERED CUMULUS", "BROKEN CLOUDS SHOWERS", "SCATTERED SQUALLS", "THUNDERSTORMS LOW CEILING" };

    /// <summary>Stan morza (skala Douglasa) z wysokości fali znacznej: Hs ≈ 0,9 m × Ocean.Stan.</summary>
    public static int StanMorza(double hs) => hs < 0.1 ? 1 : hs < 0.5 ? 2 : hs < 1.25 ? 3 : hs < 2.5 ? 4 : hs < 4 ? 5 : 6;

    static void D(RodzajDepeszy r, string tresc, string klucze, params string[] odp)
    {
        var o = new int[odp.Length];
        for (int i = 0; i < odp.Length; i++) { o[i] = Odpowiedzi.Count; Odpowiedzi.Add(odp[i]); }
        Lista.Add(new Depesza { Rodzaj = r, Tresc = tresc, Klucze = klucze.Split(' ', StringSplitOptions.RemoveEmptyEntries), Odpowiedzi = o });
    }

    static RadioDepesze()
    {
        // ---- kontakt z nieprzyjacielem (to zalicza meldunek w misji) ----
        D(RodzajDepeszy.Kontakt, "CONTACT ENEMY SHIP", "CONTACT SHIP",
            "R CONTACT ROGER TRACK AND REPORT", "R CONTACT RCVD DF BEARING {QTE} RANGE {NM} MILES SHADOW TARGET", "R GOOD WORK MAINTAIN CONTACT", "R CONTACT LOGGED YOUR POSIT {QTE} {NM} MILES STRIKE GROUP ALERTED");
        D(RodzajDepeszy.Kontakt, "ENEMY SHIP SIGHTED BY RADAR", "ENEMY RADAR",
            "R RADAR CONTACT RCVD GIVE COURSE SPEED", "R ROGER RADAR CONTACT DF BEARING {QTE}", "R RCVD STAND BY FOR ORDERS");
        D(RodzajDepeszy.Kontakt, "ENEMY SHIP SIGHTED VISUAL", "SIGHTED VISUAL",
            "R VISUAL CONTACT RCVD WHAT TYPE", "R ROGER SIGHTING REPORT TYPE AND COURSE", "R RCVD ATTACK WHEN ORDERED");
        D(RodzajDepeszy.Kontakt, "ONE DESTROYER COURSE NORTH SPEED 15", "DESTROYER",
            "R ONE DD NORTH 15 KNOTS RCVD", "R DESTROYER ROGER TRACK HIM", "R DD RCVD AVOID HIS GUNS");
        D(RodzajDepeszy.Kontakt, "ONE TRANSPORT COURSE SOUTH SPEED 8", "TRANSPORT",
            "R TRANSPORT RCVD STRIKE WILL FOLLOW", "R ROGER AK SOUTH 8 KNOTS", "R RCVD STAY WITH TARGET");
        D(RodzajDepeszy.Kontakt, "SUBMARINE ON SURFACE", "SUBMARINE",
            "R SUB RCVD ATTACK IF ABLE", "R ROGER SUBMARINE MARK POSITION", "R SUB REPORT RCVD DD DISPATCHED");
        D(RodzajDepeszy.Kontakt, "CONVOY 4 SHIPS COURSE WEST", "CONVOY",
            "R CONVOY RCVD SHADOW AND REPORT EVERY 30 MIN", "R ROGER CONVOY WEST", "R RCVD COUNT ESCORTS");
        D(RodzajDepeszy.Pozycja, "TARGET LOST", "TARGET LOST",
            "R SEARCH AGAIN EXPANDING SQUARE", "R ROGER RESUME SEARCH", "R TOO BAD KEEP LOOKING");
        D(RodzajDepeszy.Awaria, "ENEMY AIRCRAFT IN SIGHT", "AIRCRAFT",
            "R TAKE COVER IN CLOUDS", "R ROGER EVADE AND REPORT", "R RCVD GOOD LUCK");
        D(RodzajDepeszy.Awaria, "UNDER ATTACK BY FIGHTERS", "ATTACK FIGHTERS",
            "R RCVD BREAK OFF AND RETURN", "R ROGER GET DOWN ON THE DECK", "R HANG ON HELP IS FAR");
        // ---- pozycja i nawigacja ----
        D(RodzajDepeszy.Pozycja, "POSITION REPORT ALL WELL", "POSITION WELL",
            "R POSITION RCVD DF BEARING {QTE}", "R ROGER ALL WELL YOU ARE {NM} MILES OUT", "R RCVD CARRY ON");
        D(RodzajDepeszy.Pozycja, "ON STATION IN SECTOR", "STATION",
            "R ON STATION RCVD BEGIN SEARCH", "R ROGER {NM} MILES FROM BASE GOOD HUNTING", "R RCVD REPORT EVERY HOUR");
        D(RodzajDepeszy.Pozycja, "LEAVING SECTOR", "LEAVING",
            "R LEAVING SECTOR RCVD STEER {QDM} FOR BASE", "R ROGER RETURN TO BASE", "R RCVD WHY");
        D(RodzajDepeszy.Pozycja, "REQUEST BEARING QTE?", "QTE",
            "R QTE {QTE}", "R YOUR TRUE BEARING FROM NBZ {QTE}", "R QTE {QTE} CLASS B");
        D(RodzajDepeszy.Pozycja, "QTH? REQUEST POSITION FIX", "FIX",
            "R YOUR POSIT {QTE} DEG {NM} MILES FROM NBZ", "R DF FIX BEARING {QTE} RANGE {NM} MILES", "R QTH {QTE} {NM} MILES FROM BASE");
        D(RodzajDepeszy.Pozycja, "LOST REQUEST HOMING", "LOST",
            "R STEER {QDM} FOR NBZ {NM} MILES", "R QDM {QDM} HOME ON BZ 355 KC", "R STEER {QDM} DO NOT PANIC");
        D(RodzajDepeszy.Pozycja, "CROSSING EQUATOR", "EQUATOR",
            "R CONGRATULATIONS SHELLBACKS", "R ROGER NEPTUNE SAYS HELLO", "R RCVD");
        // ---- pogoda ----
        D(RodzajDepeszy.Pogoda, "WEATHER REPORT REQUEST", "WEATHER",
            "R WX {WX} WIND {WIND} SEA {SEA}", "R WIND AT BASE {WDIR} {WKT} KNOTS SEA STATE {SEA}", "R WX {WX} WIND {WIND} SEA {SEA} VIS {VIS} MILES");
        D(RodzajDepeszy.Pogoda, "BAD WEATHER IN SECTOR", "BAD WEATHER",
            "R RCVD USE OWN JUDGMENT", "R ROGER AVOID SQUALLS", "R RCVD RETURN IF NO VIS");
        D(RodzajDepeszy.Pogoda, "SEA HIGH AT BASE?", "SEA",
            "R SEA {SEA} AT BASE WIND {WIND}", "R SEA STATE {SEA} LAND INTO WIND {WDIR}", "R WIND {WKT} KNOTS SEA {SEA}");
        D(RodzajDepeszy.Pogoda, "ICING ABOVE 8000", "ICING",
            "R RCVD DESCEND", "R ROGER STAY LOW", "R RCVD");
        // ---- paliwo i powrót ----
        D(RodzajDepeszy.Paliwo, "FUEL LOW", "FUEL LOW",
            "R RCVD RETURN NOW STEER {QDM}", "R ROGER FUEL LOW BASE {NM} MILES", "R RCVD CRASH BOAT STANDING BY");
        D(RodzajDepeszy.Paliwo, "FUEL STATE 1000 GALLONS", "FUEL GALLONS",
            "R FUEL STATE RCVD", "R ROGER CONTINUE PATROL", "R RCVD");
        D(RodzajDepeszy.Powrot, "RETURNING TO BASE", "RETURNING",
            "R RETURNING RCVD STEER {QDM} {NM} MILES", "R ROGER WELCOME HOME ETA {ETA}", "R RCVD BEACON ON");
        D(RodzajDepeszy.Powrot, "ETA BASE 1 HOUR", "ETA",
            "R ETA RCVD WE ESTIMATE {ETA}", "R ROGER {NM} MILES TO GO", "R RCVD BOAT WILL MEET YOU AT {ETA}");
        D(RodzajDepeszy.Powrot, "REQUEST LANDING INSTRUCTIONS", "LANDING",
            "R LAND INTO WIND {WDIR} WIND {WKT} KNOTS SEA {SEA}", "R LAND HEADING {WDIR} TAXI TO BUOY 4", "R WIND {WIND} SEA {SEA} LANE CLEAR");
        D(RodzajDepeszy.Powrot, "LANDED ALL WELL", "LANDED",
            "R WELL DONE", "R ROGER SECURE AIRCRAFT", "R RCVD SEE YOU AT DEBRIEF");
        // ---- awarie ----
        D(RodzajDepeszy.Awaria, "ENGINE TROUBLE", "ENGINE",
            "R RCVD RETURN IF NEEDED", "R ROGER NURSE YOUR ENGINE", "R RCVD REPORT STATUS");
        D(RodzajDepeszy.Awaria, "ONE ENGINE OUT RETURNING", "ENGINE OUT",
            "R RCVD STEER {QDM} CRASH BOAT ALERTED", "R ROGER GOOD LUCK {NM} MILES TO BASE", "R STAND BY FOR ESCORT");
        D(RodzajDepeszy.Awaria, "FIRE ON BOARD", "FIRE",
            "R RCVD FIGHT FIRE REPORT", "R ROGER PREPARE TO DITCH", "R RCVD RESCUE STANDING BY");
        D(RodzajDepeszy.Awaria, "RADAR OUT", "RADAR OUT",
            "R RCVD CONTINUE VISUAL", "R ROGER USE EYES", "R RCVD");
        D(RodzajDepeszy.Awaria, "HULL LEAKING", "HULL",
            "R RCVD LAND CLOSE TO BASE", "R ROGER BEACH IF NEEDED", "R RCVD PUMPS READY");
        D(RodzajDepeszy.Awaria, "WOUNDED ABOARD", "WOUNDED",
            "R DOCTOR WILL MEET YOU", "R RCVD HURRY HOME", "R ROGER AMBULANCE BOAT READY");
        // ---- rutyna i pytania ----
        D(RodzajDepeszy.Rutyna, "QRV? READY TO COPY", "QRV",
            "R QRV GA", "R GO AHEAD", "R READY");
        D(RodzajDepeszy.Rutyna, "RADIO CHECK", "CHECK",
            "R LOUD AND CLEAR", "R QRK 5", "R WEAK BUT READABLE", "R READ YOU FINE");
        D(RodzajDepeszy.Rutyna, "AIRBORNE", "AIRBORNE",
            "R AIRBORNE RCVD", "R ROGER GOOD HUNTING", "R RCVD");
        D(RodzajDepeszy.Rutyna, "NOTHING SIGHTED", "NOTHING",
            "R RCVD CONTINUE", "R ROGER KEEP LOOKING", "R RCVD");
        D(RodzajDepeszy.Rutyna, "TIME CHECK", "TIME",
            "R TIME {CZAS}", "R TIME NOW {CZAS} LOCAL", "R {CZAS} CHECK YOUR WATCH");
        D(RodzajDepeszy.Pytanie, "ANY ORDERS", "ORDERS",
            "R NO CHANGE", "R CONTINUE PATROL", "R REPORT AT 1600", "R NEGATIVE");
        D(RodzajDepeszy.Pytanie, "WHAT IS FOR DINNER", "DINNER",
            "R SPAM AGAIN", "R BEANS", "R STEAK IF YOU FIND THE SHIP", "R NOT ON THIS CIRCUIT");
        D(RodzajDepeszy.Pytanie, "MAIL ARRIVED?", "MAIL",
            "R MAIL BOAT TOMORROW", "R NO MAIL", "R LETTER FOR YOU");
        D(RodzajDepeszy.Pytanie, "PLEASE REPEAT", "REPEAT",
            "R I SAY AGAIN", "R AGN", "R REPEAT LAST");
        // ---- ratunek ----
        D(RodzajDepeszy.Ratunek, "SOS DITCHING", "SOS",
            "R RESCUE ON WAY TO {QTE} {NM} MILES FROM NBZ", "R ROGER SOS DUMBO LAUNCHED ETA {ETAR}", "R HOLD ON RESCUE ETA {ETAR}");
        D(RodzajDepeszy.Ratunek, "MAYDAY GOING DOWN", "MAYDAY",
            "R RCVD MAYDAY YOUR POSIT {QTE} {NM} MILES", "R RESCUE LAUNCHED ETA {ETAR}", "R GIVE POSITION");
        D(RodzajDepeszy.Ratunek, "SURVIVORS IN WATER", "SURVIVORS",
            "R DROP RAFT AND MARK", "R RCVD RESCUE VESSEL SENT TO {QTE} {NM} MILES", "R CIRCLE AND REPORT");
        // ---- wynik ataku na okręt (kończy zadanie bombardiera, Misja.KrokAtaku) ----
        D(RodzajDepeszy.Wynik, "ENEMY SHIP SUNK", "SUNK",
            "R SHIP SUNK WELL DONE STEER {QDM} FOR BASE", "R SUNK RCVD CONGRATULATIONS ALL HANDS", "R BRAVO RETURN TO BASE {NM} MILES");
        D(RodzajDepeszy.Wynik, "ENEMY SHIP DAMAGED", "DAMAGED",
            "R DAMAGED RCVD RETURN TO BASE STEER {QDM}", "R ROGER GOOD HIT COME HOME", "R DAMAGED ROGER SURFACE FORCE WILL FINISH HIM");
        D(RodzajDepeszy.Wynik, "ATTACK MADE NO HITS", "NO HITS",
            "R NO HITS RCVD RETURN TO BASE STEER {QDM}", "R ROGER BETTER LUCK NEXT TIME", "R RCVD STRIKE GROUP WILL TAKE OVER");

        string[] opisy =
        {
            "Kontakt: okręt nieprzyjaciela",
            "Okręt nieprzyjaciela wykryty radarem",
            "Okręt nieprzyjaciela widziany wzrokowo",
            "Jeden niszczyciel, kurs północ, 15 węzłów",
            "Jeden transportowiec, kurs południe, 8 węzłów",
            "Okręt podwodny na powierzchni",
            "Konwój, 4 statki, kurs zachód",
            "Straciliśmy cel",
            "Widzimy samolot nieprzyjaciela",
            "Atakują nas myśliwce",
            "Meldunek pozycji, wszystko w porządku",
            "Jesteśmy w sektorze patrolu",
            "Opuszczamy sektor",
            "Prośba o namiar od bazy (QTE)",
            "Prośba o pozycję z namierzania (QTH)",
            "Zgubiliśmy się, prosimy o naprowadzenie",
            "Przekraczamy równik",
            "Prośba o pogodę",
            "Zła pogoda w sektorze",
            "Jaka fala przy bazie?",
            "Oblodzenie powyżej 8000 stóp",
            "Mało paliwa",
            "Stan paliwa: 1000 galonów",
            "Wracamy do bazy",
            "Przylot do bazy za godzinę",
            "Prośba o instrukcje wodowania",
            "Wodowaliśmy, wszystko w porządku",
            "Kłopoty z silnikiem",
            "Jeden silnik stanął, wracamy",
            "Pożar na pokładzie",
            "Radar niesprawny",
            "Przeciek kadłuba",
            "Ranni na pokładzie",
            "Czy jesteście gotowi do odbioru?",
            "Próba łączności",
            "Jesteśmy w powietrzu",
            "Nic nie wykryto",
            "Prośba o czas",
            "Czy są nowe rozkazy?",
            "Co na obiad?",
            "Czy przyszła poczta?",
            "Proszę powtórzyć",
            "SOS, wodujemy awaryjnie",
            "Mayday, spadamy",
            "Rozbitkowie w wodzie",
            "Wynik ataku: okręt zatopiony",
            "Wynik ataku: okręt uszkodzony",
            "Wynik ataku: bez trafień",
        };
        for (int i = 0; i < Lista.Count && i < opisy.Length; i++) Lista[i].Opis = opisy[i];

        var n = new List<int>();
        foreach (var t in new[] { "QRM AGN", "SAY AGAIN", "UNREADABLE REPEAT", "QRN HEAVY AGN", "NIL HEARD PSE REPEAT", "YOUR FIST IS BAD AGN" })
        { n.Add(Odpowiedzi.Count); Odpowiedzi.Add(t); }
        Nierozpoznana = n.ToArray();
    }

    /// <summary>
    /// Rozpoznanie depeszy: najpierw wszystkie słowa kluczowe (pozwala nadać krótko „ENEMY RADAR”), potem podobieństwo
    /// treści bez spacji (błędy odstępów są częste przy ręcznym kluczu). Zwraca indeks w Lista albo −1.
    /// </summary>
    public static int Rozpoznaj(string odebrane)
    {
        string t = Morse.Normalizuj(odebrane);
        if (t.Length < 2) return -1;
        // bez nagłówka „NBZ DE VP2” i końcowego „K”
        t = (" " + t + " ").Replace($" {Baza} DE {Samolot} ", " ").Replace(" DE ", " ").Trim();
        if (t.EndsWith(" K")) t = t[..^2];
        var slowa = new HashSet<string>(t.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        int best = -1; double bestW = 0;
        string bezSpacji = t.Replace(" ", "");
        for (int i = 0; i < Lista.Count; i++)
        {
            var d = Lista[i];
            bool klucze = d.Klucze.Length > 0 && Array.TrueForAll(d.Klucze, k => slowa.Contains(k));
            double w = Podobienstwo(bezSpacji, d.Tresc.Replace(" ", "")) + (klucze ? 0.5 + 0.05 * d.Klucze.Length : 0);
            if (w > bestW) { bestW = w; best = i; }
        }
        return bestW >= 0.72 ? best : -1;
    }

    /// <summary>1 − odległość edycyjna / dłuższy tekst.</summary>
    public static double Podobienstwo(string a, string b)
    {
        if (a.Length == 0 || b.Length == 0) return 0;
        var p = new int[b.Length + 1]; var q = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++) p[j] = j;
        for (int i = 1; i <= a.Length; i++)
        {
            q[0] = i;
            for (int j = 1; j <= b.Length; j++)
                q[j] = Math.Min(Math.Min(q[j - 1] + 1, p[j] + 1), p[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            (p, q) = (q, p);
        }
        return 1 - (double)p[b.Length] / Math.Max(a.Length, b.Length);
    }
}
