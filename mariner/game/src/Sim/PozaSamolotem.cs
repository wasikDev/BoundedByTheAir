// Załoga poza samolotem (od 2026-12-22): wyjście włazem na skrzydło i grzbiet kadłuba, skok do wody, pływanie i powrót włazem
// burtowym. Od 2026-12-24 wychodzi się zawsze, także z pracującymi silnikami i w locie: pęd powietrza zrywa z kadłuba, a w powietrzu
// jest spadochron (docs/POZA_SAMOLOTEM.md). Bez Godota (testy: testy/PozaSamolotemTest.cs).
// Powierzchnia do chodzenia = mapa wysokości z modelu (assets/samolot/PBM3D_gora.bin, tools/models/powierzchnia_gora.py).
// Stojący i chodzący liczony jest w układzie modelu (jedzie z samolotem), spadający i pływający w świecie (samolot
// wodzi się na linie kotwicznej niezależnie od pływaka). Położenia włazów 27, 42, 62: docs/Z1_PLAN_WNETRZA.md.
// Wartości ruchu (prędkości, progi) to założenia gry (C).
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

/// <summary>Najwyższy punkt poszycia nad każdym polem siatki 10 cm (m nad stępką); 0 = pod spodem nic nie ma.</summary>
public class PowierzchniaGory
{
    readonly int nx, nz; readonly float x0, z0, krok; readonly ushort[] mm;

    public PowierzchniaGory(byte[] b)
    {
        nx = BitConverter.ToInt32(b, 0); nz = BitConverter.ToInt32(b, 4);
        x0 = BitConverter.ToSingle(b, 8); z0 = BitConverter.ToSingle(b, 12); krok = BitConverter.ToSingle(b, 16);
        mm = new ushort[nx * nz];
        Buffer.BlockCopy(b, 20, mm, 0, mm.Length * 2);
    }

    /// <summary>Wysokość (dwuliniowo po polach, które mają poszycie); 0 = obok samolotu.</summary>
    public double H(double x, double z)
    {
        double u = (x - x0) / krok, w = (z - z0) / krok;
        int i = (int)Math.Floor(u), k = (int)Math.Floor(w);
        if (i < 0 || k < 0 || i >= nx - 1 || k >= nz - 1) return 0;
        u -= i; w -= k;
        if (mm[(w < 0.5 ? k : k + 1) * nx + (u < 0.5 ? i : i + 1)] == 0) return 0;
        double s = 0, sw = 0;
        for (int a = 0; a < 2; a++) for (int c = 0; c < 2; c++)
        {
            int v = mm[(k + a) * nx + i + c]; if (v == 0) continue;
            double q = (a == 0 ? 1 - w : w) * (c == 0 ? 1 - u : u);
            s += q * v; sw += q;
        }
        return sw > 1e-9 ? s / sw / 1000 : 0;
    }
}

/// <summary>Właz, którym da się wyjść. Wewn i Zewn: stopy w układzie modelu; DoWody = na zewnątrz jest woda (właz burtowy H03).</summary>
public record WlazZalogi(string Nazwa, W3 Wewn, W3 Zewn, bool DoWody);

/// <summary>Położenie samolotu w świecie w tej klatce.</summary>
public readonly record struct Rama(W3 Poz, Kw Q, W3 Cm, W3 V)
{
    public W3 Swiat(W3 m) => Poz + Q.Obroc(m - Cm);
    public W3 Model(W3 s) => Q.Sprzezony.Obroc(s - Poz) + Cm;
}

public class PozaSamolotem
{
    public enum Stan { Wewnatrz, Stoi, Spada, Plywa, NaLadzie, Tratwa }

    // postawa w sieci (InfoGracza.Postawa); 0–9 zajmuje PostawaZalogi.Kod
    public const byte KodStoi = 10, KodLowi = 11, KodPlywa = 12, KodRyba = 13;   // 13: stoi i trzyma rybę
    public const byte KodSpada = 14, KodSpadochron = 15, KodLad = 16, KodTratwa = 17, KodSiedzi = 18;   // 18: siedzi w bazie, Obnizenie = numer miejsca (BazaLadowa.Siedzenia); 12, 14–18: położenie w świecie (InfoGracza.Srodek), nie w układzie samolotu
    public static bool KodSwiata(byte kod) => kod is KodPlywa or >= KodSpada;

