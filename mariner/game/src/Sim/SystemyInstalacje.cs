// Instalacje w samolocie trafiane pociskami (liczy host): linki sterów, przewody paliwa i oleju, wiązki elektryczne,
// kable zasilania wieżyczek. Każda instalacja to kilka pudełek w układzie modelu (X prawo, Y od stępki, Z od nosa do tyłu)
// z wytrzymałością 0..1. Pocisk 7,7 mm po przebiciu poszycia leci dalej przez wnętrze (do 2,5 m), 20 mm wybucha tuż za
// poszyciem i siecze odłamkami (kula 0,7 m). Skutki idą przez istniejące systemy (stery, paliwo, prądnice, radio, radar,
// wieżyczki); naprawy w locie robi każdy z załogi stojący przy uszkodzeniu (zwykle mechanik), klawisz J (Gra/GraNaprawa.cs, Sim/NaprawaReczna.cs).
// Uszkodzony odcinek widać na ścianie w najbliższym z miejsc Punkty (Gra/UszkodzeniaWnetrza.cs), tam też się go naprawia.
// Przebiegi są PRZYPUSZCZALNE (AN 01-35ED-1 nie podaje tras), dobrane tak, by miały sens w naszym wnętrzu.
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public enum StanInstalacji { Sprawna, Uszkodzona, Przerwana }

public sealed class Instalacja
{
    public string Id = "", Nazwa = "";
    public (W3 Min, W3 Max)[] Pudla = Array.Empty<(W3, W3)>();
    public double Gestosc = 0.5;          // szansa, że przejście przez pudełko faktycznie trafia (rura/linka to mały cel)
    public double CzasNaprawy = 30;       // s
    public double Odpornosc = 1;          // mnożnik ubytku życia: linki stalowe 7×19 znoszą przestrzał i draśnięcia
    public double OdpornoscDzialko = 1;   // to samo dla odłamków 20 mm
    public string JakNaprawic = "";
    public double Zycie = 1;
    public W3 Miejsce;                    // ostatnie trafienie (układ modelu)
    public int Lata;                      // ile razy łatana
    public StanInstalacji Stan => Zycie <= 0 ? StanInstalacji.Przerwana : Zycie < 0.7 ? StanInstalacji.Uszkodzona : StanInstalacji.Sprawna;

    /// <summary>Dostępne odcinki trasy: punkt na ścianie i prostopadła do niej (do środka kadłuba), układ modelu.
    /// Wybrane na siatce wnętrza: goła ściana widoczna z przejścia, bez mebli przed nią.</summary>
    public (W3 P, W3 N)[] Punkty = Array.Empty<(W3, W3)>();
    public CoNaprawiam Rodzaj => Id.StartsWith("LINKA") ? CoNaprawiam.Linka : Id.StartsWith("PALIWO") || Id.StartsWith("OLEJ") ? CoNaprawiam.Rura : CoNaprawiam.Przewody;

    /// <summary>Odcinek na ścianie, przy którym widać i naprawia się uszkodzenie: najbliższy trafieniu; null — nieosiągalne w locie.</summary>
    public (W3 P, W3 N)? Odcinek()
    {
        if (Punkty.Length == 0 || Miejsce.Y > 3.6 && Math.Abs(Miejsce.X) > 3.6) return null;   // w skrzydle za gondolą nie ma dojścia
        var best = Punkty[0];
        foreach (var p in Punkty) if (Math.Abs(p.P.Z - Miejsce.Z) < Math.Abs(best.P.Z - Miejsce.Z)) best = p;
        return best;
    }

    /// <summary>Gdzie trzeba sięgnąć, żeby naprawić (układ modelu), albo null — nieosiągalne w locie.</summary>
    public W3? MiejscePracy() => Odcinek() is var (p, n) ? p + n * 0.2 : null;
}

public partial class Systemy
{
    /// <summary>Miejsce na burcie albo ściance: prostopadła w stronę osi kadłuba.</summary>
    static (W3 P, W3 N) Sc(double x, double y, double z) => (new W3(x, y, z), new W3(-Math.Sign(x), 0, 0));
    static (W3, W3) P(double x0, double y0, double z0, double x1, double y1, double z1) => (new W3(x0, y0, z0), new W3(x1, y1, z1));

