// Obrona przeciwlotnicza okrętu nieprzyjaciela (2026-12-23). Liczy host; bez Godota (testy w konsoli: `obrona`).
// Okręt: niszczyciel typu Kagerō (Maikaze, początek 1944; model tools/models/flota/kagero.py).
//   3 × 2 × 127 mm/50 typ 3 w wieżach (dziób; dwie na rufie strzelają razem jako jedno stanowisko): 915 m/s, granat 23 kg z zapalnikiem
//       czasowym nastawianym ręcznie, do samolotów ok. 5 salw na minutę, wieża typu C do +55°. Każda lufa to osobny granat, który naprawdę leci
//   2 × 25 mm typ 96 podwójne (podest przed tylnym kominem, lewa i prawa burta): 900 m/s, 200–260 strz./min z lufy, ale magazynek 15 nabojów,
//       więc w praktyce 110–120; smugowy co 4–5; Japończycy sami skarżyli się na wolny obrót, słabe celowniki i drgania
//   2 × 13,2 mm typ 93 pojedyncze (po bokach mostka): ok. 450 strz./min, magazynek 30
// Źródła i lista wartości zgadniętych: docs/OBRONA_OKRETU.md. Rozmieszczenie dział i liczba luf są przypuszczalne.
//
// Celowniczy widzi samolot tam, gdzie jest, a prędkość ocenia z opóźnieniem i liczy, że dalej poleci prosto. Lot prosto i równo
// jest więc najgroźniejszy, a zakręt albo zmiana wysokości w czasie lotu pocisku psuje mu wyprzedzenie. Obrót działa jest wolny:
// samolot tuż nad wodą blisko burty ucieka spod luf. Ostrzał z naszych km przygniata obsługę, bomby i torpedy wyłączają działa.
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public enum TypDziala { Dz127, Dz25, Km13 }

public sealed class DzialoOkretu
{
    public readonly string Nazwa; public readonly TypDziala Typ;
    public readonly W3 Miejsce;                      // układ okrętu: X prawa burta, Y nad wodą, −Z dziób (jak Gra/Okrety.cs)
    public readonly double SrodekDeg, PolDeg;        // sektor ostrzału: środek od dziobu w prawo i połowa szerokości
    public double Az, El;                            // lufa względem okrętu [rad]: azymut od dziobu w prawo, podniesienie
    public bool Ogien;                               // seria trwa (telemetria)
    public int Strzaly;                              // 127 mm: licznik strzałów (błysk i huk u graczy)
    public double Presja;                            // ogień naszych km wokół stanowiska; powyżej 0,8 obsługa kryje się
    public bool Kryje, Zniszczone;
    public double Nieczynne;                         // s: ranni przy dziale, czeka na zmianę obsługi albo otrząsa się po wybuchu
    public int Straty;
    internal double Nastawa, NastDal; internal double Zegar, Blad1, Blad2, Wyprz = 1; internal int Magazynek; internal W3 VOcena; internal bool Sledzi;
    public DzialoOkretu(string nazwa, TypDziala typ, W3 miejsce, double srodek, double pol)
    { Nazwa = nazwa; Typ = typ; Miejsce = miejsce; SrodekDeg = srodek; PolDeg = pol; OdNowa(); }
    public bool Czynne => !Zniszczone && !Kryje && Nieczynne <= 0;
    internal void OdNowa()
    {
        Az = SrodekDeg * Jedn.Deg; El = 0.35; Ogien = Kryje = Zniszczone = Sledzi = false; Presja = Nieczynne = Zegar = Nastawa = 0;
        Strzaly = Straty = 0; Magazynek = ObronaOkretu.Dane(Typ).Magazynek;
    }
}