    public const double Chod = 1.2;              // m/s, mokra blacha — wolniej niż w kadłubie (1,4)
    public const double Plywanie = 0.9, Kraul = 1.5;   // m/s, w kamizelce i kombinezonie
    public const double Stopien = 0.35;          // m, najwyższy próg (na 25 cm drogi); stromiej = krawędź
    public const double SkokGora = 2.4, SkokPrzod = 1.8;   // m/s
    public const double OczyPlywaka = 0.22;      // m nad wodą
    public const double PredkoscZrzutu = 8.0;    // m/s (ok. 15 kt): przy szybszym samolocie pęd powietrza zrywa stojących
    public const double PredkoscWlazu = 1.5;     // m/s: szybszego samolotu pływak się nie chwyci
    public const double ZaDaleko = 200;          // m od samolotu: E wzywa ratowników, którzy odwożą na pokład
    public const double ZasiegWlazu = 0.9, ZasiegZWody = 1.8;

    // spadochron: czasza płaska 24 stopy, człowiek ze sprzętem ok. 90 kg → opadanie z równowagi oporu (Cd 0,78) ok. 6,7 m/s
    public const double Vgraniczna = 55;         // m/s, spadanie bez spadochronu
    public const double Vopadania = 6.7;         // m/s
    public const double CzasLinek = 0.9, CzasCzaszy = 1.6;   // s: wyciąganie czaszy i linek, napełnianie
    public const double Dryf = 1.5, DryfSpadania = 4;        // m/s: ściąganie linek; ułożenie ciała w spadaniu
    public const double MinWysokosc = 25;        // m: niżej linka nic nie da (zwykły skok ze skrzydła do wody)
    public const double BiegLad = 3.2;           // m/s, bieg w butach po koralu i deskach
    public const double ChodLad = 1.4, Brod = 0.9;   // m/s; m głębokości, do której się brodzi

    public Stan S = Stan.Wewnatrz;
    public bool Linka;           // wyrwana linka spadochronu
    public double CzasOtwarcia;  // s od chwili, gdy czasza zaczęła wychodzić (po minięciu samolotu)
    public double Wypelnienie => S == Stan.Spada && Linka ? Math.Clamp((CzasOtwarcia - CzasLinek) / CzasCzaszy, 0, 1) : 0;
    public bool Otwarty => Linka && S == Stan.Spada && CzasOtwarcia > 0;
    public double Uderzenie;     // m/s: groźna część uderzenia o wodę albo ląd w tej klatce (skala RanyZalogi.Uderzenie), 0 = nic
    public double Wysokosc;      // m nad wodą albo lądem (Spada)
    public double PrzeciazenieLinek;   // m/s², siła powietrza na skoczka w tej klatce
    /// <summary>Wiatr na wysokości [m/s] i wysokość lądu albo rafy nad poziomem morza (null = głęboka woda).</summary>
    public Func<double, W3> Wiatr = _ => W3.Zero;
    public Func<double, double, double?> Lad = (_, _) => null;
    public bool WSwiecie => S is Stan.Spada or Stan.Plywa or Stan.NaLadzie or Stan.Tratwa;
    bool zGory;                  // zerwany z grzbietu albo skrzydła: ślizga się po poszyciu, dopóki nie minie samolotu
    public W3 M;                 // stopy (Stoi) — układ modelu; w wodzie i w powietrzu przeliczane z Swiat
    public W3 Swiat;             // Spada: stopy, Plywa: punkt na powierzchni przy głowie; świat
    public W3 V;                 // świat, m/s
    public bool PrzyKrawedzi;    // dalej jest krawędź (podpowiedź: skok)
    public double Plusk;         // m/s, uderzenie o wodę w tej klatce (0 = nie było)
    public Func<W3, bool>? Brak;   // czy tej części samolotu już nie ma (urwane skrzydło)
    public bool Zrzucony;        // w tej klatce samolot ruszył i zrzucił stojącego
    public double Droga;         // m przebyte w tej klatce (kroki, ruchy pływaka)
    public int Siedzi = -1;      // numer miejsca w BazaLadowa.Siedzenia, −1 = stoi
    double siad; bool wstaje; W3 skad;   // 0 stoi, 1 siedzi; miejsce, z którego usiadł i na które wstanie
    const double CzasSiadania = 0.45;    // s
    public Func<double, double> Ugiecie = _ => 0;   // ugięcie skrzydła w x, m

