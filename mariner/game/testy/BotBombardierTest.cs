// Bot-bombardier i atak 2. pilota-bota (Sim/BotBombardier.cs): dotnet run -c Release -- bot_bombardier (ok. 1 min)
// Na żądanie: bot_bombardier_tabela (ZIARNA=1-48) — ile bomb i torped trafia; ten sam lot z celownikiem ustawionym dokładnie jako porównanie.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Mariner.Sim;

static class BotBombardierTest
{
    const double Dt = 1.0 / 120;
    static int I(string id) => Kabina.I(id);

    sealed class Lot
    {
        static readonly object zamek = new();
        public Samolot S; public Systemy Y; public BotyZalogi B; public double T; public readonly List<string> Meld = new();
        /// <summary>Okręt odlKm przed dziobem, pod kątem kat od dziobu; rozkaz ataku wydany.</summary>
        public Lot(Geometria geo, int ziarno, double odlKm = 9, double kat = 0, bool bombardier = true, double wys = 450)
        {
            lock (zamek)
            {   // ziarno walki jest statyczne, a loty idą równolegle
                int? zi = Systemy.ZiarnoWrogow; Systemy.ZiarnoWrogow = ziarno;
                try { Y = new Systemy { LosoweAwarie = false }; } finally { Systemy.ZiarnoWrogow = zi; }
            }
            var los = new Random(ziarno); B = new BotyZalogi(ziarno);
            S = new Samolot(geo, 50000); S.Wiatr.Turbulencja = 0.4; S.Wiatr.PredkoscKt = 12; S.Wiatr.ZKierunku = 360 * los.NextDouble();
            S.UstawWPowietrzu(new W3(0, wys, 0), 90 * Jedn.Deg, 140); Y.Misja = new Misja(ziarno); Y.Gotowy(S, true); Y.MechanikAI = true;
            foreach (var st in new[] { "copilot", "engineer", "navigator" }) B.Aktywne.Add(st);
            if (bombardier) B.Aktywne.Add("bombardier");
            B.BezPilota = true; Lec(1);
            Y.Misja.ProbaRozkazu(); Lec(0.1);
            double k = (90 + kat) * Jedn.Deg;
            Y.Misja.CelX = S.Poz.X + Math.Sin(k) * odlKm * 1000; Y.Misja.CelZ = S.Poz.Z - Math.Cos(k) * odlKm * 1000; Y.Misja.CelKursDeg = 360 * los.NextDouble();
        }
        public bool Lec(double sek, Func<bool>? stop = null, Action? pilot = null)
        {
            for (int i = 0; i < sek * 120; i++)
            {
                S.Ster.Pochylenie = S.Ster.Przechylenie = S.Ster.Kierunek = 0; pilot?.Invoke();
                Y.WrogCzas = -1; B.Krok(Dt, S, Y); Y.Krok(Dt, S); S.Krok(Dt); T += Dt;
                foreach (var m in Y.Meldunki) Meld.Add($"{T,4:F0} s: {m}");
                Y.Meldunki.Clear();
                if (stop != null && stop()) return true;
            }
            return false;
        }
        public bool Byl(string t) => Meld.Exists(m => m.Contains(t));
        public bool Koniec => !Y.Misja.AtakTrwa;
    }