public sealed class ObronaOkretu
{
    /// <summary>Dane broni: v0 [m/s], strz./s z lufy, magazynek, wymiana [s], lufy, zasięg otwarcia ognia [m], obrót i podniesienie [°/s],
    /// podniesienie maks. [°], rozrzut jednego strzału [rad], co ile smugowy.</summary>
    public readonly record struct DaneBroni(double V0, double Kad, int Magazynek, double Wymiana, int Lufy, double Zasieg, double ObrotDeg, double PodnDeg, double ElMaxDeg, double Rozrzut, int CoSmuga);
    static readonly DaneBroni D127 = new(915, 5 / 60.0, 1, 12.0, 2, 6000, 6, 12, 55, 0.004, 0);
    static readonly DaneBroni D25 = new(900, 220 / 60.0, 15, 3.8, 2, 2200, 18, 12, 85, 0.007, 5);
    static readonly DaneBroni D13 = new(800, 450 / 60.0, 30, 4.0, 1, 1500, 35, 25, 85, 0.006, 4);
    public static DaneBroni Dane(TypDziala t) => t == TypDziala.Dz127 ? D127 : t == TypDziala.Dz25 ? D25 : D13;
    public static RodzajBroni Pocisk(TypDziala t) => t switch { TypDziala.Dz127 => RodzajBroni.Granat127, TypDziala.Dz25 => RodzajBroni.Dzialko25, _ => RodzajBroni.Km132 };

    /// <summary>Mnożnik błędu celowania wszystkich dział (1 = wartość z testu `obrona`; więcej = łatwiej dla nas).</summary>
    public static double Niecelnosc = 1.0;
    // zgadnięte: błąd ustawienia celownika na serię [rad], przybywa z odległością; ocena wyprzedzenia ±; opóźnienie oceny prędkości [s]
    const double BladSerii = 0.025, BladNaKm = 0.0042, BladWyprz = 0.155, TauOceny = 2.2;
    // zgadnięte: granat 127 mm — błąd nastawy całej salwy i każdego zapalnika (część odległości), przygotowanie strzału [s], odłamki
    const double BladNastawy = 0.04, BladZapalnika = 0.03, CzasNastawy = 3.0, ZasiegOdlamkow = 45, OdlamkiK = 1300;
    public const double MinZapalnika = 600;          // m: bliżej granat z zapalnikiem czasowym nie zdąży
    public const double CzasAlarmu = 20;             // s od zauważenia do obsadzenia dział (zgadnięte)
    const double ZasiegWzroku = 9000, NocneMinimum = 700;

    /// <summary>Kadłub okrętu-celu [m]: długość i szerokość typu Kagerō (trafienia, celownik, obraz).</summary>
    public const double Dlugosc = 118.5, Szerokosc = 10.8;

    // miejsca z modelu (kagero.py): z od dziobu − 59,25, wysokość luf nad wodą
    public static DzialoOkretu[] NoweDziala() => new[]
    {
        new DzialoOkretu("działa dziobowe 127 mm", TypDziala.Dz127, new W3(0, 7.63, -37.25), 0, 140),
        new DzialoOkretu("działa rufowe 127 mm", TypDziala.Dz127, new W3(0, 4.66, 40.25), 180, 140),
        new DzialoOkretu("działka 25 mm przy lewej burcie", TypDziala.Dz25, new W3(-2.9, 8.0, -1.95), -75, 95),
        new DzialoOkretu("działka 25 mm przy prawej burcie", TypDziala.Dz25, new W3(2.9, 8.0, -1.95), 75, 95),
        new DzialoOkretu("km 13,2 mm przy lewej burcie", TypDziala.Km13, new W3(-3.35, 9.65, -19.85), -100, 90),
        new DzialoOkretu("km 13,2 mm przy prawej burcie", TypDziala.Km13, new W3(3.35, 9.65, -19.85), 100, 90),
    };
    public const int IleDzial = 6;
    public readonly DzialoOkretu[] Dziala = NoweDziala();

    public bool Zauwazyl { get; private set; }
    public double OdZauwazenia { get; private set; }
    public double OstatniStrzal = -100;              // chwila (zegar obrony) ostatniego strzału dowolnego działa
    public double Czas { get; private set; }
    public int RozprysNr; public W3 RozprysPoz;       // licznik rozprysków 127 mm z ostatnim miejscem (telemetria)
    public bool RozprysTrafil;                        // ten ostatni pękł w naszym samolocie
    public int Granaty, PociskiMale, Rozpryski, OdlamkiWNas, Bezposrednie;
    double zgubiony;
    /// <summary>Granat w locie: wylot, kierunek, prędkość okrętu, czas lotu, nastawa zapalnika [s], ostatnie miejsce.</summary>
    struct Granat { public W3 Skad, Kier, VOkr, P; public double T, Zapalnik; }
    readonly List<Granat> wLocie = new();
    readonly Queue<(W3 Gdzie, bool Trafil)> doPokazania = new();   // telemetria niesie jeden rozprysk, więc salwa wychodzi po kolei
    double odPokazania;
    const double OdstepPokazu = 0.07;                 // s: dwie migawki 30 Hz
    Random los;