    readonly PowierzchniaGory gora; readonly Geometria geo;
    public readonly List<WlazZalogi> Wlazy = new();

    public PozaSamolotem(PowierzchniaGory g, Geometria geo, Wnetrze wn)
    {
        gora = g; this.geo = geo;
        void Dach(string n, double z, double hPodlogi)
        {
            if (wn.MiejsceDoStania(new W3(0, hPodlogi, z)) is W3 w && g.H(0, z) > 0) Wlazy.Add(new(n, w, new W3(0, g.H(0, z), z), false));
        }
        Dach("właz ewakuacyjny kabiny", 3.5, 2.55);
        Dach("właz na skrzydło", 9.5, 1.05);
        Dach("właz wyjściowy za skrzydłem", 13.0, 1.05);
        foreach (var (k, n) in new[] { ("WLAZ_H03_L", "lewy właz burtowy"), ("WLAZ_H03_P", "prawy właz burtowy") })
            if (geo.Bron.TryGetValue(k, out var p) && wn.MiejsceDoStania(new W3(p[0] * 0.5, 1.05, p[2])) is W3 w)
                Wlazy.Add(new(n, w, new W3(p[0], p[1], p[2]), true));
        foreach (var (id, n) in new[] { ("WLAZ_DZIOB_L", "właz kotwiczny w dziobie"), ("WLAZ_DZIOB_P", "właz wejściowy w dziobie") })
        {
            var o = Array.Find(Sim.Wlazy.Def, d => d.Id == id).Poz;
            if (wn.MiejsceDoStania(new W3(o.X * 0.5, 1.05, o.Z)) is W3 w && Math.Abs(w.Z - o.Z) < 1.2) Wlazy.Add(new(n, w, o, true));
        }
    }

    public bool Na => S != Stan.Wewnatrz;

    /// <summary>Właz w zasięgu: stojącego w środku (stopy, układ modelu) albo będącego na zewnątrz; null = żaden. Z kilku ten, na który patrzy (kier).
    /// Lezy: przewrócony albo rzucany po kadłubie, więc wysokość stóp się nie liczy.</summary>
    public WlazZalogi? WlazObok(W3 stopy, W3 kier = default, bool lezy = false)
    {
        WlazZalogi? best = null; double bd = 1e9;
        foreach (var w in Wlazy)
        {
            if (S is Stan.Stoi && w.DoWody || S is Stan.Plywa or Stan.NaLadzie && !w.DoWody || S is Stan.Spada or Stan.Tratwa) continue;
            var c = S == Stan.Wewnatrz ? w.Wewn : w.Zewn;
            double dx = stopy.X - c.X, dz = stopy.Z - c.Z, d = Math.Sqrt(dx * dx + dz * dz);
            if (S == Stan.Wewnatrz && Math.Abs(stopy.Y - c.Y) > (lezy ? 1.8 : 0.5)) continue;
            double ox = w.Zewn.X - stopy.X, oz = w.Zewn.Z - stopy.Z, od = Math.Sqrt(ox * ox + oz * oz);
            if (S == Stan.Wewnatrz && w.DoWody) d = Math.Min(d, od * 0.85);   // w drzwiach: liczy się też odległość od otworu
            if (d >= (S is Stan.Plywa or Stan.NaLadzie ? ZasiegZWody : ZasiegWlazu)) continue;
            if (w.DoWody && od > 0.05) d -= 0.5 * (ox * kier.X + oz * kier.Z) / od;
            if (d < bd) { bd = d; best = w; }
        }
        return best;
    }

    /// <summary>Samolot jedzie albo leci tak szybko, że pęd powietrza zrywa stojącego na zewnątrz.</summary>
    public static bool Zrywa(W3 v) => Math.Sqrt(v.X * v.X + v.Z * v.Z) > PredkoscZrzutu || Math.Abs(v.Y) > PredkoscZrzutu;

