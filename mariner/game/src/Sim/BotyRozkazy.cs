// Rozkazy dla botów (kołowe menu, Gra/KoloRozkazow.cs). Rozkaz to przełącznik zachowania botów na wolnych stanowiskach;
// wykonuje je host przy najbliższym kroku BotyZalogi. Numery idą przez sieć (Siec.PolBot), więc kolejność listy się nie zmienia.
namespace Mariner.Sim;

public readonly record struct Rozkaz(string Nazwa, string Opis);

public static class BotyRozkazy
{
    public const int OgienSwobodny = 0, WstrzymajOgien = 1, CiszaRadiowa = 2, RadioNormalnie = 3,
        MechanikNaprawia = 4, MechanikPrzyPulpicie = 5, Raport = 6, Odwolaj = 7;

    // kolejność na kole od góry zgodnie z zegarem
    public static readonly Rozkaz[] Lista =
    {
        new("Ognia swobodnie", "Strzelcy-boty strzelają do wrogów w zasięgu."),
        new("Wstrzymać ogień", "Strzelcy-boty celują, ale nie otwierają ognia."),
        new("Cisza radiowa", "Radio-bot nie nadaje meldunków (SOS po wodowaniu zawsze idzie)."),
        new("Radio normalnie", "Radio-bot znów nadaje meldunki."),
        new("Mechanik: naprawia", "Mechanik-bot idzie naprawiać uszkodzone instalacje."),
        new("Mechanik: przy pulpicie", "Mechanik-bot zostaje przy pulpicie (dokończy bieżącą naprawę)."),
        new("Raport załogi", "Każdy bot melduje krótko stan swojego stanowiska."),
        new("Wszystko normalnie", "Odwołanie wszystkich rozkazów."),
    };
}