    public static void Uruchom(Geometria geo, Action<string, bool, string> spr)
    {
        bool obrona = Systemy.ObronaWlaczona; Systemy.ObronaWlaczona = false;   // ogień okrętu sprawdza test „obrona”
        try
        {
            var proby = new Func<(string, bool, string)[]>[]
            {
                () => {   // nikt nie siedzi u pilotów ani w dziobie: boty same kończą atak
                    var l = new Lot(geo, 5); l.B.Rozkaz(BotyRozkazy.PilotAtakuj, l.Y, l.S);
                    double wysMin = 1e9; bool k = l.Lec(1500, () => { wysMin = Math.Min(wysMin, l.S.Poz.Y); return l.Koniec; });
                    var p = ("same boty: bomby zrzucone, potem torpedy, jest wynik ataku", k && (l.Y.Bomby == 0 && l.Y.ZrzuconeTorpedy > 0 || l.Y.CelTonie > 0) && wysMin > 120,
                        $"po {l.T / 60:F0} min: {Misja.OpisAtaku((int)l.Y.Misja.Atak)}, bomby {l.Y.ZrzuconeBomby}, torpedy {l.Y.ZrzuconeTorpedy}, najniżej {wysMin:F0} m");
                    l.Lec(20);
                    return new[] { p, ("po ataku wraca nawigator, wysokość jak przed atakiem", l.B.Pilot.Tryb == TrybPilota.Nawigator && l.B.Pilot.CelWys > 400, $"{l.B.Pilot.Tryb}, {l.B.Pilot.CelWys:F0} m"),
                        ("tablica zabezpieczona, spust torped cofnięty", !l.Y.K.Wl(I("BOM_AUTOMAT")) && !l.Y.K.Wl(I("TORP_1")) && !l.Y.K.Wl(I("TORP_2")), "") };
                },
                () => {   // pilot-człowiek leci wg P.D.I.; bot sam torped nie rusza
                    var l = new Lot(geo, 6); l.B.BezPilota = false; var bp = new BotPilot(); bool podp = false;
                    bool k = l.Lec(200, () => l.Y.Bomby == 0, () => { var y2 = l.Y; if (!podp) { podp = true; bp.UstawTryb(TrybPilota.Kurs, l.S); } bp.Krok(Dt, l.S, y2, true, () => null); });
                    l.Lec(40, null, () => bp.Krok(Dt, l.S, l.Y, true, () => null));
                    return new[] { ("pilot-człowiek: bot zaznacza okręt, naprowadza głosem i zrzuca serię 4 bomb", k && l.Byl("Bombardier: dziesięć sekund"), $"bomby {l.Y.Bomby}"),
                        ("pilot-człowiek: torpedy zostają jemu", l.Y.ZrzuconeTorpedy == 0 && !l.Y.K.Wl(I("KLUCZ_TORP")), "") };
                },
                () => {   // blokada wyrzutników i rozkaz „nie zrzucaj”
                    var l = new Lot(geo, 7); l.B.BezPilota = false; l.Y.K.Ustaw(I("RYGIEL_BOMB"), 0); var bp = new BotPilot();
                    void P() => bp.Krok(Dt, l.S, l.Y, true, () => null);
                    l.Lec(60, null, P); bool blok = l.Y.Bomby == 4 && !l.Y.CelownikMaCel && l.Byl("tablica 18") && !l.Y.K.Wl(I("RYGIEL_BOMB"));
                    l.Y.K.Ustaw(I("RYGIEL_BOMB"), 1); bool cel = l.Lec(40, () => l.Y.CelownikMaCel, P);
                    l.B.Rozkaz(BotyRozkazy.BombyWstrzymaj, l.Y, l.S); l.Lec(90, null, P);
                    return new[] { ("blokada na tablicy 18: prosi pilotów, sam jej nie rusza, nie zrzuca", blok, ""),
                        ("po odblokowaniu zaznacza cel, „nie zrzucaj” go kasuje i zdejmuje AUTO", cel && l.Y.Bomby == 4 && !l.Y.CelownikMaCel && !l.Y.K.Wl(I("BOM_AUTOMAT")), $"bomby {l.Y.Bomby}") };
                },
                () => {   // człowiek siada w dziobie w trakcie celowania
                    var l = new Lot(geo, 8); l.B.Rozkaz(BotyRozkazy.PilotAtakuj, l.Y, l.S);
                    bool cel = l.Lec(200, () => l.Y.CelownikMaCel); double blad = l.Y.CelownikBlad.Dl;
                    l.B.Aktywne.Remove("bombardier"); l.B.Czlowiek = st => st == "bombardier" ? "gracz" : null; l.Lec(0.3);
                    double po = Math.Sqrt(Math.Pow(l.Y.CelownikCel.X - l.Y.Misja.CelX, 2) + Math.Pow(l.Y.CelownikCel.Z - l.Y.Misja.CelZ, 2));
                    l.Y.UstawCelownik(-1, l.S); int ruszone = 0; l.B.Ruchy = (st, _) => { if (st == "bombardier") ruszone++; }; l.Lec(20);
                    return new[] { ("człowiek w fotelu: celownik bez błędu bota, bot nic nie rusza ani nie zaznacza", cel && blad > 0 && po < 0.5 && ruszone == 0 && !l.Y.CelownikMaCel, $"błąd bota {blad:F0} m, po przejęciu {po:F1} m") };
                },
                () => {   // bez rozkazu ataku nic nie spada
                    var l = new Lot(geo, 9); l.Y.Misja.Atak = StanAtaku.Brak; l.Y.Misja.Etap = EtapMisji.Patrol; l.B.Rozkaz(BotyRozkazy.PilotAtakuj, l.Y, l.S); l.Lec(150);
                    return new[] { ("kontakt bez rozkazu ataku: tablica gotowa, bomby i torpedy zostają", l.Y.Bomby == 4 && l.Y.ZrzuconeTorpedy == 0 && l.Y.K.Wl(I("BOM_GLOWNY")) && l.B.Pilot.Tryb != TrybPilota.Atak, "") };
                },
            };
            var wyn = new (string, bool, string)[proby.Length][];
            Parallel.For(0, proby.Length, i => wyn[i] = proby[i]());
            foreach (var w in wyn) foreach (var (co, ok, ile) in w) spr(co, ok, ile);
        }
        finally { Systemy.ObronaWlaczona = obrona; }
    }