    /// <summary>Wyjście włazem; działa zawsze (silniki, kotwica i prędkość nie mają znaczenia).</summary>
    public void Wyjdz(WlazZalogi w, Rama r)
    {
        V = r.V; Plusk = Uderzenie = 0; Linka = false; CzasOtwarcia = 0; zGory = false;
        if (w.DoWody)
        {   // przez burtę: głową na zewnątrz poszycia i skok
            S = Stan.Spada;
            double zn = Math.Sign(w.Zewn.X);
            M = new W3(w.Zewn.X + zn * 0.45, w.Zewn.Y - 0.3, w.Zewn.Z);
            Swiat = r.Swiat(M); V += r.Q.Obroc(new W3(zn * 1.0, 0.3, 0));
        }
        else
        {
            S = Stan.Stoi; M = w.Zewn; Swiat = r.Swiat(M);
            if (Zrywa(r.V)) Zerwij(r);
        }
    }

    /// <summary>Pęd powietrza podrywa człowieka z poszycia i niesie do tyłu, nad ogonem.</summary>
    void Zerwij(Rama r)
    {
        S = Stan.Spada; zGory = true; Linka = false; CzasOtwarcia = 0;
        V = r.V + r.Q.Obroc(new W3(0, 2.0, 5.0));
    }

    /// <summary>Wyrwanie linki spadochronu. Czasza wychodzi dopiero po minięciu samolotu: instrukcja AN 01-35ED-1 (sekcja IV)
    /// ostrzega, że otwarta za wcześnie przy przednich wyjściach owija się o kadłub.</summary>
    public bool Pociagnij()
    {
        if (S != Stan.Spada || Linka || Wysokosc < MinWysokosc) return false;
        Linka = true; CzasOtwarcia = 0; return true;
    }

    bool Minal(W3 m) => m.Z > geo.Kadlub.Dlugosc + 1 || m.Z < -8 || Math.Abs(m.X) > 21 || m.Y < -5 || m.Y > 14;

    /// <summary>Wraca do środka przez właz; zwraca stopy w kadłubie.</summary>
    public W3 Wejdz(WlazZalogi w) { Reset(); return w.Wewn; }
    /// <summary>Punkt modelu tuż pod poszyciem skrzydła lub kadłuba (haczyk rzucony na samolot).</summary>
    public bool NaPoszyciu(W3 m) => Gora(m.X, m.Z) is > 0 and double g && m.Y < g && m.Y > g - 0.6;

    /// <summary>Próby i zrzuty: od razu na poszyciu albo w wodzie w (x, z) modelu.</summary>
    public void Postaw(double x, double z, bool wWodzie, Rama r, Func<double, double, double> woda)
    {
        V = W3.Zero; M = new W3(x, wWodzie ? 1.2 : Gora(x, z), z); Swiat = r.Swiat(M); S = wWodzie ? Stan.Plywa : Stan.Stoi;
        if (wWodzie) { Swiat = new W3(Swiat.X, woda(Swiat.X, Swiat.Z), Swiat.Z); M = r.Model(Swiat); }
    }

    /// <summary>Oczy nad stopami na lądzie: stojącego, siedzącego (biodra 9 cm nad siedziskiem) i w ruchu między tymi pozycjami.</summary>
    public double OczyNadStopami(double stojac, double biodraOczy) => Siedzi < 0 ? stojac : stojac + (BazaLadowa.Siedzenia[Siedzi].H + 0.09 + biodraOczy - stojac) * Gladko(siad);
    static double Gladko(double t) => t * t * (3 - 2 * t);

    /// <summary>Siada na miejscu nr w bazie; wstaje tam, skąd usiadł.</summary>
    public bool Usiadz(int nr)
    {
        if (S != Stan.NaLadzie || Siedzi >= 0 || nr < 0 || nr >= BazaLadowa.Siedzenia.Count) return false;
        Siedzi = nr; siad = 0; wstaje = false; skad = Swiat; V = W3.Zero; return true;
    }
    public void Wstan() { if (Siedzi >= 0) wstaje = true; }