    public ObronaOkretu(int ziarno) { los = new Random(ziarno); }
    public void OdNowa(int ziarno)
    {
        los = new Random(ziarno); foreach (var d in Dziala) d.OdNowa();
        Zauwazyl = false; OdZauwazenia = zgubiony = 0; OstatniStrzal = -100; wLocie.Clear(); doPokazania.Clear();
        Granaty = PociskiMale = Rozpryski = OdlamkiWNas = Bezposrednie = 0;
    }
    public bool Strzela => Czas - OstatniStrzal < 8;

    double Gauss() { double u = 1 - los.NextDouble(), v = los.NextDouble(); return Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v); }

    // ---- geometria okrętu (jak Systemy.OdlOkretu): kurs od północy w prawo, −Z = północ ----
    public static W3 DoSwiata(W3 l, double kursDeg)
    { double k = kursDeg * Jedn.Deg, c = Math.Cos(k), s = Math.Sin(k); return new W3(l.X * c - l.Z * s, l.Y, l.X * s + l.Z * c); }
    public static W3 DoOkretu(W3 w, double kursDeg)
    { double k = kursDeg * Jedn.Deg, c = Math.Cos(k), s = Math.Sin(k); return new W3(w.X * c + w.Z * s, w.Y, -w.X * s + w.Z * c); }
    public static W3 Kierunek(double az, double el) => new(Math.Sin(az) * Math.Cos(el), Math.Sin(el), -Math.Cos(az) * Math.Cos(el));
    public static W3 MiejsceDziala(DzialoOkretu d, double celX, double celZ, double kursDeg) => new W3(celX, 0, celZ) + DoSwiata(d.Miejsce, kursDeg);
    static double Zawin(double r) => r - 2 * Math.PI * Math.Round(r / (2 * Math.PI));

    /// <summary>Czas lotu pocisku na odległość d przy oporze ~v².</summary>
    public static double CzasLotu(double d, double v0, double k) => k * d > 3 ? 60 : (Math.Exp(k * d) - 1) / (k * v0);
    /// <summary>Droga pocisku po czasie t przy oporze ~v² (odwrotność CzasLotu).</summary>
    public static double Droga(double t, double v0, double k) => Math.Log(1 + k * v0 * t) / k;
    /// <summary>Lufy stanowiska: rufowe 127 mm to dwie wieże po dwie lufy.</summary>
    public static int IleLuf(DzialoOkretu d) => d.Typ == TypDziala.Dz127 && Math.Abs(d.SrodekDeg) > 90 ? 4 : Dane(d.Typ).Lufy;
    static double OporK(TypDziala t) => 1.2 * Sim.Pocisk.OporPrzezRho(Pocisk(t));

    /// <summary>Krok obrony. Nowe pociski małego kalibru dokłada do strzaly, rozpryski do rozpryski (miejsce w świecie).
    /// trafia: czy odcinek lotu granatu przecina nasz samolot i gdzie (null = nie sprawdzaj).</summary>
    public void Krok(double dt, W3 okret, double kursDeg, double wezly, double tonie, W3 cel, W3 vCelu, double zasiegWidzenia, List<Pocisk> strzaly, List<(W3 Gdzie, W3 Kier, bool Trafil)> rozpryski, Func<W3, W3, W3?>? trafia = null)
    {
        Czas += dt;
        for (int i = wLocie.Count - 1; i >= 0; i--)
        {
            var g = wLocie[i]; var a = g.P; g.T += dt;
            double t = Math.Min(g.T, g.Zapalnik);
            g.P = g.Skad + g.Kier * Droga(t, D127.V0, OporK(TypDziala.Dz127)) + g.VOkr * t - new W3(0, 4.9 * t * t, 0);
            var wNas = trafia != null && (g.P - cel).Dl < 40 ? trafia(a, g.P) : null;
            if (wNas == null && g.T < g.Zapalnik && g.P.Y > 0) { wLocie[i] = g; continue; }
            wLocie.RemoveAt(i); Rozpryski++;
            if (g.P.Y < 0) g.P.Y = 0;                 // wpadł do wody: wybuch tuż pod powierzchnią
            var gdzie = wNas ?? g.P;
            if (wNas != null) Bezposrednie++;
            rozpryski.Add((gdzie, (g.P - a).Norm(), wNas != null)); doPokazania.Enqueue((gdzie, wNas != null));
        }
        if ((odPokazania -= dt) <= 0 && doPokazania.TryDequeue(out var pokaz))
        { RozprysNr++; RozprysPoz = pokaz.Gdzie; RozprysTrafil = pokaz.Trafil; odPokazania = OdstepPokazu; }
        double odlOkr = (cel - okret).Dl;
        double widzi = Math.Max(NocneMinimum, Math.Min(ZasiegWzroku, zasiegWidzenia));
        if (odlOkr < widzi) { Zauwazyl = true; zgubiony = 0; }
        else if (Zauwazyl && odlOkr > 1.2 * widzi && (zgubiony += dt) > 15) { Zauwazyl = false; OdZauwazenia = CzasAlarmu * 0.7; }   // obsługa zostaje przy działach
        if (Zauwazyl) OdZauwazenia += dt;
        var vOkretu = DoSwiata(new W3(0, 0, -wezly * Jedn.Kt), kursDeg);
        for (int i = 0; i < Dziala.Length; i++) KrokDziala(dt, Dziala[i], tonie > 0.03 + 0.03 * i, okret, kursDeg, vOkretu, cel, vCelu, strzaly);
    }

    void KrokDziala(double dt, DzialoOkretu d, bool opuszczone, W3 okret, double kursDeg, W3 vOkretu, W3 cel, W3 vCelu, List<Pocisk> strzaly)
    {
        d.Ogien = false;
        d.Presja *= Math.Exp(-dt / 4);
        if (d.Kryje ? d.Presja < 0.35 : d.Presja > 0.8) d.Kryje = !d.Kryje;
        d.Nieczynne = Math.Max(0, d.Nieczynne - dt);
        if (d.Zegar > 0) d.Zegar -= dt;
        if (opuszczone || !d.Czynne || !Zauwazyl || OdZauwazenia < CzasAlarmu) { d.Sledzi = false; d.Nastawa = 0; return; }
        var b = Dane(d.Typ);
        var skad = okret + DoSwiata(d.Miejsce, kursDeg);
        if (d.Nastawa > 0)
        {   // zapalniki nastawiane, lufy stoją na wyliczonym kierunku; potem salwa ze wszystkich luf stanowiska
            if ((d.Nastawa -= dt) <= 0) Salwa(d, skad, kursDeg, vOkretu, b);
            return;
        }
        var rel = cel - skad; double odl = rel.Dl;
        if (odl > b.Zasieg * 1.15 || odl < 15) { d.Sledzi = false; return; }
        if (!d.Sledzi) { d.Sledzi = true; d.VOcena = vCelu * 0.8; NowyBlad(d, odl, true); }
        d.VOcena += (vCelu - d.VOcena) * Math.Min(1, dt / TauOceny);

        // punkt spotkania: gdzie samolot będzie, jeśli poleci dalej tak samo
        double k = OporK(d.Typ), nast = d.Typ == TypDziala.Dz127 ? CzasNastawy : 0, t = CzasLotu(odl, b.V0, k);
        W3 punkt = rel;
        for (int i = 0; i < 3; i++) { punkt = rel + (d.VOcena - vOkretu) * ((t + nast) * d.Wyprz); t = CzasLotu(punkt.Dl, b.V0, k); }
        double dal = punkt.Dl;
        var lok = DoOkretu((punkt + new W3(0, 4.9 * t * t, 0)).Norm(), kursDeg);
        double azC = Math.Atan2(lok.X, -lok.Z) + d.Blad1, elC = Math.Asin(Math.Clamp(lok.Y, -1, 1)) + d.Blad2;
        double wSekt = Zawin(azC - d.SrodekDeg * Jedn.Deg), pol = d.PolDeg * Jedn.Deg;
        bool wPolu = Math.Abs(wSekt) < pol && elC > -5 * Jedn.Deg && elC < b.ElMaxDeg * Jedn.Deg;
        // obrót nie przechodzi przez nadbudówkę: liczy się droga wewnątrz sektora
        double azL = Zawin(d.Az - d.SrodekDeg * Jedn.Deg), cz = Math.Clamp(wSekt, -pol, pol);
        double daz = cz - azL, elK = Math.Clamp(elC, -5 * Jedn.Deg, b.ElMaxDeg * Jedn.Deg), del = elK - d.El;
        double mA = b.ObrotDeg * Jedn.Deg * dt, mE = b.PodnDeg * Jedn.Deg * dt;
        d.Az = Zawin(d.Az + Math.Clamp(daz, -mA, mA)); d.El += Math.Clamp(del, -mE, mE);
        bool wycelowane = wPolu && Math.Abs(daz) * Math.Cos(elK) < 0.03 && Math.Abs(del) < 0.03;

        if (d.Typ == TypDziala.Dz127)
        {
            if (!wycelowane || d.Zegar > 0 || dal < MinZapalnika || dal > b.Zasieg) return;
            d.Zegar = b.Wymiana * (0.9 + 0.3 * los.NextDouble()) * (1 + d.Presja);
            // Blad1/Blad2 siedzą już w kierunku lufy; punkt spotkania liczony o CzasNastawy dalej, bo salwa padnie po nastawieniu zapalników
            d.NastDal = dal * (1 + BladNastawy * Niecelnosc * Gauss()); d.Nastawa = CzasNastawy;
            return;
        }
        if (d.Magazynek <= 0)
        {
            if (d.Zegar > 0) return;
            d.Magazynek = b.Magazynek; NowyBlad(d, dal, false);
        }
        if (!wycelowane || dal > b.Zasieg) return;
        d.Ogien = true; OstatniStrzal = Czas;
        while (d.Zegar <= 0 && d.Magazynek > 0)
        {
            d.Zegar += 1 / b.Kad; d.Magazynek--;
            for (int l = 0; l < b.Lufy; l++)
            {
                var kier = DoSwiata(Kierunek(d.Az + Gauss() * b.Rozrzut / Math.Max(0.3, Math.Cos(d.El)), d.El + Gauss() * b.Rozrzut), kursDeg);
                strzaly.Add(new Pocisk { P = skad + kier * 2, V = vOkretu + kier * b.V0, Bron = BronOkretu, Rodzaj = (byte)Pocisk(d.Typ) });
                PociskiMale++;
            }
        }
        if (d.Magazynek <= 0) d.Zegar = b.Wymiana * (0.85 + 0.4 * los.NextDouble()) * (1 + d.Presja);
    }

    void Salwa(DzialoOkretu d, W3 skad, double kursDeg, W3 vOkretu, in DaneBroni b)
    {
        for (int l = IleLuf(d); l > 0; l--)
        {
            var kier = DoSwiata(Kierunek(d.Az + Gauss() * b.Rozrzut, d.El + Gauss() * b.Rozrzut), kursDeg);
            double dal = Math.Max(MinZapalnika * 0.7, d.NastDal * (1 + BladZapalnika * Niecelnosc * Gauss()));
            wLocie.Add(new Granat { Skad = skad, P = skad, Kier = kier, VOkr = vOkretu, Zapalnik = CzasLotu(dal, b.V0, OporK(d.Typ)) });
            Granaty++;
        }
        d.Strzaly++; OstatniStrzal = Czas; NowyBlad(d, d.NastDal, false);
    }

    public const int BronOkretu = 200;               // Pocisk.Bron od okrętu (100+ = myśliwce)

    void NowyBlad(DzialoOkretu d, double odl, bool pierwszy)
    {   // kolejne serie poprawia po smugach i rozpryskach: połowa starego błędu zostaje, nowa część mniejsza
        double sg = (BladSerii + BladNaKm * odl / 1000) * Niecelnosc * (1 + 1.5 * d.Presja), st = pierwszy ? 0 : 0.5, n = pierwszy ? 1.3 : 0.8;
        d.Blad1 = st * d.Blad1 + n * sg * Gauss(); d.Blad2 = st * d.Blad2 + n * sg * Gauss();
        d.Wyprz = 1 + st * (d.Wyprz - 1) + n * BladWyprz * Niecelnosc * Gauss();
    }

    /// <summary>Ilu odłamków granatu 127 mm spodziewać się w samolocie przy wybuchu w odległości d (zgadnięte: ok. 1300/d², do 45 m).</summary>
    public int IleOdlamkow(double d)
    {
        if (d > ZasiegOdlamkow) return 0;
        double sr = Math.Min(9, OdlamkiK / Math.Max(1, d * d)), p = Math.Exp(-sr), u = los.NextDouble(); int n = 0;
        for (double s = p; u > s && n < 14; s += p) p *= sr / ++n;
        OdlamkiWNas += n;
        return n;
    }

    /// <summary>Nasz pocisk .50 uderzył w okręt. Zwraca meldunek, gdy działo zamilkło.</summary>
    public string? Ostrzal(W3 gdzie, W3 okret, double kursDeg)
    {
        string? m = null;
        foreach (var d in Dziala)
        {
            if (d.Zniszczone) continue;
            double r = (okret + DoSwiata(d.Miejsce, kursDeg) - gdzie).Dl;
            d.Presja = Math.Min(2, d.Presja + (r < 7 ? 0.12 : 0.01));
            if (r > 4 || d.Nieczynne > 0 || los.NextDouble() > 0.06) continue;
            d.Straty++; d.Nieczynne = 40;
            if (d.Straty >= 3) d.Zniszczone = true;
            m = d.Zniszczone ? $"Okręt: {d.Nazwa} — zniszczone!" : $"Okręt: {d.Nazwa} — obsługa trafiona, na chwilę milczy.";
        }
        return m;
    }

    /// <summary>Bomba albo torpeda: niszczy działa blisko wybuchu, resztę obsługi na chwilę ogłusza albo zalewa.</summary>
    public string? Wybuch(W3 gdzie, W3 okret, double kursDeg, bool wOkret, bool torpeda)
    {
        string? m = null;
        foreach (var d in Dziala)
        {
            double r = (okret + DoSwiata(d.Miejsce, kursDeg) - gdzie).Dl;
            if (wOkret && r < (torpeda ? 14 : 20) && !d.Zniszczone) { d.Zniszczone = true; m = m == null ? d.Nazwa : m + ", " + d.Nazwa; }
            double ogl = wOkret ? torpeda ? 20 : 12 : r < 60 ? 5 : 0;
            d.Nieczynne = Math.Max(d.Nieczynne, ogl);
        }
        return m == null ? null : $"Okręt: wybuch zniszczył {m}!";
    }
}

