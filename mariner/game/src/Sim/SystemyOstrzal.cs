// Spotkanie z parą japońskich myśliwców A6M5 „Zero” w czasie patrolu i skutki ich ognia w naszym samolocie (liczy host).
// Pociski wroga lecą tu, w fizyce (niezależnie od rysowania smug), i trafiają w bryłę PBM-3D z grubsza wg modelu:
// kadłub (przedziały wodoszczelne), skrzydło, gondole silników, usterzenie. Skutki przez istniejące awarie z katalogu:
// pożar silnika, wyciek oleju, iskrownik, pożar w kadłubie, radio/radar, szyba, klapy, dziury w dnie (woda po wodowaniu — F8 katalogu).
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public partial class Systemy
{
    public const int IleWrogow = 2;             // para (shōtai bywał 3-samolotowy; para wystarcza na 2 strzelców burtowych + wieżyczki)
    public static int? ZiarnoWrogow;          // testy: powtarzalny przebieg walki (null = losowo)
    public readonly Mysliwiec[] Wrogowie = { new((ZiarnoWrogow ?? Environment.TickCount) ^ 0x5A17, 0), new((ZiarnoWrogow ?? Environment.TickCount) ^ 0x2B33, 1) };
    /// <summary>Kiedy (s od startu misji, w patrolu) pojawią się myśliwce; −1 = w tej misji już były. Flaga --wrog=s ustawia na sztywno.</summary>
    public double WrogCzas = -2;
    public static double? WrogWymuszony;      // --wrog=s: po s sekundach lotu niezależnie od etapu (próby, zrzuty)
    public static double WrogOdleglosc = 8000;
    public bool WrogJest { get { foreach (var w in Wrogowie) if (w.Jest) return true; return false; } }
    /// <summary>Skutki jednego trafienia Zero w samolocie (awarie, instalacje, dziury w skrzydłach): 3 od 2026-12-22 (wcześniej 1,4).
    /// Po PR 195 mamy ok. 11–13 trafień na 4 min walki; przy 1,4 poza przeciekiem dna coś psuło się w 9 z 24 walk, przy 3 w 16 z 24. Zgadnięte.
    /// Od 2026-12-25 trafień jest ok. 2,5 razy więcej (naprawiony nalot w Mysliwiec), mnożnik bez zmian.</summary>
    public static double MnoznikObrazen = 3.0;
    /// <summary>To samo dla ran załogi (RanyZalogi.Skutek) — osobno, żeby mocniejsze uszkodzenia samolotu nie zabijały częściej ludzi.</summary>
    public static double MnoznikRan = 1.4;
    public int TrafienWNas, TrafienWroga, Zestrzelone, PociskowWroga, Trafien20WNas;
    Misja? misjaWroga;
    readonly List<Pocisk> pociskiWroga = new();
    readonly List<(int Lufa, W3 Wylot, W3 Vpocisku, bool Smuga)> strzalyWroga = new();
    double meldunekTrafienCzas, czasLotu;
    bool wrogZauwazony;
    int trafienOdMeldunku; string miejsceTrafien = "";
    readonly System.Collections.Generic.HashSet<string> miejscaInne = new();

    void KrokWroga(double dt, Samolot s)
    {
        czasLotu += dt;
        if (misjaWroga != Misja)
        {   // nowa misja: nowy termin spotkania (8–18 min od startu, tylko w czasie patrolu)
            misjaWroga = Misja;
            WrogCzas = 480 + new Random(Misja.Ziarno ^ 77).NextDouble() * 600;
            foreach (var w in Wrogowie) w.Etap = EtapWroga.Brak;
            pociskiWroga.Clear(); TrafienWNas = TrafienWroga = Zestrzelone = PociskowWroga = Trafien20WNas = 0;
            czasLotu = 0;
        }
        bool pora = WrogWymuszony is double wym ? czasLotu >= wym && WrogCzas >= 0
                  : WrogCzas >= 0 && Misja.Czas >= WrogCzas && Misja.Etap is EtapMisji.Patrol or EtapMisji.Kontakt or EtapMisji.Zameldowano;
        if (pora && !WrogJest && !s.NaWodzie) PojawWroga(s, new Random(Misja.Ziarno ^ 1234).NextDouble() * 2 * Math.PI, WrogOdleglosc);
        if (!WrogJest && pociskiWroga.Count == 0 && trafienOdMeldunku == 0) return;

        for (int k = 0; k < Wrogowie.Length; k++)
        {
            var w = Wrogowie[k];
            if (!w.Jest) continue;
            var etap0 = w.Etap;
            strzalyWroga.Clear();
            w.Krok(dt, s.Poz, s.V, strzalyWroga);
            if (etap0 != EtapWroga.Spada && w.Etap == EtapWroga.Spada && w.Trafien > 0) Zestrzelone++;   // od pożaru/silnika w locie
            if (etap0 != EtapWroga.Zniszczony && w.Etap == EtapWroga.Zniszczony) Meldunki.Add($"{(k == 0 ? "Zero" : "Drugie Zero")} wpadło do wody!");
            if (etap0 == EtapWroga.Ucieczka && w.Etap == EtapWroga.Brak) Meldunki.Add($"{(k == 0 ? "Zero" : "Drugie Zero")} odleciało.");
            if ((etap0 is EtapWroga.Atak or EtapWroga.Odejscie) && w.Etap == EtapWroga.Ucieczka && w.Trafien > 0) Meldunki.Add($"{(k == 0 ? "Zero" : "Drugie Zero")} rezygnuje, odchodzi!");
            if (w.NowyNalot) { w.NowyNalot = false; if (wrogZauwazony) OkrzykNalotu(s, w, k); }
            PociskowWroga += strzalyWroga.Count;
            foreach (var (lufa, wylot, v, smuga) in strzalyWroga)
                pociskiWroga.Add(new Pocisk { P = wylot, V = v, Smuga = smuga, Bron = 100 + 10 * k + lufa, Rodzaj = (byte)Mysliwiec.Lufy[lufa].Bron });
        }
        if (WrogJest && !wrogZauwazony && (Wrogowie[0].P - s.Poz).Dl < 6000)
        {   // obserwator (ktokolwiek z załogi) melduje kierunek „na zegarze” względem dziobu
            wrogZauwazony = true;
            s.Q.Katy(out double kurs, out _, out _);
            var d = Wrogowie[0].P - s.Poz;
            double wzg = Math.Atan2(d.X, -d.Z) - kurs;
            int godz = ((int)Math.Round(wzg / (Math.PI / 6)) % 12 + 12) % 12;
            string wys = d.Y > 150 ? "wyżej" : d.Y < -150 ? "niżej" : "na naszej wysokości";
            Meldunki.Add($"Dwa myśliwce na godzinie {(godz == 0 ? 12 : godz)}, {d.Dl / 1000:F0} km, {wys} — Zero! Strzelcy na stanowiska!");
        }

        for (int i = pociskiWroga.Count - 1; i >= 0; i--)
        {
            var p = pociskiWroga[i];
            var a = p.P;
            p.Krok(dt);
            bool koniec = p.T > Pocisk.CzasZycia || p.P.Y < 0;
            if (!koniec && (p.P - s.Poz).Dl2 < 40 * 40 + p.V.Dl2 * dt * dt * 4 && TrafiaNas(s, a, p.P, out var gdzie))
            {
                var kier = s.Q.OdwrocObroc(p.V.Norm());
                if (p.Bron >= ObronaOkretu.BronOkretu) TrafZOkretu(s, gdzie, kier, (RodzajBroni)p.Rodzaj);
                else { Postrzal(s, gdzie, (RodzajBroni)p.Rodzaj); TrafienieWnetrza(s, gdzie, kier, (RodzajBroni)p.Rodzaj); }
                koniec = true;
            }
            if (koniec) pociskiWroga.RemoveAt(i); else pociskiWroga[i] = p;
        }

        if (trafienOdMeldunku > 0 && czasLotu - meldunekTrafienCzas > 5)
        {
            Meldunki.Add($"Dostajemy! {trafienOdMeldunku} trafień — {miejsceTrafien}" + (miejscaInne.Count > 0 ? $" i {miejscaInne.Count} inne miejsca." : "."));
            trafienOdMeldunku = 0; miejsceTrafien = ""; miejscaInne.Clear(); meldunekTrafienCzas = czasLotu;
        }
    }

    double okrzykCzas = -10; int okrzykKto = -1;

    /// <summary>Okrzyk obserwatora przy wejściu Zero w nalot: skąd idzie („z godziny 2, wysoko”), żeby strzelcy wiedzieli, gdzie patrzeć.
    /// Gdy drugi zaczyna razem z pierwszym (kleszcze, szyk), jeden wspólny okrzyk.</summary>
    void OkrzykNalotu(Samolot s, Mysliwiec w, int k)
    {
        s.Q.Katy(out double kurs, out _, out _);
        var d = w.P - s.Poz;
        int godz = (((int)Math.Round((Math.Atan2(d.X, -d.Z) - kurs) / (Math.PI / 6)) % 12) + 12) % 12;
        if (godz == 0) godz = 12;
        double poz = Math.Sqrt(d.X * d.X + d.Z * d.Z);
        string wys = d.Y > Math.Max(150, 0.35 * poz) ? "wysoko" : d.Y > 120 ? "wyżej" : d.Y < -120 ? "z dołu" : "na naszej wysokości";
        string kto = k == 0 ? "Zero" : "Drugie Zero";
        if (czasLotu - okrzykCzas < 3 && okrzykKto != k) Meldunki.Add($"Oba atakują! {kto} z godziny {godz}, {wys}!");
        else Meldunki.Add($"{kto} atakuje z godziny {godz}, {wys}!");
        okrzykCzas = czasLotu; okrzykKto = k;
    }

    void PojawWroga(Samolot s, double nam, double odl)
    {   // para nadlatuje z jednego kierunku, ~600 m wyżej, skrzydłowy 200 m dalej
        WrogCzas = -1;
        Wrogowie[0].Partner = Wrogowie[1]; Wrogowie[1].Partner = Wrogowie[0];
        Wrogowie[0].Pojaw(s.Poz, nam, odl, 600);
        Wrogowie[1].Pojaw(s.Poz, nam + 0.04, odl + 200, 650);
        wrogZauwazony = false;
    }

    /// <summary>Polecenie (klawisz Home, piloci/host): para Zero od razu, z losowego kierunku. Zwraca meldunek.</summary>
    public string WrogTeraz(Samolot s)
    {
        if (s.NaWodzie) return "Myśliwce tylko w locie.";
        if (WrogJest) return "Myśliwce już są w powietrzu.";
        misjaWroga = Misja;
        PojawWroga(s, los.NextDouble() * 2 * Math.PI, 4000);   // ~40 s do pierwszego nalotu
        return "Test: para Zero nadlatuje (4 km).";
    }

    /// <summary>Odcinek lotu pocisku (świat) w bryle naszego samolotu? gdzie = punkt w układzie modelu.</summary>
    public static bool TrafiaNas(Samolot s, W3 a, W3 b, out W3 gdzie) => TrafiaNas(s.Poz, s.Q, s.SrodekMasyModelu, a, b, out gdzie);

    public static bool TrafiaNas(W3 poz, Kw q, W3 srodekMasy, W3 a, W3 b, out W3 gdzie)
    {
        gdzie = default;
        var la = q.OdwrocObroc(a - poz) + srodekMasy;
        var lb = q.OdwrocObroc(b - poz) + srodekMasy;
        double dl = (lb - la).Dl;
        int n = Math.Max(2, (int)Math.Ceiling(dl / 0.35));
        for (int i = 0; i <= n; i++)
        {
            var p = la + (lb - la) * ((double)i / n);
            if (WBryle(p)) { gdzie = p; return true; }
        }
        return false;
    }

    /// <summary>Bryła trafień PBM-3D w układzie modelu (X prawo, Y od stępki, Z od dziobu do tyłu), z grubsza wg M05.</summary>
    public static bool WBryle(W3 p)
    {
        double x = Math.Abs(p.X), y = p.Y, z = p.Z;
        // kadłub 24,2 m, szer. 2,47; od st. 14 zwęża się i podnosi dno ku ogonowi
        if (z > 0.3 && z < 24.2)
        {
            double pol = z < 2 ? 0.6 + 0.65 * (z - 0.3) / 1.7 : z < 14 ? 1.23 : 1.23 - (z - 14) * 0.07;
            double dno = z < 14 ? 0.15 + (z < 2 ? (2 - z) * 0.4 : 0) : 0.15 + (z - 14) * 0.3;
            if (x < pol && y > dno && y < 4.25) return true;
        }
        // skrzydło (mewa: wnętrze wznosi się do gondoli, dalej prawie płasko), cięciwa 4,4 → 2 m na końcu
        if (x > 1.0 && x < 18)
        {
            double yw = 4.15 + 0.27 * Math.Min(x, 3.6) + 0.015 * Math.Max(0, x - 3.6);
            double cw = 4.4 - 0.16 * Math.Max(0, x - 3.6);
            double le = 6.0 + 0.04 * Math.Max(0, x - 3.6);
            if (Math.Abs(y - yw) < 0.35 && z > le && z < le + cw) return true;
        }
        if (GondolaSilnika(p) >= 0) return true;
        // usterzenie: poziome 8,3 m na st. 22,1 (h 4,7), dwa pionowe na końcach
        if (z > 21.0 && z < 24.0 && (x < 4.15 && Math.Abs(y - 4.7) < 0.2 || Math.Abs(x - 4.15) < 0.2 && y > 4.4 && y < 7.4)) return true;
        return false;
    }

    /// <summary>Który silnik (0 L, 1 P), gdy punkt jest w gondoli; −1 poza.</summary>
    public static int GondolaSilnika(W3 p)
    {
        double x = Math.Abs(p.X);
        if (Math.Abs(x - 3.59) < 0.75 && Math.Abs(p.Y - 4.3) < 0.75 && p.Z > 5.6 && p.Z < 9.2) return p.X < 0 ? 0 : 1;
        return -1;
    }

    readonly double[] ubytekSilnika = new double[2], ubytekGondoli = new double[2];

    /// <summary>Skutek trafienia w naszym samolocie (host).</summary>
    public void Postrzal(Samolot s, W3 g, RodzajBroni r)
    {
        if (s.Brak(g)) return;   // w tym miejscu nie ma już skrzydła albo usterzenia
        TrafienWNas++;
        if (Bronie.Skutek(r) == RodzajBroni.Dzialko20) Trafien20WNas++;   // 20 i 25 mm
        trafienOdMeldunku++;
        // siła wg rodzaju pocisku (Bronie.Obrazenia) × MnoznikObrazen (2026-12-15: mniej trafień, każde groźniejsze)
        var o = Bronie.Obrazenia(r);
        double sila = o.Sila * MnoznikObrazen;
        double ubytek = o.Ubytek * MnoznikObrazen;   // zgadnięte: ok. 4 trafienia 20 mm w jedno miejsce niszczą odcinek
        // 7,7 mm i odłamki granatu tylko dziurawią: same nie urwą silnika, gondoli, skrzydła ani usterzenia (user 2026-12-27);
        // osłabiają odcinek najwyżej do połowy (zgadnięte), dalej może go urwać dopiero działko, przeciążenie albo pożar
        bool drobny = r is RodzajBroni.Km77 or RodzajBroni.Odlamek or RodzajBroni.Km50;
        double najwyzej = drobny ? 0.5 : 1;
        string gdzie;
        int sil = GondolaSilnika(g);
        if (sil >= 0)
        {
            gdzie = sil == 0 ? "silnik lewy" : "silnik prawy";
            // kilka pocisków 20 mm w łoże urywa silnik, w tył gondoli całą gondolę (zgadnięte: ok. 6 i 8 trafień w to samo miejsce)
            if (drobny) { }
            else if (g.Z < 7.4) { if ((ubytekSilnika[sil] += ubytek) > 1.5) s.UrwijSilnik(sil); }
            else if ((ubytekGondoli[sil] += ubytek) > 2) s.UrwijSilnik(sil, true);
            double u = los.NextDouble();
            if (s.SilnikUrwany[sil]) { }
            else if (u < 0.10 * sila) Wywolaj(sil == 0 ? Awaria.PozarSilnikaL : Awaria.PozarSilnikaP, s);
            else if (u < 0.30 * sila) Wywolaj(sil == 0 ? Awaria.WyciekOlejuL : Awaria.WyciekOlejuP, s);
            else if (u < 0.40 * sila) Wywolaj(sil == 0 ? Awaria.IskrownikL : Awaria.IskrownikP, s);
            else if (u < 0.48 * sila) Wywolaj(sil == 0 ? Awaria.PompaPaliwaL : Awaria.PompaPaliwaP, s);
        }
        else if (Math.Abs(g.X) > 1.3 && g.Y > 3.6)
        {
            gdzie = g.X < 0 ? "skrzydło lewe" : "skrzydło prawe";
            s.Postrzel(g, ubytek, najwyzej);
            if (g.Z > 9.5 && Math.Abs(g.X) > 5 && los.NextDouble() < 0.06 * sila) Wywolaj(Awaria.KlapyUszkodzone, s);
        }
        else if (g.Z > 21)
        {
            gdzie = "usterzenie";
            s.Postrzel(g, ubytek, najwyzej);
        }
        else
        {
            int k = 0;
            while (k < 4 && g.Z > PrzedzialS[k + 1]) k++;
            gdzie = "kadłub (przedział " + NazwyPrzedzialow[k] + ")";
            // dziura poniżej linii wodnej (h < 1,3 m): po wodowaniu leci woda (uszczelnianie jak przy przecieku)
            if (g.Y < 1.3)
            {
                double lps = o.Przeciek;
                Przeciek[k] += lps;
                if (PrzeciekMiejsce < 0) { PrzeciekMiejsce = k; uszczelnianie = 0; }
                Awarie.Add(Awaria.PrzeciekKadluba);
                if (Przeciek[k] <= lps + 1e-9) Meldunki.Add($"Dziura w dnie — przedział {NazwyPrzedzialow[k]}! Po wodowaniu będzie ciekło.");
            }
            // pożar w kadłubie: TrafienieWnetrza, gdy pocisk naprawdę przejdzie przez sprzęt pod prądem albo przewód z paliwem
            // radio, radar i tablica mechanika: TrafienieWnetrza (do 2026-12-26 radio i radar psuły się losowo od każdej dziury w tej okolicy)
            // pęknięta szyba: Gra/Uszkodzenia.cs, gdy pocisk naprawdę trafi w oszklenie (do 2026-12-26 losowo z trafienia w tę okolicę)
        }
        // krótko: najwyżej 3 miejsca, reszta jako „i N innych” (cała lista nie mieściła się w wierszu)
        string krotko = gdzie.Replace("kadłub (przedział ", "kadłub ").Replace(" (zbiorniki))", ")").Replace(")", "").Replace("kabina i pokład lotniczy", "kabina");
        if (!miejsceTrafien.Contains(krotko) && !miejscaInne.Contains(krotko))
        {
            if (miejsceTrafien.Split(", ").Length < 3 || miejsceTrafien == "") miejsceTrafien = miejsceTrafien == "" ? krotko : miejsceTrafien + ", " + krotko;
            else miejscaInne.Add(krotko);
        }
    }

    /// <summary>Nasze pociski (host, Strzelanie) we wroga: zwraca true, gdy trafiły (pocisk znika).
    /// rozstrzyga = false: km gracza na innym komputerze — tu tylko obraz i presja, trafienia zgłasza strzelec (TrafienieStrzelca).</summary>
    public bool NaszPocisk(W3 a, W3 b, bool rozstrzyga = true)
    {
        foreach (var w in Wrogowie)
        {
            if (!w.Jest) continue;
            if (!w.Przecina(a, b, out var gdzie))
            {   // chybił, ale przeleciał blisko (smuga widoczna z kabiny) — presja na pilota
                if (w.Walczy)
                {
                    var ab = b - a; double t = Math.Clamp(W3.Dot(w.P - a, ab) / Math.Max(1e-9, ab.Dl2), 0, 1);
                    double d = (a + ab * t - w.P).Dl;
                    if (d < 35 && t > 0 && t < 1) w.Swist(Math.Max(1, d));
                }
                continue;
            }
            if (rozstrzyga) TrafZero(w, gdzie);
            return true;
        }
        return false;
    }

    /// <summary>Host: trafienie zgłoszone przez gracza-strzelca (nr myśliwca, miejsce w jego układzie).</summary>
    public void TrafienieStrzelca(int nr, W3 gdzie)
    {
        if (nr < 0 || nr >= Wrogowie.Length || !Wrogowie[nr].Jest || !(gdzie.Dl < 8)) return;
        TrafZero(Wrogowie[nr], gdzie);
    }

    void TrafZero(Mysliwiec w, W3 gdzie)
    {
        TrafienWroga++;
        bool spadal = w.Etap == EtapWroga.Spada;
        if (w.Trafiony(gdzie) is string m) Meldunki.Add(m);
        if (!spadal && w.Etap == EtapWroga.Spada) Zestrzelone++;            // pilot trafiony
    }
}
