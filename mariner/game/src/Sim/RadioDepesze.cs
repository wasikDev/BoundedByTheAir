// Katalog depesz radiooperatora (po angielsku, styl łączności US Navy 1944, uproszczony) i odpowiedzi bazy NBZ.
// Samolot: VP2, baza: NBZ, kanał 2 (4235 kHz). Depeszę można nadać ręcznie kluczem (Spacja / LPM na kluczu)
// albo wybrać z listy (PgUp/PgDn) i nadać kluczem automatycznym (Enter). Baza rozpoznaje depeszę po słowach
// kluczowych albo podobieństwie tekstu i odpowiada jednym z kilku wariantów; nierozpoznaną prosi o powtórzenie.
// Sygnały wywoławcze, treści i kody (Q, Z) są założeniem gry, nie kopią prawdziwych tablic kodowych.
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public enum RodzajDepeszy { Kontakt, Pozycja, Pogoda, Paliwo, Awaria, Powrot, Rutyna, Pytanie, Ratunek }

public class Depesza
{
    public string Tresc = "";            // treść bez nagłówka (to, co rozpoznaje baza)
    public string[] Klucze = Array.Empty<string>();   // wszystkie słowa muszą się pojawić (ręczne nadawanie, skróty)
    public RodzajDepeszy Rodzaj;
    public int[] Odpowiedzi = Array.Empty<int>();     // indeksy w RadioDepesze.Odpowiedzi
    public string Pelna => $"{RadioDepesze.Baza} DE {RadioDepesze.Samolot} {Tresc} K";   // to nadaje klucz automatyczny
}

public static class RadioDepesze
{
    public const string Baza = "NBZ", Samolot = "VP2";
    public static readonly List<string> Odpowiedzi = new();
    public static readonly List<Depesza> Lista = new();
    /// <summary>Odpowiedzi na depeszę nierozpoznaną (baza prosi o powtórzenie).</summary>
    public static int[] Nierozpoznana = Array.Empty<int>();