    void KrokSiedzi(double dt, Rama r, W3 ruch)
    {
        if (ruch.Dl > 0.1 && siad >= 1) wstaje = true;
        siad = Math.Clamp(siad + (wstaje ? -dt : dt) / CzasSiadania, 0, 1);
        var c = BazaLadowa.Swiat(BazaLadowa.Siedzenia[Siedzi].Poz); double t = Gladko(siad);
        Swiat = skad + (c - skad) * t; M = r.Model(Swiat);
        if (wstaje && siad <= 0) { Siedzi = -1; wstaje = false; }
    }

    public void Reset() { Siedzi = -1; S = Stan.Wewnatrz; V = W3.Zero; Linka = zGory = false; CzasOtwarcia = Plusk = Uderzenie = 0; }

    /// <summary>Na lądzie w punkcie świata (początek misji w bazie).</summary>
    public void PostawNaLadzie(W3 s, Rama r) { Reset(); S = Stan.NaLadzie; Swiat = s; M = r.Model(s); }

    /// <summary>Stoi w motorówce (Sim/Rejs.cs): stopy tam, gdzie pokład, bez własnego ruchu.</summary>
    public void Wioz(W3 stopy, Rama r) { Siedzi = -1; S = Stan.NaLadzie; V = W3.Zero; Swiat = stopy; M = r.Model(stopy); Droga = Plusk = Uderzenie = PrzeciazenieLinek = 0; Zrzucony = false; }

    /// <summary>Siedzi w tratwie (Gra/GraTratwa.cs): biodra w świecie, bez własnego ruchu.</summary>
    public void WTratwie(W3 biodra, Rama r) { S = Stan.Tratwa; V = W3.Zero; Swiat = biodra; M = r.Model(biodra); Linka = zGory = false; Droga = Plusk = Uderzenie = PrzeciazenieLinek = 0; Zrzucony = false; }

    /// <summary>W wodzie w punkcie świata (tratwa odpłynęła spod człowieka).</summary>
    public void DoWody(W3 s, Rama r) { Reset(); S = Stan.Plywa; Swiat = s; M = r.Model(s); }

    /// <summary>Próby i zrzuty: w powietrzu w punkcie m układu modelu, z czaszą otwartą albo bez.</summary>
    public void PostawWPowietrzu(W3 m, bool czasza, Rama r)
    {
        Reset(); S = Stan.Spada; M = m; Swiat = r.Swiat(m); Linka = czasza; CzasOtwarcia = czasza ? 20 : 0; Wysokosc = Swiat.Y;
        V = Wiatr(Swiat.Y) + new W3(0, czasza ? -Vopadania : -Vgraniczna, 0);
    }

    double Gora(double x, double z) { double h = gora.H(x, z); return h > 0 ? h + Ugiecie(x) : 0; }

    /// <summary>Czy z (x, z) da się postawić krok w stronę (dx, dz): 25 cm dalej jest poszycie i nie ma progu.</summary>
    bool Krok1(double x, double z, double dx, double dz, out bool wDol)
    {
        double l = Math.Sqrt(dx * dx + dz * dz), h = Gora(x, z); wDol = false;
        if (l < 1e-9) return true;
        double hd = Gora(x + dx / l * 0.25, z + dz / l * 0.25), hk = Gora(x + dx, z + dz);
        wDol = hd == 0 || hd < h - Stopien;
        return hk > 0 && hd > 0 && Math.Abs(hd - h) <= Stopien;
    }

    /// <summary>Krok. ruch = kierunek w poziomie w układzie modelu (Stoi) albo świata (Spada, Plywa), długość 0…1;
    /// mnoznik = rana; woda(x, z) = wysokość fali w świecie.</summary>
    public void Krok(double dt, Rama r, W3 ruch, bool skok, bool szybko, double mnoznik, Func<double, double, double> woda)
    {
        Plusk = Uderzenie = PrzeciazenieLinek = 0; Zrzucony = false; Droga = 0;
        if (S is Stan.Wewnatrz or Stan.Tratwa || dt <= 0) return;
        if (S == Stan.Stoi) KrokStoi(dt, r, ruch, skok, mnoznik, woda);
        else if (S == Stan.Spada) KrokSpada(dt, r, ruch, mnoznik, woda);
        else if (S == Stan.NaLadzie) KrokLad(dt, r, ruch, szybko, mnoznik, woda);
        else KrokPlywa(dt, r, ruch, szybko, mnoznik, woda);
    }

