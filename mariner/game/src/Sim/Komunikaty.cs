// Do kogo jest komunikat: nadawca (etykieta) i stanowiska, u których ma się wyróżniać. Meldunki idą przez sieć jako zwykły tekst,
// więc rozpoznanie jest po treści i każdy gracz robi je u siebie (bez zmiany danych sieciowych). Nowy meldunek bez pasującej
// reguły pokaże się jako zwykły, mały wiersz. Test: testy: dotnet run -c Release -- komunikaty
using System;

namespace Mariner.Sim;

/// <summary>Komunikat na ekranie; Zaloga = przyszedł do wszystkich, inaczej dotyczy tylko tego gracza.</summary>
public readonly record struct Komunikat(string Tekst, double Czas, bool Zaloga = false)
{
    public static implicit operator Komunikat((string Tekst, double Czas) k) => new(k.Tekst, k.Czas);
}

public static class Komunikaty
{
    static readonly string[] Piloci = { "pilot", "copilot" }, Mech = { "engineer" }, MechPiloci = { "engineer", "pilot", "copilot" }, Bomb = { "bombardier" },
        Radio = { "radio" }, Radar = { "radar" }, Nawig = { "navigator" }, NawigPiloci = { "navigator", "pilot", "copilot" }, RadarNawig = { "radar", "navigator" },
        BombPiloci = { "bombardier", "pilot", "copilot" }, BazaDo = { "radio", "pilot", "copilot" }, Nikt = Array.Empty<string>(), Wszyscy = { "*" },   // „*” = każde stanowisko
       
        Strzelcy = { "waist_L", "waist_P", "turret_bow", "turret_dorsal", "turret_tail" };

    // sprawy całej załogi: czerwony pasek u każdego
    static readonly string[] Alarmowe = { "POŻAR", "Pożar przepalił", "Ogień przepalił", "Opary w przedziale", "Woda w kadłubie", "Dziura w dnie", "Toniemy", "Opuścić samolot",
        "kadłub rozbity", "rozdarł dno", "Dostajemy!", "nie żyje", "stracił przytomność", "myśliwce na godzinie", "atakuje z godziny", "Oba atakują", "odpadło!", "KADŁUB ZALEWA" };

    // przedrostek tekstu → etykieta i stanowiska
    static readonly (string Poczatek, string Etykieta, string[] Dla)[] Nadawcy =
    {
        // prośba z kartki pod Tab do człowieka na stanowisku (Sim/BotyOdpowiedzi.cs)
        ("Prośba do strzelców", "PROŚBA", Strzelcy), ("Prośba do radia", "PROŚBA", Radio), ("Prośba do mechanika", "PROŚBA", Mech), ("Prośba do nawigatora", "PROŚBA", Nawig),
        ("Prośba do radaru", "PROŚBA", Radar), ("Prośba do 2. pilota", "PROŚBA", Piloci), ("Prośba:", "PROŚBA", Nikt),
        ("Mechanik", "MECHANIK", Mech), ("Bombardier:", "BOMBARDIER", BombPiloci), ("Radio:", "RADIO", Radio), ("Radar:", "RADAR", RadarNawig),
        ("Nawigator:", "NAWIGATOR", NawigPiloci),
        ("Drugi pilot: przejmuję", "DRUGI PILOT", Wszyscy), ("Drugi pilot: oddaję", "DRUGI PILOT", Wszyscy), ("Drugi pilot: oba silniki", "DRUGI PILOT", Wszyscy),   // kto trzyma stery: ważne dla każdego
        ("Drugi pilot:", "DRUGI PILOT", Piloci), ("Słuchawki ATA", "ATA", Piloci), ("Baza:", "BAZA", BazaDo),
        ("IFF:", "IFF", Piloci), ("Kuchnia:", "KUCHNIA", Nikt), ("Misja:", "MISJA", BazaDo), ("Strzelec", "STRZELEC", Strzelcy), ("Burtowy", "STRZELEC", Strzelcy),
        ("ROZKAZ", "ROZKAZ", Wszyscy), ("Rozkaz:", "ROZKAZ", Wszyscy), ("Strzelcy:", "STRZELCY", Strzelcy), ("Raport:", "RAPORT", Wszyscy), ("Pilot:", "PILOT", Piloci), ("Piloci:", "PILOCI", Piloci), ("Załoga:", "ZAŁOGA", Piloci), ("Ogień:", "KADŁUB", Mech), ("Woda w kadłubie:", "KADŁUB", Mech),
    };

    // bez nadawcy: po słowie w treści
    static readonly (string Slowo, string Etykieta, string[] Dla)[] Tematy =
    {
        ("silnik", "SILNIKI", MechPiloci), ("Agregat", "MECHANIK", Mech), ("Przerwane:", "INSTALACJE", Mech), ("Uszkodzone:", "INSTALACJE", Mech),
        ("Klapy", "PŁATOWIEC", MechPiloci), ("szyba", "PŁATOWIEC", Piloci), ("Przeciek", "KADŁUB", Mech), ("Pompa zęzowa", "KADŁUB", Nikt), ("Ręczna pompa paliwa", "PALIWO", Mech), ("Gaśnica", "KADŁUB", Nikt),
        ("zrzut", "UZBROJENIE", BombPiloci), ("Zrzucono", "UZBROJENIE", BombPiloci), ("orped", "UZBROJENIE", BombPiloci), ("trafienie", "UZBROJENIE", BombPiloci),
        ("amunicj", "AMUNICJA", Strzelcy), ("Zero", "STRZELCY", Strzelcy), ("Zameldować bazie", "MISJA", BazaDo), ("zbiornika w", "PALIWO", MechPiloci), ("skrzydle zgasł", "PALIWO", MechPiloci), ("otwic", "KOTWICA", Piloci), ("onton", "PONTON", Piloci),
    };

    public static (string Etykieta, string[] Dla, bool Alarm) Rozpoznaj(string t)
    {
        bool alarm = false;
        foreach (var a in Alarmowe) if (t.Contains(a, StringComparison.Ordinal)) { alarm = true; break; }
        foreach (var (p, e, d) in Nadawcy)
            if (t.StartsWith(p, StringComparison.Ordinal))
            {   // zgaśnięcie i zatarcie silnika obchodzi też pilotów
                bool pilot = d == Mech && (t.Contains("zgasł!") || t.Contains("zatarł") || t.Contains("kręci ") || t.Contains("zaskoczył"));
                return (e, pilot ? MechPiloci : d, alarm);
            }
        foreach (var (s, e, d) in Tematy) if (t.Contains(s, StringComparison.OrdinalIgnoreCase)) return (e, d, alarm);
        return ("", Nikt, alarm);
    }

    public static bool Dotyczy(string[] dla, string stanowisko) => Array.IndexOf(dla, "*") >= 0 || Array.IndexOf(dla, stanowisko) >= 0;

    /// <summary>Treść bez powtórzonego nadawcy („Mechanik: głowice…” → „głowice…”), gdy etykieta stoi obok.</summary>
    public static string BezNadawcy(string t, string etykieta)
    {
        int d = t.IndexOf(": ", StringComparison.Ordinal);
        if (d <= 0 || !t[..d].Equals(etykieta, StringComparison.OrdinalIgnoreCase)) return t;
        var r = t[(d + 2)..];
        return r.Length == 0 ? r : char.ToUpperInvariant(r[0]) + r[1..];
    }
}