    /// <summary>Statystyka: boty atakują do końca uzbrojenia; „dokładnie” = ten sam lot, ale celownik zaznaczony bez błędów (jak u gracza).</summary>
    public static void Tabela(Geometria geo)
    {
        var p = (Environment.GetEnvironmentVariable("ZIARNA") ?? "1-32").Split('-'); int od = int.Parse(p[0]), ile = int.Parse(p[^1]) - od + 1;
        bool slad = Environment.GetEnvironmentVariable("SLAD") == "1", obrona = Systemy.ObronaWlaczona; Systemy.ObronaWlaczona = Environment.GetEnvironmentVariable("OBRONA") == "1";
        foreach (bool dokl in Environment.GetEnvironmentVariable("BEZ_WZORCA") == "1" ? new[] { false } : new[] { false, true })
        {
            int stracone = 0; var w = new (int B, int TB, int BB, int T, int TT, StanAtaku A, double Min)[ile];
            Parallel.For(0, ile, k =>
            {
                var l = new Lot(geo, od + k); l.B.Rozkaz(BotyRozkazy.PilotAtakuj, l.Y, l.S);
                l.Lec(2400, () => { if (dokl) l.Y.CelownikBlad = W3.Zero; return l.Koniec || l.S.NaWodzie; });
                w[k] = (l.Y.ZrzuconeBomby, l.Y.TrafieniaBomb, l.Y.BliskieBomby, l.Y.ZrzuconeTorpedy, l.Y.TrafieniaTorped, l.Y.Misja.Atak, l.T / 60);
                if (l.S.NaWodzie) System.Threading.Interlocked.Increment(ref stracone);
                if (slad && !dokl) lock (w) { Console.WriteLine($"--- ziarno {od + k}"); foreach (var m in l.Meld) Console.WriteLine("  " + m); }
            });
            double b = Math.Max(1, w.Sum(x => x.B)), t = Math.Max(1, w.Sum(x => x.T));
            Console.WriteLine($"{(dokl ? "celownik dokładny" : "bot-bombardier  ")}: bomby {b:F0}, trafione {w.Sum(x => x.TB) / b:P0}, tuż przy burcie {w.Sum(x => x.BB) / b:P0}; torpedy {t:F0}, trafione {w.Sum(x => x.TT) / t:P0}; "
                + string.Join(", ", w.GroupBy(x => x.A).OrderBy(g => g.Key).Select(g => $"{Misja.OpisAtaku((int)g.Key)} {g.Count()}")) + $"; średnio {w.Average(x => x.Min):F1} min, na wodzie {stracone}");
        }
        Systemy.ObronaWlaczona = obrona;
    }
}
