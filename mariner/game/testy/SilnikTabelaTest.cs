// Silnik wobec tabeli z instrukcji PBM-3D (AN 01-35EE-1, s. 55): dotnet run -c Release -- silnik_tabela
using System;
using Mariner.Sim;

static class SilnikTabelaTest
{
    /// <summary>Moc i zużycie przy zadanych obrotach (wał trzymany na stałych obrotach), ładowaniu i wysokości; mp = 0: pełny gaz.</summary>
    static (double Km, double GalH, double Mp) Punkt(double obr, double mp, double ft, bool wysoki, int mieszanka)
    {
        var sl = new Silnik { BiegWysoki = wysoki, Mieszanka = mieszanka };
        double t = 288.15 - 0.0065 * ft * Jedn.Ft, p = 101325 * Math.Pow(t / 288.15, 5.256), rho = p / 287 / t;   // atmosfera wzorcowa, nie tropikalna z gry
        for (int i = 0; i < 120 * 6; i++) { sl.UstawObroty(obr); sl.Krok(1.0 / 120, mp > 0 ? sl.GazDla(mp) : 1, (obr - 1200) / 1600, rho, p, t, 70); }
        return (sl.MocW / Jedn.Hp, sl.ZuzycieKgS * 3600 / Jedn.Lb / 6, sl.Mp);
    }

    public static void Uruchom()
    {
        foreach (var (co, obr, mp, ft, w, m, km, gal) in new[] {
            ("startowa", 2800, 49.0, 0.0, false, 0, 1900, 247), ("bojowa LOW", 2600, 40.5, 0, false, 1, 1750, 223), ("bojowa HIGH", 2600, 41.5, 11600, true, 1, 1450, 205),
            ("ciągła LOW", 2400, 38.5, 0, false, 1, 1600, 190), ("ciągła LOW, 5000 ft", 2400, 37.0, 5000, false, 1, 1600, 190), ("ciągła HIGH", 2400, 39.5, 11000, true, 1, 1350, 180),
            ("przelotowa", 2150, 33.5, 0, false, 1, 1130, 91), ("przelotowa, 10 000 ft", 2150, 31.0, 10000, false, 1, 1130, 91), ("ekonomiczna", 1975, 32.0, 0, false, 1, 975, 76) })
        {
            var r = Punkt(obr, mp, ft, w, m);
            Program.Sprawdz($"{co} ({obr} obr/min, {r.Mp:F1} inHg): moc", r.Km, km * 0.97, km * 1.03, "KM");
            Program.Sprawdz($"{co}: zużycie", r.GalH, gal * 0.93, gal * 1.07, "gal/h");
        }
        Program.Sprawdz("pełny gaz 2800 obr/min na poziomie morza: ładowanie", Punkt(2800, 0, 0, false, 0).Mp, 48.8, 49.5, "inHg");
        Program.Sprawdz("pełny gaz 2400 obr/min na 5000 ft, LOW: ładowanie", Punkt(2400, 0, 5000, false, 1).Mp, 36.5, 39.0, "inHg");
        Program.Sprawdz("pełny gaz 2400 obr/min na 16 500 ft, HIGH: ładowanie", Punkt(2400, 0, 16500, true, 1).Mp, 36.5, 38.9, "inHg");
    }
}
