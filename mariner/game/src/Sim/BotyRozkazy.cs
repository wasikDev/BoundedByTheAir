// Rozkazy dla botów (kołowe menu, Gra/KoloRozkazow.cs): najpierw rola, potem rozkaz tej roli.
// Rozkaz to przełącznik zachowania botów na wolnych stanowiskach; wykonuje go host (BotyZalogi.Rozkaz).
// Przez sieć idzie numer z tablicy Wszystkie, więc kolejność wpisów się nie zmienia (nowe tylko na końcu).
namespace Mariner.Sim;

public readonly record struct Rozkaz(int Rola, string Nazwa, string Opis);

public static class BotyRozkazy
{
    // role na kole, od góry zgodnie z zegarem
    public static readonly string[] Role = { "Strzelcy", "Radio", "Mechanik", "Nawigator", "Radar", "2. pilot", "Cała załoga" };
    public const int RStrzelcy = 0, RRadio = 1, RMechanik = 2, RNawigator = 3, RRadar = 4, RPilot = 5, RZaloga = 6;

    public const int OgienSwobodny = 0, WstrzymajOgien = 1, CiszaRadiowa = 2, RadioNormalnie = 3,
        MechanikNaprawia = 4, MechanikPrzyPulpicie = 5, RaportZalogi = 6, Odwolaj = 7,
        TylkoWiezyczki = 8, TylkoBurtowi = 9, RadarCisza = 10, RadarMelduje = 11, NawigatorCisza = 12, NawigatorMelduje = 13,
        PilotCisza = 14, PilotWywoluje = 15, RaportStrzelcow = 16, RaportRadia = 17, RaportMechanika = 18, RaportNawigatora = 19,
        RaportRadaru = 20, RaportPilota = 21, PilotKurs = 22, PilotNawigator = 23, PilotKrazy = 24;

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
    };

    /// <summary>Numery rozkazów danej roli, w kolejności na kole.</summary>
    public static int[] DlaRoli(int rola)
    {
        var l = new System.Collections.Generic.List<int>();
        for (int i = 0; i < Wszystkie.Length; i++) if (Wszystkie[i].Rola == rola) l.Add(i);
        return l.ToArray();
    }
}
