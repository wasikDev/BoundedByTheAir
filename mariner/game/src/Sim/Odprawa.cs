// Treść odprawy przed lotem: kolejne zdania oficera z danych misji i pogody. Bez Godota (test: baza).
// Wszyscy gracze układają ją sami z telemetrii, więc każdy słyszy to samo zadanie.
using System;
using System.Collections.Generic;
using System.Text;

namespace Mariner.Sim;

/// <summary>Na co oficer wskazuje na mapie w czasie zdania.</summary>
public enum WskazanieOdprawy { Nic, Baza, Kurs, Sektor, Atol, Tablica }

public record ZdanieOdprawy(string Tekst, WskazanieOdprawy Wskazuje)
{
    /// <summary>Czas na przeczytanie: ok. 15 znaków na sekundę i chwila oddechu (zgadnięte).</summary>
    public double Czas => 1.8 + Tekst.Length / 15.0;
}

public static class Odprawa
{
    static readonly string[] Strony = { "północ", "północny wschód", "wschód", "południowy wschód", "południe", "południowy zachód", "zachód", "północny zachód" };
    public static string Strona(double deg) => Strony[(int)Math.Round(((deg % 360 + 360) % 360) / 45) % 8];

    /// <summary>Najbliższy atol przy środku sektora (poza Majuro) i odległość od niego w metrach.</summary>
    public static (Atol? A, double Odl) AtolSektora(double nam, double km)
    {
        double x = Math.Sin(nam * Jedn.Deg) * km * 1000, z = -Math.Cos(nam * Jedn.Deg) * km * 1000, d = double.MaxValue; Atol? a = null;
        foreach (var at in Atole.Lista)
        {
            if (at.X * at.X + at.Z * at.Z < at.Promien * at.Promien * 2.5) continue;
            double dd = Math.Sqrt((at.X - x) * (at.X - x) + (at.Z - z) * (at.Z - z)); if (dd < d) { d = dd; a = at; }
        }
        return a != null && d < 60000 + a.Promien ? (a, d) : (null, 0);
    }

    public static List<ZdanieOdprawy> Zdania(double sektorNam, double sektorKm, int kodIff, RodzajPogody pogoda, double wiatrZ, double wiatrKt, double zegarS)
    {
        var l = new List<ZdanieOdprawy>();
        void D(string t, WskazanieOdprawy w = WskazanieOdprawy.Nic) => l.Add(new(t, w));
        double g = zegarS / 3600 % 24;
        D($"{(g is >= 4 and < 18 ? "Dzień dobry" : "Dobry wieczór")}, panowie. Siadajcie. Mamy dla was patrol i jeden konkretny okręt do znalezienia.", WskazanieOdprawy.Baza);
        D($"Sektor {sektorNam:000} stopni od bazy, {sektorKm:F0} kilometrów, czyli {sektorKm / 1.852:F0} mil morskich. Lecicie na {Strona(sektorNam)}.", WskazanieOdprawy.Kurs);
        D("Wywiad namierzył tam nieprzyjacielski okręt. Pozycja jest niepewna, więc przeszukajcie piętnaście kilometrów wokół środka sektora.", WskazanieOdprawy.Sektor);
        if (AtolSektora(sektorNam, sektorKm).A is { } a)
            D(a.Stan switch
            {
                StanAtolu.Japonia => $"W pobliżu leży {a.Nazwa}. Tam dalej siedzi garnizon japoński z artylerią przeciwlotniczą. Nie schodźcie nisko nad atol.",
                StanAtolu.Usa => $"W pobliżu leży {a.Nazwa}. Jest w naszych rękach, przyda się jako punkt orientacyjny.",
                _ => $"W pobliżu leży {a.Nazwa}, bez garnizonu. Dobry punkt orientacyjny dla nawigatora.",
            }, WskazanieOdprawy.Atol);
        D("Radiooperator: okręt nadaje kaną między 380 a 520 kiloherców. Namiar przekaż nawigatorowi. Po kontakcie melduj do bazy na 4235.", WskazanieOdprawy.Tablica);
        D("Atakujecie dopiero po potwierdzeniu z bazy. Bomby zrzuca bombardier, torpedy piloci. Okręt ma działa, więc do rozkazu trzymajcie się dalej niż cztery mile.", WskazanieOdprawy.Sektor);
        D($"Pogoda: {pogoda switch
        {
            RodzajPogody.Pogodnie => "pasat i zwykłe cumulusy, widzialność dobra",
            RodzajPogody.Zachmurzenie => "zachmurzenie duże, miejscami przelotny deszcz",
            RodzajPogody.Szkwaly => "przelotne szkwały, w deszczu nie zobaczycie nic, więc omijajcie je",
            _ => "zaburzenie tropikalne w okolicy. Trzymajcie się z dala od wysokich chmur",
        }}. Wiatr {wiatrZ:000} stopni, {wiatrKt:F0} węzłów. Po drodze może się zmienić.", WskazanieOdprawy.Tablica);
        D($"IFF na dziś: tryb {kodIff}. Zapiszcie to, nasi myśliwcy też tam latają.", WskazanieOdprawy.Tablica);
        D("To wszystko. Wasz samolot stoi na kotwicy za niszczycielami, motorówka czeka przy molo. Powodzenia i wróćcie cali.", WskazanieOdprawy.Baza);
        return l;
    }

    /// <summary>Napis kredą na tablicy przy mapie.</summary>
    public static string Tablica(double sektorNam, double sektorKm, int kodIff, RodzajPogody pogoda, double wiatrZ, double wiatrKt)
    {
        var s = new StringBuilder();
        s.Append($"SEKTOR   {sektorNam:000}° / {sektorKm / 1.852:F0} Mm\n");
        s.Append($"IFF      TRYB {kodIff}\n");
        s.Append("RADIO    4235 kHz\n");
        s.Append("NASŁUCH  380-520 kHz\n");
        s.Append("BZ       355 kHz\n");
        s.Append($"WIATR    {wiatrZ:000}° / {wiatrKt:F0} kt\n");
        s.Append($"POGODA   {Pogoda.NazwyKrotkie[(int)pogoda].ToUpperInvariant()}");
        return s.ToString();
    }
}