public partial class Systemy
{
    /// <summary>Testy innych rzeczy przy okręcie wyłączają jego obronę.</summary>
    public static bool ObronaWlaczona = true;
    public readonly ObronaOkretu Obrona = new((ZiarnoWrogow ?? Environment.TickCount) ^ 0x7A3);
    public int TrafienZOkretu;
    Misja? misjaObrony;
    readonly List<Pocisk> strzalyOkretu = new();
    readonly List<(W3 Gdzie, W3 Kier, bool Trafil)> rozpryskiOkretu = new();
    bool okretStrzelal, okretSmugi, blisko127;
    /// <summary>Cel zastępczy dla botów strzelców: czynne działo okrętu (BotStrzelca zna tylko myśliwce, używa miejsca i prędkości).</summary>
    readonly Mysliwiec[] celNaOkrecie = { new(1, 0) };
    /// <summary>Do czego strzelają boty: myśliwce, a gdy ich nie ma, okręt, który do nas strzela albo który atakujemy.</summary>
    public Mysliwiec[] CeleStrzelcow => WrogJest || celNaOkrecie[0].Etap == EtapWroga.Brak ? Wrogowie : celNaOkrecie;

    void ObronaOdNowa()
    {
        Obrona.OdNowa(ZiarnoWrogow is int z ? z ^ 0x7A3 : Environment.TickCount ^ 0x7A3);
        TrafienZOkretu = 0; okretStrzelal = okretSmugi = blisko127 = false; misjaObrony = Misja;
        celNaOkrecie[0].Etap = EtapWroga.Brak;
    }