    /// <summary>Pełny tekst odpowiedzi bazy (z nagłówkiem), jak leci w eterze.</summary>
    public static string TekstOdpowiedzi(int i) => i >= 0 && i < Odpowiedzi.Count ? $"{Samolot} DE {Baza} {Odpowiedzi[i]} K" : "";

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
            "R CONTACT ROGER TRACK AND REPORT", "R UR CONTACT RCVD SHADOW TARGET", "R GOOD WORK MAINTAIN CONTACT", "R CONTACT LOGGED STRIKE GROUP ALERTED");
        D(RodzajDepeszy.Kontakt, "ENEMY SHIP SIGHTED BY RADAR", "ENEMY RADAR",
            "R RADAR CONTACT RCVD GIVE COURSE SPEED", "R ROGER RADAR CONTACT KEEP CLEAR OF FLAK", "R RCVD STAND BY FOR ORDERS");
        D(RodzajDepeszy.Kontakt, "ENEMY SHIP SIGHTED VISUAL", "SIGHTED VISUAL",
            "R VISUAL CONTACT RCVD WHAT TYPE", "R ROGER SIGHTING REPORT TYPE AND COURSE", "R RCVD DO NOT ATTACK SHADOW ONLY");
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
            "R POSITION RCVD", "R ROGER ALL WELL", "R RCVD CARRY ON");
        D(RodzajDepeszy.Pozycja, "ON STATION IN SECTOR", "STATION",
            "R ON STATION RCVD BEGIN SEARCH", "R ROGER GOOD HUNTING", "R RCVD REPORT EVERY HOUR");
        D(RodzajDepeszy.Pozycja, "LEAVING SECTOR", "LEAVING",
            "R LEAVING SECTOR RCVD", "R ROGER RETURN TO BASE", "R RCVD WHY");
        D(RodzajDepeszy.Pozycja, "REQUEST BEARING QTE?", "QTE",
            "R YOUR BEARING FROM NBZ USE DF", "R QTE NOT AVBL USE BEACON BZ", "R TUNE BEACON BZ 355 KC");
        D(RodzajDepeszy.Pozycja, "QTH? REQUEST POSITION FIX", "FIX",
            "R NO FIX AVBL USE RADAR BEACON", "R TAKE BEARING ON BZ", "R STAND BY WAIT");
        D(RodzajDepeszy.Pozycja, "LOST REQUEST HOMING", "LOST",
            "R HOME ON BEACON BZ 355 KC", "R STEER FOR BEACON DO NOT PANIC", "R TUNE DZ LOOP ON BZ");
        D(RodzajDepeszy.Pozycja, "CROSSING EQUATOR", "EQUATOR",
            "R CONGRATULATIONS SHELLBACKS", "R ROGER NEPTUNE SAYS HELLO", "R RCVD");
        // ---- pogoda ----
        D(RodzajDepeszy.Pogoda, "WEATHER REPORT REQUEST", "WEATHER",
            "R WX CLEAR WIND EAST 15", "R WX SCATTERED SHOWERS SEA 3", "R WX FAIR VIS 15 MILES", "R WX SQUALLS SOUTH OF BASE");
        D(RodzajDepeszy.Pogoda, "BAD WEATHER IN SECTOR", "BAD WEATHER",
            "R RCVD USE OWN JUDGMENT", "R ROGER AVOID SQUALLS", "R RCVD RETURN IF NO VIS");
        D(RodzajDepeszy.Pogoda, "SEA HIGH AT BASE?", "SEA",
            "R SEA 2 AT BASE LAND INTO WIND", "R SWELL FROM EAST MODERATE", "R SEA CALM INSIDE LAGOON");
        D(RodzajDepeszy.Pogoda, "ICING ABOVE 8000", "ICING",
            "R RCVD DESCEND", "R ROGER STAY LOW", "R RCVD");
        // ---- paliwo i powrót ----
        D(RodzajDepeszy.Paliwo, "FUEL LOW", "FUEL LOW",
            "R RCVD RETURN NOW", "R ROGER FUEL LOW BREAK OFF", "R RCVD CRASH BOAT STANDING BY");
        D(RodzajDepeszy.Paliwo, "FUEL STATE 1000 GALLONS", "FUEL GALLONS",
            "R FUEL STATE RCVD", "R ROGER CONTINUE PATROL", "R RCVD");
        D(RodzajDepeszy.Powrot, "RETURNING TO BASE", "RETURNING",
            "R RETURNING RCVD", "R ROGER WELCOME HOME", "R RCVD BEACON ON");
        D(RodzajDepeszy.Powrot, "ETA BASE 1 HOUR", "ETA",
            "R ETA RCVD", "R ROGER COFFEE WILL BE HOT", "R RCVD BOAT WILL MEET YOU");
        D(RodzajDepeszy.Powrot, "REQUEST LANDING INSTRUCTIONS", "LANDING",
            "R LAND INTO WIND EAST LANE CLEAR", "R LAND EAST TAXI TO BUOY 4", "R WAIT FOR BOAT TO CLEAR LANE");
        D(RodzajDepeszy.Powrot, "LANDED ALL WELL", "LANDED",
            "R WELL DONE", "R ROGER SECURE AIRCRAFT", "R RCVD SEE YOU AT DEBRIEF");
        // ---- awarie ----
        D(RodzajDepeszy.Awaria, "ENGINE TROUBLE", "ENGINE",
            "R RCVD RETURN IF NEEDED", "R ROGER NURSE YOUR ENGINE", "R RCVD REPORT STATUS");
        D(RodzajDepeszy.Awaria, "ONE ENGINE OUT RETURNING", "ENGINE OUT",
            "R RCVD CRASH BOAT ALERTED", "R ROGER GOOD LUCK", "R STAND BY FOR ESCORT");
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
            "R TIME IS NOW", "R USE YOUR WATCH", "R RCVD");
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
            "R RESCUE ON WAY", "R ROGER SOS DUMBO LAUNCHED", "R HOLD ON");
        D(RodzajDepeszy.Ratunek, "MAYDAY GOING DOWN", "MAYDAY",
            "R RCVD MAYDAY", "R RESCUE LAUNCHED", "R GIVE POSITION");
        D(RodzajDepeszy.Ratunek, "SURVIVORS IN WATER", "SURVIVORS",
            "R DROP RAFT AND MARK", "R RCVD RESCUE VESSEL SENT", "R CIRCLE AND REPORT");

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
