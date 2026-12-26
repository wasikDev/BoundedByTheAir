// Apteczka samolotowa (od 2026-12-26): zestaw „Kit, First Aid, Aeronautic” i działanie każdej rzeczy na ranę.
// Skład i liczby sztuk według spisu z połowy 1944 r. (poz. 9776500, med-dept.com): opatrunek mały 1 + kompres 1, opatrunki duże 2, morfina 2,
// sulfanilamid 1, sulfadiazyna 1, maść na oparzenia, opaska uciskowa 1, plastry 16 z jodyną. Amoniak był w starszych zestawach; tu 4 ampułki (zgadnięte).
// Pominięte, bo w grze nic by nie robiły: opatrunek oczny i nożyczki. Spis jest wojskowy (AAF); czy PBM miał ten sam zestaw, nie potwierdzono.
// Czasy opatrywania i siła działania to założenia gry (C). Rany i ich skutki: ZdrowieZalogi.cs.
using System;

namespace Mariner.Sim;

public enum SrodekMed { Plaster, OpatrunekMaly, OpatrunekDuzy, Opaska, Morfina, Sulfanilamid, Sulfadiazyna, Masc, Amoniak }

/// <summary>Miejscowy = działa na wybraną część ciała; Czas = s, gdy opatruje kolega (sam sobie dwa razy dłużej).</summary>
public sealed record OpisSrodka(string Nazwa, string Angielska, int Ile, double Czas, bool Miejscowy, string Opis);

public class Apteczka
{
    public const int Rodzaje = 9;
    public static readonly OpisSrodka[] Srodki =
    {
        new("Plaster z jodyną", "ADHESIVE BANDAGE", 16, 2, true, "Zatrzymuje krew z lekkiej rany i ją odkaża. Na cięższe za mały."),
        new("Opatrunek mały", "FIRST-AID DRESSING, SMALL", 2, 4, true, "Zatrzymuje krew z lekkiej i ciężkiej rany. Krytyczna dalej przesiąka, ale trzy razy wolniej."),
        new("Opatrunek duży", "FIRST-AID DRESSING, LARGE", 2, 5, true, "Zatrzymuje krew z każdej rany, także krytycznej."),
        new("Opaska uciskowa", "TOURNIQUET, FIELD", 1, 2, true, "Tylko ręka lub noga: od razu zatrzymuje krew, ale kończyna drętwieje. Po 15 min szkodzi. Zdejmuje ją opatrunek albo drugie użycie."),
        new("Morfina", "MORPHINE TARTRATE 1/2 GR.", 2, 3, false, "Po ok. 20 s znosi większość bólu na ok. 15 min. Druga dawka w tym czasie usypia, trzecia zabija. Przy ciężkiej ranie głowy usypia już pierwsza."),
        new("Sulfanilamid (proszek)", "SULFANILAMIDE, CRYSTALLINE", 1, 2, true, "Posyp ranę: nie dojdzie do zakażenia. Ciężka rana bez niego zaczyna się jątrzyć po ok. 10 min."),
        new("Sulfadiazyna (tabletki)", "SULFADIAZINE TABLETS", 1, 3, false, "Na wszystkie rany naraz, działa po ok. 2 min, leczy też zakażenie. Tylko dla przytomnego, musi połknąć."),
        new("Maść na oparzenia", "BURN INJURY SET", 3, 4, true, "Tylko na oparzenie: zmniejsza ból i zabezpiecza ranę."),
        new("Amoniak (ampułka)", "AMMONIA, AROMATIC", 4, 1.5, false, "Budzi omdlałego z bólu albo po ciosie w głowę. Nie pomoże, gdy stracił za dużo krwi albo śpi po morfinie."),
    };

    // ---------------- stan jednego zestawu; prowadzi host ----------------
    public const int Zestawow = 3;
    public readonly byte[] Ile = new byte[Rodzaje];
    public long Kto;                      // kto ją niesie; 0 = wisi
    public int Wieszak;                   // na którym wieszaku wisi (albo wisiała)

    public Apteczka(int wieszak) { Wieszak = wieszak; Uzupelnij(); }
    public void Uzupelnij() { for (int i = 0; i < Rodzaje; i++) Ile[i] = (byte)Srodki[i].Ile; }

    /// <summary>Bierze sztukę z zestawu i używa jej; zdjęta opaska uciskowa wraca do zestawu.</summary>
    public string? Uzyj(SrodekMed s, ZdrowieZalogi z, int czesc)
    {
        bool zdejmuje = s == SrodekMed.Opaska && czesc is >= 0 and < ZdrowieZalogi.Czesci && z.Opaska[czesc];
        if (!zdejmuje && Ile[(int)s] == 0) return null;
        int przed = z.IleOpasek;
        if (z.Uzyj(s, czesc) is not { } opis) return null;
        if (!zdejmuje) Ile[(int)s]--;
        int wraca = przed - z.IleOpasek;
        if (wraca > 0) Ile[(int)SrodekMed.Opaska] = (byte)Math.Min(9, Ile[(int)SrodekMed.Opaska] + wraca);
        return opis;
    }
}