    public readonly Instalacja[] Instalacje =
    {
        new() { Id = "LINKA_WYS", Nazwa = "linka steru wysokości", Gestosc = 0.35, Odpornosc = 0.3, OdpornoscDzialko = 0.7, CzasNaprawy = 40,
            JakNaprawic = "zacisk linki + napięcie", Punkty = new[] { Sc(-1.215, 2.62, 8.35), Sc(-1.174, 2.62, 12.55), Sc(-1.115, 2.6, 15.85), Sc(-0.756, 3.7, 19.3) },
            Pudla = new[] { P(-0.98, 2.6, 4.2, -0.72, 3.05, 18.0), P(-0.7, 3.1, 18.0, -0.45, 4.2, 22.6) } },
        new() { Id = "LINKA_KIER", Nazwa = "linka steru kierunku", Gestosc = 0.35, Odpornosc = 0.3, OdpornoscDzialko = 0.7, CzasNaprawy = 40,
            JakNaprawic = "zacisk linki + napięcie", Punkty = new[] { Sc(1.215, 2.62, 8.35), Sc(1.172, 2.62, 12.55), Sc(1.115, 2.6, 15.85), Sc(0.756, 3.7, 19.3) },
            Pudla = new[] { P(0.72, 2.6, 4.2, 0.98, 3.05, 18.0), P(0.45, 3.1, 18.0, 0.7, 4.2, 22.6) } },
        new() { Id = "LINKA_LOT", Nazwa = "linka lotek", Gestosc = 0.15, Odpornosc = 0.3, OdpornoscDzialko = 0.7,   // trasa przez całe skrzydło = duży obrys, sama linka cienka
            CzasNaprawy = 40, JakNaprawic = "zacisk linki + napięcie",
            Punkty = new[] { Sc(0.45, 2.65, 7.55) },
            Pudla = new[] { P(-0.25, 2.85, 3.6, 0.25, 3.15, 7.9), P(-17.5, 4.1, 9.0, -1.0, 5.7, 9.6), P(1.0, 4.1, 9.0, 17.5, 5.7, 9.6) } },
        new() { Id = "PALIWO_L", Nazwa = "przewód paliwa lewego silnika", Gestosc = 0.5, CzasNaprawy = 35,
            JakNaprawic = "taśma + opaska, zawór silnika na OFF na czas pracy", Punkty = new[] { Sc(-1.22, 2.6, 7.55) },
            Pudla = new[] { P(-3.7, 2.4, 7.0, -0.6, 5.2, 7.8) } },
        new() { Id = "PALIWO_P", Nazwa = "przewód paliwa prawego silnika", Gestosc = 0.5, CzasNaprawy = 35,
            JakNaprawic = "taśma + opaska, zawór silnika na OFF na czas pracy", Punkty = new[] { Sc(0.45, 2.15, 7.55) },
            Pudla = new[] { P(0.6, 2.4, 7.0, 3.7, 5.2, 7.8) } },
        new() { Id = "OLEJ_L", Nazwa = "przewód oleju lewego silnika", Gestosc = 0.55, CzasNaprawy = 0,
            JakNaprawic = "w gondoli — nie do naprawy w locie", Pudla = new[] { P(-4.25, 3.8, 7.3, -2.95, 4.9, 9.1) } },
        new() { Id = "OLEJ_P", Nazwa = "przewód oleju prawego silnika", Gestosc = 0.55, CzasNaprawy = 0,
            JakNaprawic = "w gondoli — nie do naprawy w locie", Pudla = new[] { P(2.95, 3.8, 7.3, 4.25, 4.9, 9.1) } },
        new() { Id = "WIAZKA_L", Nazwa = "wiązka prądnicy lewej", Gestosc = 0.5, CzasNaprawy = 25,
            JakNaprawic = "połączenie żył, taśma", Punkty = new[] { Sc(-1.21, 2.62, 9.0) },
            Pudla = new[] { P(-3.7, 2.9, 8.1, -0.8, 4.8, 8.7) } },
        new() { Id = "WIAZKA_P", Nazwa = "wiązka prądnicy prawej", Gestosc = 0.5, CzasNaprawy = 25,
            JakNaprawic = "połączenie żył, taśma", Punkty = new[] { Sc(1.21, 2.62, 9.0) },
            Pudla = new[] { P(0.8, 2.9, 8.1, 3.7, 4.8, 8.7) } },
        new() { Id = "WIAZKA_KAD", Nazwa = "główna wiązka kadłuba (radio, radar, tył)", Gestosc = 0.5, CzasNaprawy = 30,
            JakNaprawic = "połączenie żył, taśma", Punkty = new[] { Sc(0.45, 1.65, 7.55), Sc(1.173, 1.6, 12.6) },
            Pudla = new[] { P(0.9, 1.05, 3.0, 1.2, 1.5, 16.5) } },
        new() { Id = "KABEL_BOW", Nazwa = "kabel wieżyczki dziobowej", Gestosc = 0.5, CzasNaprawy = 20,
            JakNaprawic = "połączenie żył, taśma", Punkty = new[] { Sc(-1.08, 1.75, 2.45) },
            Pudla = new[] { P(-0.35, 1.3, 0.6, 0.35, 2.4, 2.8) } },
        new() { Id = "KABEL_DORSAL", Nazwa = "kabel wieżyczki grzbietowej", Gestosc = 0.5, CzasNaprawy = 20,
            JakNaprawic = "połączenie żył, taśma", Punkty = new[] { Sc(1.153, 2.6, 13.35) },
            Pudla = new[] { P(-0.35, 2.9, 12.0, 0.35, 3.5, 15.0) } },
        new() { Id = "KABEL_TAIL", Nazwa = "kabel wieżyczki ogonowej", Gestosc = 0.5, CzasNaprawy = 20,
            JakNaprawic = "połączenie żył, taśma", Punkty = new[] { Sc(-1.09, 2.62, 17.2), Sc(-0.7, 3.95, 20.2) },
            Pudla = new[] { P(-0.35, 2.0, 16.5, 0.35, 3.2, 20.0), P(-0.3, 3.0, 20.0, 0.3, 4.4, 23.2) } },
    };