    void KrokStoi(double dt, Rama r, W3 ruch, bool skok, double mn, Func<double, double, double> woda)
    {
        PrzyKrawedzi = false;
        double dx = ruch.X * Chod * mn * dt, dz = ruch.Z * Chod * mn * dt, x = M.X, z = M.Z;
        if (dx != 0 || dz != 0)
        {
            if (Krok1(x, z, dx, dz, out bool w1)) { x += dx; z += dz; }
            else
            {   // wzdłuż krawędzi albo przeszkody — po jednej osi
                PrzyKrawedzi = w1;
                if (dx != 0 && Krok1(x, z, dx, 0, out _)) x += dx;
                else if (dz != 0 && Krok1(x, z, 0, dz, out _)) z += dz;
            }
        }
        Droga = Math.Sqrt((x - M.X) * (x - M.X) + (z - M.Z) * (z - M.Z));
        double h = Gora(x, z);
        if (h > 0) M = new W3(x, h, z);
        Swiat = r.Swiat(M);
        if (skok && mn > 0)
        {
            var k = ruch.Dl > 0.1 ? ruch * (1 / ruch.Dl) : W3.Zero;
            S = Stan.Spada; zGory = Linka = false; CzasOtwarcia = 0; V = r.V + r.Q.Obroc(k * SkokPrzod) + new W3(0, SkokGora, 0);
        }
        else if (Zrywa(r.V) || Brak?.Invoke(M) == true) { Zerwij(r); Zrzucony = true; }   // także razem z urwanym skrzydłem
        else if (Swiat.Y < woda(Swiat.X, Swiat.Z) - 0.6) Wpadl(woda);   // samolot tonie albo końcówka skrzydła pod wodą
    }

    void KrokSpada(double dt, Rama r, W3 ruch, double mn, Func<double, double, double> woda)
    {
        int n = Math.Max(1, (int)Math.Ceiling(dt / 0.01)); double h = dt / n;
        for (int i = 0; i < n; i++)
        {
            var m0 = r.Model(Swiat); double yPrzed = m0.Y;
            if (Linka && (CzasOtwarcia > 0 || Minal(m0))) CzasOtwarcia += h;
            // opór powietrza: współczynnik rośnie z napełnieniem czaszy; WASD przesuwa skoczka względem powietrza
            double nap = Wypelnienie, kr = Jedn.G / (Vgraniczna * Vgraniczna), ko = Jedn.G / (Vopadania * Vopadania), k = kr + (ko - kr) * nap * nap;
            var vr = V - Wiatr(Swiat.Y) - ruch * ((nap > 0.5 ? Dryf : DryfSpadania) * mn);
            var opor = vr * (-k * vr.Dl); PrzeciazenieLinek = Math.Max(PrzeciazenieLinek, opor.Dl);
            V += (opor + new W3(0, -Jedn.G, 0)) * h;
            Swiat += V * h;
            var m = r.Model(Swiat); double g = Gora(m.X, m.Z);
            if (zGory && g > 0)
            {   // zerwany przez pęd powietrza: ślizga się po grzbiecie i nad statecznikiem, nie wpada w głąb modelu
                if (m.Y <= g)
                {
                    Swiat = r.Swiat(new W3(m.X, g + 0.02, m.Z));
                    var vm = r.Q.Sprzezony.Obroc(V - r.V); V = r.V + r.Q.Obroc(new W3(vm.X, Math.Max(vm.Y, 0.5), Math.Max(vm.Z, 3)));
                }
            }
            else if (g > 0 && m.Y <= g && yPrzed >= g - 0.15 && (V - r.V).Y < 0)
            {   // stopy na poszyciu: płasko — staje, na stromej burcie zsuwa się dalej na zewnątrz
                if (Plaskie(m.X, m.Z)) { S = Stan.Stoi; M = new W3(m.X, g, m.Z); Swiat = r.Swiat(M); V = W3.Zero; return; }
                double hx = 0.1, gx = (Gora(m.X - hx, m.Z) is > 0 and double a ? a : g - 0.2) - (Gora(m.X + hx, m.Z) is > 0 and double b ? b : g - 0.2);
                double gz = (Gora(m.X, m.Z - hx) is > 0 and double c ? c : g - 0.2) - (Gora(m.X, m.Z + hx) is > 0 and double d ? d : g - 0.2);
                double l = Math.Sqrt(gx * gx + gz * gz);
                var bok = l > 1e-6 ? new W3(gx / l, 0, gz / l) : new W3(m.X < 0 ? -1 : 1, 0, 0);
                Swiat = r.Swiat(new W3(m.X, g + 0.01, m.Z) + bok * 0.02);
                V = r.V + r.Q.Obroc(bok * 1.2) + new W3(0, -0.6, 0);
            }
            if (zGory && Minal(m)) zGory = false;
            double eta = woda(Swiat.X, Swiat.Z);
            if (Swiat.Y < 40 && Lad(Swiat.X, Swiat.Z) is double lad && lad > eta - Brod && Swiat.Y <= lad)
            {
                Uderzenie = Math.Max(0, V.Dl - (Vopadania + 1)) * 1.6;   // pod czaszą bez szkody; upadek na piasek boli szybciej niż woda
                S = Stan.NaLadzie; V = W3.Zero; Swiat = new W3(Swiat.X, lad, Swiat.Z); M = r.Model(Swiat); return;
            }
            if (Swiat.Y < eta - 0.5) { Plusk = Math.Max(0.5, r.V.Y - V.Y); Uderzenie = Math.Max(0, V.Dl - 14) * 0.75; Wpadl(woda); return; }
        }
        M = r.Model(Swiat);
        Wysokosc = Swiat.Y - Math.Max(woda(Swiat.X, Swiat.Z), Lad(Swiat.X, Swiat.Z) ?? -99);
    }

