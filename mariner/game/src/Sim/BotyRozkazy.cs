// Pytania i rozkazy dla załogi (kartka pod Tab, Gra/KartkaRozkazow.cs): najpierw rola, potem pytanie albo rozkaz tej roli.
// Pytanie = bot odpowiada z prawdziwych danych (Sim/BotyOdpowiedzi.cs), rozkaz = zmienia jego zachowanie; wykonuje host (BotyZalogi.Rozkaz).
// Gdy na stanowisku siedzi człowiek, dostaje to samo jako prośbę na kartce.
// Przez sieć idzie numer z tablicy Wszystkie, więc kolejność wpisów się nie zmienia (nowe tylko na końcu).
namespace Mariner.Sim;

public readonly record struct Rozkaz(int Rola, string Nazwa, string Opis, bool Pytanie = false);

public static class BotyRozkazy
{
    // role na kartce, od góry
    public static readonly string[] Role = { "Strzelcy", "Radio", "Mechanik", "Nawigator", "Radar", "2. pilot", "Bombardier", "Cała załoga" };
    public const int RStrzelcy = 0, RRadio = 1, RMechanik = 2, RNawigator = 3, RRadar = 4, RPilot = 5, RBombardier = 6, RZaloga = 7;
    /// <summary>Do kogo jest prośba („Prośba do …”).</summary>
    public static readonly string[] RoleDo = { "strzelców", "radia", "mechanika", "nawigatora", "radaru", "2. pilota", "bombardiera", "załogi" };
    /// <summary>Klucz fotela roli z jednym stanowiskiem; „” = strzelcy i cała załoga.</summary>
    public static readonly string[] Stanowiska = { "", "radio", "engineer", "navigator", "radar", "copilot", "bombardier", "" };

    public const int OgienSwobodny = 0, WstrzymajOgien = 1, CiszaRadiowa = 2, RadioNormalnie = 3,
        MechanikNaprawia = 4, MechanikPrzyPulpicie = 5, RaportZalogi = 6, Odwolaj = 7,
        TylkoWiezyczki = 8, TylkoBurtowi = 9, RadarCisza = 10, RadarMelduje = 11, NawigatorCisza = 12, NawigatorMelduje = 13,
        PilotCisza = 14, PilotWywoluje = 15, RaportStrzelcow = 16, RaportRadia = 17, RaportMechanika = 18, RaportNawigatora = 19,
        RaportRadaru = 20, RaportPilota = 21, PilotKurs = 22, PilotNawigator = 23, PilotKrazy = 24,
        NawKursBaza = 25, NawKursSektor = 26, NawKursOkret = 27, NawPozycja = 28, NawWiatr = 29, NawPaliwo = 30, NawProwadzBaza = 31, NawProwadzMisja = 32,
        PilotGdzieBaza = 33, PilotPrzyrzady = 34, PilotDoBazy = 35, PilotWyzej = 36, PilotNizej = 37, PilotWLewo = 38, PilotWPrawo = 39,
        MechPaliwo = 40, MechSilniki = 41, MechUsterki = 42, MechStery = 43, MechPaliwoOlej = 44, MechPrad = 45,
        RadioKursBaza = 46, RadioPozycja = 47, RadioPogoda = 48, RadioWracamy = 49, RadioAtak = 50,
        RadarEkran = 51, RadarKontakt = 52, RadarBaza = 53, RadarOkret = 54, StrzelcyWrog = 55, StrzelcyAmunicja = 56, ZalogaWracamy = 57,
        ZalogaNastroj = 58, ZalogaUspokoj = 59, ZalogaTylkoMeldunki = 60,
        PilotAtakuj = 61, BombyZrzucaj = 62, BombyWstrzymaj = 63, RaportBombardiera = 64;