    public int Instalacja(string id) { for (int i = 0; i < Instalacje.Length; i++) if (Instalacje[i].Id == id) return i; return -1; }
    public bool Przerwana(string id) => Instalacje[Instalacja(id)].Stan == StanInstalacji.Przerwana;
    public double ZycieInst(string id) => Instalacje[Instalacja(id)].Zycie;

    /// <summary>Wieżyczka ma prąd (BOW / DORSAL / TAIL); km burtowe są ręczne.</summary>
    public bool WiezaZasilana(string g) => g switch
    {
        "BOW" => !Przerwana("KABEL_BOW") && W("FE_SZ_BOW") && K.Wl(Kabina.I("BOM_JB_WIEZYCZKA")),   // MAIN BUS 1; skrzynka na wrędze 5
        "DORSAL" => !Przerwana("KABEL_DORSAL") && !Przerwana("WIAZKA_KAD") && W("FE_SZ_DECK"),       // MAIN BUS 2 i 3
        "TAIL" => !Przerwana("KABEL_TAIL") && !Przerwana("WIAZKA_KAD") && W("FE_SZ_TAIL"),
        _ => true,
    };

    /// <summary>Trafienia do narysowania (układ modelu): wlot pocisku, kierunek, rodzaj broni. Gra (host) zabiera i robi dziury.</summary>
    public readonly List<(W3 Wlot, W3 Kier, RodzajBroni R)> NoweTrafienia = new();
    /// <summary>Miejsca trafień (układ modelu) dla emocji załogi; EmocjeZalogi.Krok zabiera.</summary>
    public readonly List<W3> Huki = new();
    public static double SzansaPocisku = 0.08, SzansaOdlamkow = 0.3;    // × Gestosc (kalibracja: test wrog)
    readonly HashSet<Awaria> zInstalacji = new();
    Random losInst = new(91);
    /// <summary>Testy: inne losowanie skutków trafień.</summary>
    internal void Losuj(int ziarno) => losInst = new Random(ziarno);