    /// <summary>Okręt nieprzyjaciela prowadzi teraz ogień do nas.</summary>
    public bool OkretStrzela(Samolot s) => Obrona.Strzela && CelTonie < 1 && Misja.OdlCelu(s.Poz) < 14000;

    void KrokObrony(double dt, Samolot s)
    {
        if (misjaObrony != Misja) ObronaOdNowa();
        var okret = new W3(Misja.CelX, 0, Misja.CelZ);
        celNaOkrecie[0].Etap = EtapWroga.Brak;
        double odl = (s.Poz - okret).Dl;
        if (!ObronaWlaczona || CelTonie >= 1 || odl > 14000) return;
        strzalyOkretu.Clear(); rozpryskiOkretu.Clear();
        double widzi = Pogoda.ZasiegObserwacji(s.Poz, s.Czas, Zegar, 9000);
        Obrona.Krok(dt, okret, Misja.CelKursDeg, Misja.CelKt, CelTonie, s.Poz, s.V, widzi, strzalyOkretu, rozpryskiOkretu, (a, b) => TrafiaNas(s, a, b, out var m) ? s.Poz + s.Q.Obroc(m - s.SrodekMasyModelu) : null);
        pociskiWroga.AddRange(strzalyOkretu);
        foreach (var g in rozpryskiOkretu) { if (g.Trafil) BezposrednieTrafienie127(s, g.Gdzie, g.Kier); else Rozprysk(s, g.Gdzie); }

        if (!okretStrzelal && Obrona.Strzela)
        {
            okretStrzelal = true;
            Meldunki.Add($"Okręt strzela do nas! {odl / 1852:F1} Mm. " + (Misja.AtakTrwa ? "Piloci: zmieniać kurs i wysokość aż do celowania. Strzelcy: ogień po działach okrętu."
                : "Czarne obłoczki to działa 127 mm: zmieniać kurs i wysokość, do rozkazu ataku trzymać się dalej niż 4 Mm."));
        }
        if (!okretSmugi && strzalyOkretu.Count > 0)
        { okretSmugi = true; Meldunki.Add("Smugi z okrętu, działka 25 mm! Nie lecieć prosto dłużej niż trzeba. Dziób i burty: ogień po działach."); }
        // boty: najbliższe czynne działo
        if (odl < 1500 && CelTonie < 0.1 && (Misja.AtakTrwa || Obrona.Strzela))
        {
            double best = double.MaxValue; var c = celNaOkrecie[0];
            foreach (var d in Obrona.Dziala)
            {
                if (d.Zniszczone) continue;
                var p = ObronaOkretu.MiejsceDziala(d, okret.X, okret.Z, Misja.CelKursDeg);
                double r = (p - s.Poz).Dl;
                if (r < best) { best = r; c.P = p; c.Etap = EtapWroga.Ustawienie; }
            }
            c.Vw = ObronaOkretu.DoSwiata(new W3(0, 0, -Misja.CelKt * Jedn.Kt), Misja.CelKursDeg);
        }
    }