    public static readonly Rozkaz[] Wszystkie =
    {
        new(RStrzelcy, "Ognia swobodnie", "Wszyscy strzelcy-boty strzelają do wrogów w zasięgu."),
        new(RStrzelcy, "Wstrzymać ogień", "Strzelcy-boty celują, ale nie otwierają ognia."),
        new(RRadio, "Cisza radiowa", "Radio-bot nie nadaje meldunków (SOS po wodowaniu zawsze idzie)."),
        new(RRadio, "Radio normalnie", "Radio-bot znów nadaje meldunki."),
        new(RMechanik, "Naprawia", "Mechanik-bot idzie naprawiać uszkodzone instalacje."),
        new(RMechanik, "Przy pulpicie", "Mechanik-bot zostaje przy pulpicie (dokończy bieżącą naprawę)."),
        new(RZaloga, "Raport załogi", "Każdy bot melduje krótko stan swojego stanowiska."),
        new(RZaloga, "Wszystko normalnie", "Odwołanie wszystkich rozkazów."),
        new(RStrzelcy, "Tylko wieżyczki", "Strzelają wieżyczki (dziób, grzbiet, ogon); burtowi wstrzymują ogień."),
        new(RStrzelcy, "Tylko burtowi", "Strzelają km burtowe; wieżyczki wstrzymują ogień."),
        new(RRadar, "Radar cicho", "Radar-bot nie melduje ech, tylko obserwuje."),
        new(RRadar, "Radar melduje", "Radar-bot melduje echa i kontakty."),
        new(RNawigator, "Nawigator cicho", "Nawigator-bot nie podaje kursów na głos (dalej liczy)."),
        new(RNawigator, "Nawigator melduje", "Nawigator-bot podaje kursy i poprawki."),
        new(RPilot, "2. pilot cicho", "2. pilot-bot nie robi wywołań prędkości i wysokości."),
        new(RPilot, "2. pilot wywołuje", "2. pilot-bot wywołuje prędkości i wysokości."),
        new(RStrzelcy, "Raport strzelców", "Strzelcy-boty meldują stan."),
        new(RRadio, "Raport radia", "Radio-bot melduje stan."),
        new(RMechanik, "Raport mechanika", "Mechanik-bot melduje silniki i naprawy."),
        new(RNawigator, "Raport nawigatora", "Nawigator-bot melduje stan."),
        new(RRadar, "Raport radaru", "Radar-bot melduje stan."),
        new(RPilot, "Raport 2. pilota", "2. pilot-bot melduje stan."),
        new(RPilot, "Trzymaj kurs", "Bez pilota przy sterach 2. pilot-bot trzyma kurs, wysokość i prędkość."),
        new(RPilot, "Kurs nawigatora", "Bez pilota przy sterach 2. pilot-bot leci kursami bota nawigatora."),
        new(RPilot, "Krąż w miejscu", "Bez pilota przy sterach 2. pilot-bot krąży w lewo nad tym miejscem."),
        new(RNawigator, "Kurs do bazy", "W którą stronę do bazy: kurs z poprawką na wiatr, odległość i czas lotu.", true),
        new(RNawigator, "Kurs do sektora", "Kurs, odległość i czas do sektora patrolu z rozkazu.", true),
        new(RNawigator, "Kurs na okręt", "Kurs i odległość do okrętu, gdy jest już wykryty.", true),
        new(RNawigator, "Gdzie jesteśmy", "Pozycja: namiar i odległość od bazy, współrzędne, najbliższy atol.", true),
        new(RNawigator, "Wiatr i znos", "Skąd i jak mocno wieje na naszej wysokości i o ile nas znosi.", true),
        new(RNawigator, "Paliwo na powrót", "Czy paliwa starczy do bazy i jaki zostanie zapas.", true),
        new(RNawigator, "Prowadź do bazy", "Od teraz podaje kursy do bazy, niezależnie od etapu misji."),
        new(RNawigator, "Prowadź wg misji", "Wraca do kursów z misji: sektor, okręt, powrót."),
        new(RPilot, "Gdzie baza", "2. pilot-bot mówi, w którą stronę i jakim kursem do bazy.", true),
        new(RPilot, "Co na przyrządach", "2. pilot-bot czyta prędkość, wysokość, wznoszenie i kurs.", true),
        new(RPilot, "Leć do bazy", "Bez pilota przy sterach 2. pilot-bot leci do bazy i krąży nad nią (nie ląduje)."),
        new(RPilot, "Wyżej 500 ft", "2. pilot-bot przy sterach wznosi się o 500 stóp."),
        new(RPilot, "Niżej 500 ft", "2. pilot-bot przy sterach schodzi o 500 stóp (najniżej 500 ft)."),
        new(RPilot, "30° w lewo", "2. pilot-bot przy sterach skręca o 30° w lewo i trzyma nowy kurs."),
        new(RPilot, "30° w prawo", "2. pilot-bot przy sterach skręca o 30° w prawo i trzyma nowy kurs."),
        new(RMechanik, "Stan paliwa", "Ile galonów zostało, zużycie na godzinę i na jak długo starczy.", true),
        new(RMechanik, "Stan silników", "Obroty, temperatura głowic i ciśnienie oleju obu silników.", true),
        new(RMechanik, "Co uszkodzone", "Przerwane i uszkodzone instalacje, awarie, woda w kadłubie, pożar.", true),
        new(RMechanik, "Najpierw stery", "Naprawia w pierwszej kolejności linki sterów i lotek."),
        new(RMechanik, "Najpierw paliwo", "Naprawia w pierwszej kolejności przewody paliwa."),
        new(RMechanik, "Najpierw prąd", "Naprawia w pierwszej kolejności wiązki i kable wieżyczek."),
        new(RRadio, "Spytaj bazę o kurs", "Radio-bot nadaje prośbę o naprowadzenie i czyta odpowiedź bazy.", true),
        new(RRadio, "Spytaj o pozycję", "Radio-bot prosi bazę o namiar z radionamierników i czyta odpowiedź.", true),
        new(RRadio, "Spytaj o pogodę", "Radio-bot prosi bazę o pogodę, wiatr i stan morza.", true),
        new(RRadio, "Nadaj: wracamy", "Radio-bot zgłasza bazie powrót."),
        new(RRadio, "Nadaj: atakują nas", "Radio-bot zgłasza bazie atak myśliwców."),
        new(RRadar, "Co na ekranie", "Radar-bot opisuje, co widzi: okręt, ląd albo radiolatarnię bazy.", true),
        new(RRadar, "Przekaż kontakt", "Radar-bot daje namiar i odległość okrętu na arkusz nawigatora i do radia.", true),
        new(RRadar, "Szukaj bazy", "Przełącza na BEACON i melduje radiolatarnię bazy (do zmiany etapu misji)."),
        new(RRadar, "Szukaj okrętu", "Przełącza na SEARCH i melduje echa (do zmiany etapu misji)."),
        new(RStrzelcy, "Gdzie wróg", "Strzelcy mówią, na której godzinie, jak wysoko i jak daleko są myśliwce.", true),
        new(RStrzelcy, "Stan amunicji", "Naboje i zapasowe skrzynki przy każdym km bota.", true),
        new(RZaloga, "Wracamy do bazy", "Nawigator i 2. pilot biorą kurs na bazę, radio zgłasza powrót, radar szuka radiolatarni."),
        new(RZaloga, "Jak się trzymacie?", "Kto jest spokojny, kto się boi i jaki jest duch załogi.", true),
        new(RZaloga, "Uspokój załogę", "Kilka słów przez interkom: strach maleje, zastygły wraca do pracy. Działa raz na 1,5 minuty."),
        new(RZaloga, "Tylko meldunki", "Boty nie mówią, co czują. Odwołuje „Wszystko normalnie”."),
        new(RPilot, "Atakuj okręt", "Bez pilota przy sterach 2. pilot-bot podchodzi do okrętu: najpierw bomby, potem sam zrzuca torpedy."),
        new(RBombardier, "Zrzucaj bomby", "Bombardier-bot celuje i zrzuca, gdy baza każe atakować."),
        new(RBombardier, "Nie zrzucaj", "Bombardier-bot kasuje cel i zabezpiecza bomby."),
        new(RBombardier, "Raport bombardiera", "Ile bomb zostało, czy widzi okręt i czego mu brakuje do zrzutu."),
    };

    static bool Raport(int i) => i is RaportZalogi or RaportBombardiera or >= RaportStrzelcow and <= RaportPilota;
    /// <summary>Czy pozycja stoi w kolumnie pytań (raporty i pytania), a nie rozkazów.</summary>
    public static bool Pyta(int i) => Raport(i) || Wszystkie[i].Pytanie;

    /// <summary>Numery rozkazów danej roli, w kolejności na kartce.</summary>
    public static int[] DlaRoli(int rola)
    {
        var l = new System.Collections.Generic.List<int>();
        for (int i = 0; i < Wszystkie.Length; i++) if (Wszystkie[i].Rola == rola) l.Add(i);
        return l.ToArray();
    }
}