    /// <summary>Da się stać: w promieniu 25 cm w którąś stronę da się postawić krok w obie strony tej osi.</summary>
    bool Plaskie(double x, double z) =>
        Krok1(x, z, 0.01, 0, out _) && Krok1(x, z, -0.01, 0, out _) || Krok1(x, z, 0, 0.01, out _) && Krok1(x, z, 0, -0.01, out _);

    /// <summary>Chodzenie po wysepce i brodzenie po rafie; głębiej płynie.</summary>
    void KrokLad(double dt, Rama r, W3 ruch, bool szybko, double mn, Func<double, double, double> woda)
    {
        if (Siedzi >= 0) { KrokSiedzi(dt, r, ruch); return; }
        // rozpęd i hamowanie ok. 0,15 s; bieg (Shift) tylko na lądzie
        double v = (szybko ? BiegLad : ChodLad) * mn, k = Math.Min(1, dt / 0.15);
        V = new W3(V.X + (ruch.X * v - V.X) * k, 0, V.Z + (ruch.Z * v - V.Z) * k);
        var (x, z) = BazaLadowa.Krok(Swiat.X, Swiat.Z, Swiat.Y, V.X * dt, V.Z * dt);   // ściany i krawędzie bazy; poza nią zwykły krok
        double eta = woda(x, z);
        if ((BazaLadowa.Teren(x, z) ? BazaLadowa.Wysokosc(x, z, Swiat.Y) : Lad(x, z)) is not double h || h < eta - Brod - 0.1) { S = Stan.Plywa; V = W3.Zero; Swiat = new W3(x, eta, z); M = r.Model(Swiat); return; }
        Droga = Math.Sqrt((x - Swiat.X) * (x - Swiat.X) + (z - Swiat.Z) * (z - Swiat.Z));
        Swiat = new W3(x, Swiat.Y + (h - Swiat.Y) * Math.Min(1, dt / 0.1), z); M = r.Model(Swiat);
    }

    void Wpadl(Func<double, double, double> woda)
    {
        S = Stan.Plywa; V = new W3(V.X * 0.4, 0, V.Z * 0.4);
        Swiat = new W3(Swiat.X, woda(Swiat.X, Swiat.Z) - 0.6, Swiat.Z);   // zanurza się i wypływa
    }