    /// <summary>Sprzęt pod napięciem, który zapala się od przestrzelenia (obrys w modelu): indeks w MiejscaPozaru.</summary>
    static readonly (int Miejsce, W3 Mn, W3 Mx)[] SprzetPalny =
    {
        (0, new W3(0.10, 2.65, 6.65), new W3(1.15, 4.05, 7.10)),     // tablica mechanika
        (1, new W3(0.70, 2.30, 5.40), new W3(1.23, 3.24, 6.00)),     // GO-9
        (5, new W3(-0.95, 2.35, 4.05), new W3(-0.43, 3.33, 4.75)),   // radar
    };
    public static double SzansaPozaruSprzetu = 0.12, SzansaPozaruPrzewodu = 0.06;   // × siła pocisku (7,7 mm 0,35; 20 mm 1,4); dobrane tak, żeby pożarów na trafienie kadłuba było tyle co wcześniej (0,5 % i 2 %)

    /// <summary>Miejsce pożaru dla przestrzelonej instalacji albo −1 (linki się nie palą, a w skrzydle nikt nie ugasi).</summary>
    static int MiejsceZInstalacji(string id, W3 gdzie) => id switch
    {
        "PALIWO_L" when Math.Abs(gdzie.X) < 1.4 => 2,
        "PALIWO_P" when Math.Abs(gdzie.X) < 1.4 => 4,
        "WIAZKA_KAD" when gdzie.Z > 10 => 3,
        _ => -1,
    };

    void MozeZapalic(int miejsce, double szansa)
    {
        if (PozarMiejsce < 0 && ZrodloOgnia(miejsce) && losInst.NextDouble() < szansa) ZapalKadlub(miejsce);
    }

    /// <summary>Pocisk przebił poszycie w g (układ modelu), lecąc w kierunku kier: co dostało we wnętrzu.</summary>
    internal void TrafienieWnetrza(Samolot s, W3 g, W3 kier, RodzajBroni r)
    {
        if (NoweTrafienia.Count < 256) NoweTrafienia.Add((g, kier, r));
        if (Huki.Count < 64) Huki.Add(g);
        bool dzialko = Bronie.Skutek(r) == RodzajBroni.Dzialko20;
        var o = Bronie.Obrazenia(r);
        double sila = o.Sila * MnoznikObrazen;
        double lot = Pancerz.Dokad(g, kier, dzialko ? 1.0 : 2.5, r, out var plyta);   // płyta na torze: dalej pocisk nie leci
        if (plyta != null && !dzialko) Melduj("pancerz", $"Brzęk! Płyta {plyta} zatrzymała pocisk.", 20);
        TrafienieZbiornikow(g, kier, lot, r);   // SystemyZbiorniki.cs
        foreach (var (m, mn, mx) in SprzetPalny)
            if (OdcinekPudlo(g, g + kier * lot, mn, mx, out _)) MozeZapalic(m, SzansaPozaruSprzetu * sila);
        foreach (var (co, mn, mx) in SprzetPsuty)
        {
            bool trafiony = OdcinekPudlo(g, g + kier * lot, mn, mx, out _) || dzialko && Odlamki(g + kier * 0.15, mn, mx, o.Zasieg, out _);
            if (trafiony && losInst.NextDouble() < SzansaZepsucia * sila) ZepsujSprzet(co, dzialko, s);
        }
        foreach (var ins in Instalacje)
        {
            bool trafia = false; W3 gdzie = g;
            foreach (var (mn, mx) in ins.Pudla)
            {
                if (dzialko)
                {   // wybuch 0,15 m za poszyciem, odłamki do 0,7 m (20 mm) albo 0,9 m (25 mm)
                    if (Odlamki(g + kier * 0.15, mn, mx, o.Zasieg, out var najb)) { trafia = true; gdzie = najb; }
                }
                else if (OdcinekPudlo(g, g + kier * lot, mn, mx, out var t)) { trafia = true; gdzie = g + kier * (lot * t); }
                if (trafia) break;
            }
            // pudełko to obrys trasy, rura/linka/wiązka zajmuje z niego mały ułamek: szansa realnego trafienia
            if (!trafia || losInst.NextDouble() > ins.Gestosc * (dzialko ? SzansaOdlamkow : SzansaPocisku) * o.Szansa * MnoznikObrazen) continue;
            var przed = ins.Stan;
            ins.Zycie = Math.Max(0, ins.Zycie - o.Instalacja * (dzialko ? ins.OdpornoscDzialko : ins.Odpornosc) * (0.6 + 0.8 * losInst.NextDouble()));
            ins.Miejsce = gdzie;
            if (ins.Stan != przed)
                Meldunki.Add(ins.Stan == StanInstalacji.Przerwana ? $"Przerwane: {ins.Nazwa}!" : $"Uszkodzone: {ins.Nazwa}.");
            if (MiejsceZInstalacji(ins.Id, gdzie) is >= 0 and var mp) MozeZapalic(mp, SzansaPozaruPrzewodu * sila * (mp is 2 or 4 ? Co2Mnoznik : 1));
        }
        SkutkiInstalacji(s);
    }