    /// <summary>Granat 127 mm rozprysnął się w g (świat): odłamki w samolocie i szarpnięcie z bliska.</summary>
    void Rozprysk(Samolot s, W3 g)
    {
        double d = (g - s.Poz).Dl;
        if (d < 150 && !blisko127) { blisko127 = true; Meldunki.Add("Rozpryski tuż przy nas! Uskok w bok albo w dół!"); }
        if (d > 80) return;
        double sz = 0.10 * (1 - d / 80);             // rad/s (zgadnięte): podrzut od podmuchu
        s.Om += new W3((los.NextDouble() - 0.5) * sz, (los.NextDouble() - 0.5) * sz, (los.NextDouble() - 0.5) * 2 * sz);
        int ile = Obrona.IleOdlamkow(d);
        for (int i = 0; i < ile; i++)
        {
            // odłamek leci w przypadkowe miejsce płatowca: kadłub, skrzydło, gondola albo usterzenie
            double u = los.NextDouble(), a = los.NextDouble(), b = los.NextDouble() * 2 - 1;
            var m = u < 0.45 ? new W3(b, 0.8 + 3 * los.NextDouble(), 1.5 + 18 * a)
                  : u < 0.82 ? new W3(b * 16, 4.8, 8 + a)
                  : u < 0.92 ? new W3((b < 0 ? -1 : 1) * 3.59, 4.3, 6 + 3 * a) : new W3(b * 4, 4.7, 22.5);
            var cel = PunktModelu(s, m);
            var kier = (cel - g).Norm();
            if (TrafiaNas(s, g, cel + kier * 2, out var gdzie)) TrafZOkretu(s, gdzie, s.Q.OdwrocObroc(kier), RodzajBroni.Odlamek);
        }
    }