    void KrokPlywa(double dt, Rama r, W3 ruch, bool szybko, double mn, Func<double, double, double> woda)
    {
        double v = (szybko ? Kraul : Plywanie) * mn, k = Math.Min(1, dt / 0.5);
        V += new W3((ruch.X * v - V.X) * k, 0, (ruch.Z * v - V.Z) * k);
        double x = Swiat.X + V.X * dt, z = Swiat.Z + V.Z * dt;
        Droga = Math.Sqrt(V.X * V.X + V.Z * V.Z) * dt;
        double eta = woda(x, z);
        if (Lad(x, z) is double dno && dno > eta - Brod) { S = Stan.NaLadzie; V = W3.Zero; Swiat = new W3(x, dno, z); M = r.Model(Swiat); return; }
        double y = Swiat.Y + (eta - Swiat.Y) * Math.Min(1, dt / 0.25);   // kamizelka: idzie z falą
        Swiat = new W3(x, y, z);
        M = r.Model(Swiat);
        var m2 = Wypchnij(M);
        if ((m2 - M).Dl > 1e-9) { M = m2; var s = r.Swiat(M); Swiat = new W3(s.X, y, s.Z); }
    }

    /// <summary>Pół szerokości kadłuba z zewnątrz na stacji z i wysokości y nad stępką; 0 = nad albo pod kadłubem.</summary>
    public double PolKadluba(double z, double y)
    {
        var st = geo.Kadlub.Stacje; var p = geo.Kadlub.Poziomy;
        if (st.Count < 2 || z < 0 || z > geo.Kadlub.Dlugosc) return 0;
        double W(GeoStacja s)
        {
            double h = y - s.Kil;
            if (h < 0 || y > s.Gora) return 0;
            int j = 0; while (j < p.Length - 2 && p[j + 1] < h) j++;
            double t = Math.Clamp((h - p[j]) / (p[j + 1] - p[j]), 0, 1);
            return s.Polszerokosc[j] * (1 - t) + s.Polszerokosc[j + 1] * t;
        }
        int i = 0; while (i < st.Count - 2 && st[i + 1].Z < z) i++;
        double u = Math.Clamp((z - st[i].Z) / (st[i + 1].Z - st[i].Z), 0, 1);
        return W(st[i]) * (1 - u) + W(st[i + 1]) * u;
    }

    const double RPlywaka = 0.35;
    /// <summary>Pływak nie wchodzi w kadłub ani w pływaki skrzydłowe.</summary>
    W3 Wypchnij(W3 m)
    {
        double w = 0;
        foreach (double dy in new[] { -0.7, -0.35, 0, 0.25 }) w = Math.Max(w, PolKadluba(m.Z, m.Y + dy));
        if (w > 0 && Math.Abs(m.X) < w + RPlywaka) m.X = (m.X < 0 ? -1 : 1) * (w + RPlywaka);
        foreach (var f in geo.Plywaki.Values)
        {
            if (m.Y + 0.25 < f.Min[1] || m.Y - 0.7 > f.Max[1]) continue;
            double cx = (f.Min[0] + f.Max[0]) / 2, cz = (f.Min[2] + f.Max[2]) / 2, a = (f.Max[0] - f.Min[0]) / 2 + RPlywaka, b = (f.Max[2] - f.Min[2]) / 2 + RPlywaka;
            double u = (m.X - cx) / a, q = (m.Z - cz) / b, d = Math.Sqrt(u * u + q * q);
            if (d >= 1) continue;
            if (d < 1e-6) { u = 1; q = 0; d = 1; }
            m = new W3(cx + u / d * a, m.Y, cz + q / d * b);
        }
        return m;
    }

    /// <summary>Kod postawy do sieci (0 = w środku).</summary>
    public byte Kod(bool lowi) => S switch { Stan.Wewnatrz => 0, Stan.Plywa => KodPlywa, Stan.NaLadzie => Siedzi >= 0 && !wstaje ? KodSiedzi : KodLad, Stan.Tratwa => KodTratwa, Stan.Spada => Otwarty ? KodSpadochron : KodSpada, _ => lowi ? KodLowi : KodStoi };
}