    /// <summary>Płyty pancerne; Gra (host) obraca te z wieżyczek.</summary>
    public readonly Pancerz Pancerz = new();

    /// <summary>Odłamki z wybuchu w c sięgają pudełka (i nie zasłania go płyta)? najb = najbliższe miejsce pudełka.</summary>
    bool Odlamki(W3 c, W3 mn, W3 mx, double zasieg, out W3 najb)
    {
        najb = new W3(Math.Clamp(c.X, mn.X, mx.X), Math.Clamp(c.Y, mn.Y, mx.Y), Math.Clamp(c.Z, mn.Z, mx.Z));
        return (najb - c).Dl < zasieg && !Pancerz.Zaslania(c, najb);
    }

    // ---- sprzęt, który psuje się od przestrzelenia (od 2026-12-26, wybór usera „Pancerz i psucie sprzętu”) ----
    public enum Sprzet { TablicaMechanika, Nadajnik, Odbiorniki, Radar }
    /// <summary>Obrysy zmierzone w modelach stanowisk (STATION_FE, STATION_RADIO, STATION_RADAR).</summary>
    static readonly (Sprzet Co, W3 Mn, W3 Mx)[] SprzetPsuty =
    {
        (Sprzet.TablicaMechanika, new W3(0.03, 2.95, 6.80), new W3(1.05, 3.90, 7.08)),
        (Sprzet.Nadajnik, new W3(0.70, 2.35, 5.32), new W3(1.13, 3.22, 6.05)),
        (Sprzet.Odbiorniki, new W3(0.44, 3.00, 4.50), new W3(1.10, 3.76, 4.80)),
        (Sprzet.Radar, new W3(-1.17, 2.97, 4.08), new W3(-0.42, 3.41, 5.02)),
    };
    public static double SzansaZepsucia = 0.35;      // × siła pocisku (7,7 mm 0,75; 13,2 mm 1,35; 20 mm 3), zgadnięte
    public int RozbiteZegary;                        // maska: zegary tablicy mechanika (bit = ZegaryFe), wskazówka stoi, do F8 / nowej misji
    public bool RadarPrzestrzelony;                  // po restarcie nadaje najwyżej słabo
    /// <summary>Zegary tablicy mechanika, które może rozbić pocisk: przedrostek osi wskazówek w modelu i nazwa. Najwyżej 16 (Gra/Przepalenia.Maska).</summary>
    public static readonly (string Piv, string Nazwa)[] ZegaryFe =
    {
        ("NEEDLE_ZEG3D_01_GORA_", "temperatura głowic"), ("NEEDLE_ZEG3D_01_LEWY_", "temperatura głowic"), ("NEEDLE_ZEG3D_01_PRAWY_", "temperatura głowic"),
        ("NEEDLE_ZEG3D_22_", "ciśnienie oleju"), ("NEEDLE_ZEG3D_03_", "ciśnienie ładowania"), ("NEEDLE_ZEG3D_05_", "temperatura oleju lewego silnika"),
        ("NEEDLE_ZEG3D_02_", "obrotomierz lewego silnika"), ("NEEDLE_ZEG3D_17_", "obrotomierz prawego silnika"), ("NEEDLE_ZEG3D_06_", "BMEP"), ("NEEDLE_ZEG3D_08_", "ilość oleju"),
        ("NEEDLE_ZEG3D_19_", "ciśnienie paliwa"), ("NEEDLE_ZEG3D_20_", "temperatura oleju prawego silnika"), ("NEEDLE_ZEG3D_23_", "przepływ paliwa"),
        ("NEEDLE_ZEG3D_24_", "poziom paliwa"), ("NEEDLE_ZEG3D_28_", "głowice agregatu"), ("NEEDLE_ZEG3D_27_", "olej agregatu"),
    };