    /// <summary>Granat 127 mm (23 kg, ok. 2 kg materiału wybuchowego) pękł w samolocie: jeden wystarcza. Skrzydło odpada i pali się silnik,
    /// w ogonie znika usterzenie, w kadłubie puszcza wszystko naraz. Zgadnięte: że wybucha zawsze (prawdziwy, z samym zapalnikiem czasowym, mógł
    /// przelecieć na wylot, jak pocisk 5-calowy w kadłubie PBM w kwietniu 1945) i podział skutków.</summary>
    public void BezposrednieTrafienie127(Samolot s, W3 swiat, W3 kier)
    {
        var g = s.Q.OdwrocObroc(swiat - s.Poz) + s.SrodekMasyModelu; var k = s.Q.OdwrocObroc(kier);
        TrafZOkretu(s, g, k, RodzajBroni.Dzialko25);
        s.Om += new W3((los.NextDouble() - 0.5) * 0.8, (los.NextDouble() - 0.5) * 0.4, (g.X < 0 ? -1 : 1) * 0.4);
        int st = g.X < 0 ? 0 : 1;
        bool ogon = g.Z > 17, kadlub = !ogon && Math.Abs(g.X) < 1.3;
        if (ogon || kadlub) { s.UrwijPoziom(0); s.UrwijPoziom(1); }   // razem ze statecznikami pionowymi
        if (!ogon)
        {
            s.Urwij(st, Math.Abs(g.X) < 4.6);   // przy kadłubie i gondoli odpada całe skrzydło, dalej połówka
            Wywolaj(st == 0 ? Awaria.PozarSilnikaL : Awaria.PozarSilnikaP, s);
            if (kadlub) Wywolaj(st == 0 ? Awaria.PozarSilnikaP : Awaria.PozarSilnikaL, s);
        }
        Meldunki.Add("BEZPOŚREDNIE TRAFIENIE 127 mm! " + (ogon ? "Ogon rozbity, stery nie działają!" : kadlub ? "Samolot się rozpada!" : $"{(st == 0 ? "Lewe" : "Prawe")} skrzydło odpadło!"));
    }

    void TrafZOkretu(Samolot s, W3 gdzie, W3 kier, RodzajBroni r)
    {
        TrafienZOkretu++;
        Postrzal(s, gdzie, r); TrafienieWnetrza(s, gdzie, kier, r);
    }

    /// <summary>Host: pocisk naszego km uderzył w okręt nieprzyjaciela (Gra/Strzelanie.cs).</summary>
    public void OstrzalOkretu(W3 gdzie)
    {
        if (CelTonie > 0.3 || OdlOkretu(gdzie, Misja.CelX, Misja.CelZ, Misja.CelKursDeg, ObronaOkretu.Dlugosc, ObronaOkretu.Szerokosc) > 5) return;
        if (Obrona.Ostrzal(gdzie, new W3(Misja.CelX, 0, Misja.CelZ), Misja.CelKursDeg) is string m) Meldunki.Add(m);
    }
}