    void ZepsujSprzet(Sprzet co, bool odlamki, Samolot s)
    {
        switch (co)
        {
            case Sprzet.Nadajnik: Trafione(Awaria.LampaNadajnika, "nadajnik GO-9", s); break;
            case Sprzet.Odbiorniki: Trafione(Awaria.OdbiornikRadia, "odbiorniki radia", s); break;
            case Sprzet.Radar: RadarPrzestrzelony = true; Trafione(Awaria.Radar, "radar", s); break;
            case Sprzet.TablicaMechanika:
                // 7,7 mm: jeden zegar, odłamki 20/25 mm: do trzech; w co trzecim trafieniu także przewody za tablicą
                for (int i = odlamki ? 3 : 1; i > 0; i--)
                {
                    int z = losInst.Next(ZegaryFe.Length);
                    if ((RozbiteZegary >> z & 1) != 0) continue;
                    RozbiteZegary |= 1 << z;
                    Meldunki.Add($"Tablica mechanika trafiona: rozbity zegar ({ZegaryFe[z].Nazwa}).");
                }
                if (losInst.Next(3) == 0)
                    Trafione(losInst.Next(5) switch { 0 => Awaria.PradnicaL, 1 => Awaria.PradnicaP, 2 => Awaria.PompaPrzetlL, 3 => Awaria.PompaPrzetlP, _ => Awaria.Przetwornica }, "tablica mechanika, przewody", s);
                break;
        }
    }

    void Trafione(Awaria a, string co, Samolot s)
    {
        if (Awarie.Contains(a)) return;
        Meldunki.Add($"Pocisk trafił w sprzęt: {co}!");
        Wywolaj(a, s);
    }

    /// <summary>Odcinek a→b przecina pudełko? t = ułamek drogi do wejścia.</summary>
    static bool OdcinekPudlo(W3 a, W3 b, W3 mn, W3 mx, out double t)
    {
        double t0 = 0, t1 = 1; t = 0;
        var d = b - a;
        double[] A = { a.X, a.Y, a.Z }, D = { d.X, d.Y, d.Z }, N = { mn.X, mn.Y, mn.Z }, X = { mx.X, mx.Y, mx.Z };
        for (int i = 0; i < 3; i++)
        {
            if (Math.Abs(D[i]) < 1e-9) { if (A[i] < N[i] || A[i] > X[i]) return false; continue; }
            double ta = (N[i] - A[i]) / D[i], tb = (X[i] - A[i]) / D[i];
            if (ta > tb) (ta, tb) = (tb, ta);
            t0 = Math.Max(t0, ta); t1 = Math.Min(t1, tb);
            if (t0 > t1) return false;
        }
        t = t0;
        return true;
    }

    /// <summary>Stan instalacji → systemy. Wołane po trafieniu, po naprawie i co krok (stery).</summary>
    void SkutkiInstalacji(Samolot s)
    {
        static double Spr(Instalacja i) => i.Stan switch { StanInstalacji.Przerwana => 0, StanInstalacji.Uszkodzona => 0.6, _ => 1 };
        s.SprawnoscSterWys = Spr(Instalacje[Instalacja("LINKA_WYS")]);
        s.SprawnoscSterKier = Spr(Instalacje[Instalacja("LINKA_KIER")]);
        s.SprawnoscLotek = Spr(Instalacje[Instalacja("LINKA_LOT")]);
        Powiaz("OLEJ_L", StanInstalacji.Uszkodzona, Awaria.WyciekOlejuL, s);
        Powiaz("OLEJ_P", StanInstalacji.Uszkodzona, Awaria.WyciekOlejuP, s);
        Powiaz("WIAZKA_L", StanInstalacji.Przerwana, Awaria.PradnicaL, s);
        Powiaz("WIAZKA_P", StanInstalacji.Przerwana, Awaria.PradnicaP, s);
        Powiaz("WIAZKA_KAD", StanInstalacji.Przerwana, Awaria.OdbiornikRadia, s);
        Powiaz("WIAZKA_KAD", StanInstalacji.Przerwana, Awaria.Radar, s);
    }

    /// <summary>Instalacja w stanie ≥ prog wywołuje awarię; po naprawie zdejmuje ją, o ile to ona ją wywołała.</summary>
    void Powiaz(string id, StanInstalacji prog, Awaria a, Samolot s)
    {
        var st = Instalacje[Instalacja(id)].Stan;
        if (st >= prog) { if (!Awarie.Contains(a)) { Wywolaj(a, s); zInstalacji.Add(a); } }
        else if (zInstalacji.Remove(a)) Awarie.Remove(a);
    }

    /// <summary>Paliwo: przewód przerwany = silnik bez dopływu; uszkodzony/przerwany cieknie przy otwartym zaworze.</summary>
    public bool PrzewodPaliwaCaly(int silnik) => !Przerwana(silnik == 0 ? "PALIWO_L" : "PALIWO_P");

    void KrokInstalacji(double dt, Samolot s)
    {
        for (int i = 0; i < 2; i++)
        {
            var ins = Instalacje[Instalacja(i == 0 ? "PALIWO_L" : "PALIWO_P")];
            if (ins.Stan == StanInstalacji.Sprawna) continue;
            string L = i == 0 ? "L" : "P";
            if (K.Poz(i_($"FE_PAL_SIL_{L}")) == 0) continue;              // zawór OFF: nic nie płynie
            int zr = ZrodloSilnika(i);
            if (zr < 0) continue;
            double galH = ins.Stan == StanInstalacji.Przerwana ? 120 : 25;
            ZbiornikGal[zr] = Math.Max(0, ZbiornikGal[zr] - galH / 3600 * dt);
            // opary przy gorącej gondoli: mała szansa na pożar silnika
            if (LosowePozary && Dziala[i] && losInst.NextDouble() < dt / (ins.Stan == StanInstalacji.Przerwana ? 600 : 3000))
                Wywolaj(i == 0 ? Awaria.PozarSilnikaL : Awaria.PozarSilnikaP, s);
        }
    }

    /// <summary>Host: gracz w miejscu (układ modelu) skończył naprawę instalacji nr; jakosc = życie po naprawie (NaprawaReczna.Jakosc). Zwraca meldunek albo null.</summary>
    public string? NaprawInstalacje(int nr, W3 gdzieGracz, Samolot s, double jakosc = 0.75)
    {
        if (nr < 0 || nr >= Instalacje.Length) return null;
        var ins = Instalacje[nr];
        if (ins.Stan == StanInstalacji.Sprawna || ins.CzasNaprawy <= 0) return null;
        if (ins.MiejscePracy() is not W3 m || (m - gdzieGracz).Dl > 2.2) return null;
        ins.Zycie = double.IsFinite(jakosc) ? Math.Clamp(jakosc, 0.75, 0.95) : 0.75; ins.Lata++;
        SkutkiInstalacji(s);
        var tekst = $"Naprawione: {ins.Nazwa} ({(ins.Zycie > 0.9 ? "solidnie" : "prowizorka")}).";
        Meldunki.Add(tekst);
        return tekst;
    }

    public int WersjaNapraw;      // rośnie przy naprawie wszystkiego (F8, nowy lot) — Gra czyści wtedy dziury

    void NaprawInstalacje()
    {
        WersjaNapraw++;
        foreach (var i in Instalacje) { i.Zycie = 1; i.Lata = 0; }
        foreach (var a in zInstalacji) Awarie.Remove(a);
        zInstalacji.Clear();
        NoweTrafienia.Clear(); Huki.Clear();
    }

    /// <summary>Do telemetrii: życie instalacji (0..1), w kolejności tablicy.</summary>
    public void UstawZycie(int nr, double z) { if (nr >= 0 && nr < Instalacje.Length) Instalacje[nr].Zycie = z; }
}
