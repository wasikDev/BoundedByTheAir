// Drugi pilot-bot przy sterach (Sim/BotPilot.cs): dotnet run -c Release -- bot_pilot
using System;
using System.Collections.Generic;
using Mariner.Sim;

static class BotPilotTest
{
    const double Dt = 1.0 / 120;

    sealed class Lot
    {
        static readonly object zamek = new();
        public Samolot S; public Systemy Y; public BotyZalogi B = new(7);
        public double PrzeMax, WysMin, WysMax, IasMin, IasMax; public List<string> Meld = new(); readonly int ziarno;
        public Lot(Geometria geo, double turb = 0.6, double wys = 600, double kt = 140, double kurs = 90, double lb = 50000, int ziarno = 1)
        {
            this.ziarno = ziarno;
            lock (zamek)
            {   // ziarno walki jest statyczne, a próby idą równolegle
                int? zi = Systemy.ZiarnoWrogow; Systemy.ZiarnoWrogow = ziarno;
                try { Y = new Systemy { LosoweAwarie = false }; } finally { Systemy.ZiarnoWrogow = zi; }
            }
            S = new Samolot(geo, lb); S.Wiatr.Turbulencja = turb; S.Wiatr.PredkoscKt = 12;
            S.UstawWPowietrzu(new W3(0, wys, 0), kurs * Jedn.Deg, kt); Y.Misja = new Misja(ziarno); Y.Gotowy(S, true); Y.MechanikAI = true;
            B.Aktywne.Add("copilot"); B.BezPilota = true;
        }
        public void Lec(double sek, Action? co = null)
        {
            PrzeMax = 0; WysMin = IasMin = 1e9; WysMax = IasMax = -1e9;
            for (int i = 0; i < sek * 120; i++)
            {
                S.Ster.Pochylenie = S.Ster.Przechylenie = S.Ster.Kierunek = 0; co?.Invoke();
                B.Krok(Dt, S, Y); Y.Krok(Dt, S); S.Krok(Dt);
                PrzeMax = Math.Max(PrzeMax, Math.Abs(Prze)); WysMin = Math.Min(WysMin, S.Poz.Y); WysMax = Math.Max(WysMax, S.Poz.Y);
                IasMin = Math.Min(IasMin, S.IasKt); IasMax = Math.Max(IasMax, S.IasKt);
                Meld.AddRange(Y.Meldunki); Y.Meldunki.Clear();
            }
        }
        public double Prze { get { S.Q.Katy(out _, out _, out double p); return p / Jedn.Deg; } }
        public double Kurs { get { S.Q.Katy(out double k, out _, out _); return k / Jedn.Deg; } }
        public bool Byl(string t) => Meld.Exists(m => m.Contains(t));
        public override string ToString() => $"kurs {Kurs:F0}°, przechył do {PrzeMax:F0}°, {WysMin:F0}…{WysMax:F0} m, {IasMin:F0}…{IasMax:F0} kt, gaz {S.Ster.Przepustnica[0]:F2}/{S.Ster.Przepustnica[1]:F2}, trymer {S.Ster.TrymWys:F2}, drążek {S.Ster.Pochylenie:F2}, ziarno {ziarno}";
    }
    /// <summary>Na żądanie (bot_pilot_ziarna): krążenie na wielu ziarnach pod atakiem Zero od 20 s, bez obrony strzelców (ZIARNA=1-32; BEZ_ZERO=1);
    /// co pierwsze wyszło z granic i w jakim stanie był wtedy samolot.</summary>
    public static void Ziarna(Geometria geo)
    {
        var p = (Environment.GetEnvironmentVariable("ZIARNA") ?? "1-32").Split('-');
        bool bez = Environment.GetEnvironmentVariable("BEZ_ZERO") == "1";
        int od = int.Parse(p[0]), ile = int.Parse(p[^1]) - od + 1, zle = 0, obrot = 0; var w = new string[ile];
        System.Threading.Tasks.Parallel.For(0, ile, k =>
        {
            var l = new Lot(geo, ziarno: od + k); l.Lec(5); l.Y.WrogCzas = bez ? -1 : 20;
            l.B.Rozkaz(BotyRozkazy.PilotKrazy, l.Y, l.S);
            string kiedy = "", woda = ""; double t = 5;
            string St() => $"{t:F0} s, h {l.S.Poz.Y:F0}, {l.S.IasKt:F0} kt, przechył {l.Prze:F0}, trafień {l.Y.TrafienWNas}, linki {l.S.SprawnoscSterWys:F1}/{l.S.SprawnoscLotek:F1}/{l.S.SprawnoscSterKier:F1}, silniki {l.Y.Dziala[0]}/{l.Y.Dziala[1]}, urwane {l.S.Urwane[0]}/{l.S.Urwane[1]}, drążek {l.S.Ster.Pochylenie:F2}, wolant {l.S.Ster.Przechylenie:F2}, pedały {l.S.Ster.Kierunek:F2}, bot {l.B.Pilot.Steruje}";
            var slad = new List<string>(); int n = 0;   // ostatnie 20 s przed wyjściem z granic
            l.Lec(300, () => { t += Dt; if (n++ % 120 == 0 && kiedy == "" || n % 120 == 0 && kiedy != "" && slad.Count < 32) { double dl = 0, dp = 0; foreach (var ps in l.S.Pasy) if (ps.Strona < 0) dl += ps.Dziury; else dp += ps.Dziury;
                l.S.Q.Katy(out _, out double po, out _);
                slad.Add($"{t:F0}s h{l.S.Poz.Y:F0} {l.S.IasKt:F0}kt prz{l.Prze:F0} poch{po / Jedn.Deg:F0} alfa{l.S.Alfa / Jedn.Deg:F0} beta{l.S.Beta / Jedn.Deg:F0} lotki{l.S.Lotki / l.S.MaxLotki:F2} wys{l.S.SterWys / l.S.MaxSterWys:F2} kier{l.S.SterKier / l.S.MaxSterKier:F2} dziury{dl:F1}/{dp:F1} obr{l.S.Silniki[0].ObrotySilnika:F0}/{l.S.Silniki[1].ObrotySilnika:F0} moc{l.S.Silniki[0].MocW / 745:F0}/{l.S.Silniki[1].MocW / 745:F0} linki{l.S.SprawnoscSterWys:F1}/{l.S.SprawnoscLotek:F1}/{l.S.SprawnoscSterKier:F1} ugi{l.S.Pogiecie[0]:F1}/{l.S.Pogiecie[1]:F1} t{l.Y.TrafienWNas}"); if (kiedy == "" && slad.Count > 20) slad.RemoveAt(0); }
                if (kiedy == "" && (l.S.Poz.Y < 540 || l.S.Poz.Y > 660 || Math.Abs(l.Prze) > 27)) kiedy = St(); if (woda == "" && l.S.NaWodzie) woda = St(); });
            if (l.PrzeMax > 60) System.Threading.Interlocked.Increment(ref obrot);
            if (kiedy != "") System.Threading.Interlocked.Increment(ref zle);
            w[k] = $"{od + k,4} {(kiedy == "" ? "OK " : "ŹLE")} trafień {l.Y.TrafienWNas}, {l.WysMin:F0}…{l.WysMax:F0} m, przechył do {l.PrzeMax:F0}" + (kiedy == "" ? "" : $"\n       granice: {kiedy}\n       woda: {woda}\n       koniec: {St()}" + (Environment.GetEnvironmentVariable("SLAD") == "1" ? "\n         " + string.Join("\n         ", slad) : ""));
        });
        foreach (var x in w) Console.WriteLine(x);
        Console.WriteLine($"poza granicami {zle} z {ile}, przechył ponad 60° (utrata panowania albo rozbicie) {obrot}");
    }
    static double Blad(double a, double b) => Math.Abs(Math.IEEERemainder(a - b, 360));

    static void Linka(Lot l, string id, double zycie) => l.Y.Instalacje[l.Y.Instalacja(id)].Zycie = zycie;
    static (string, bool, string)[] Uszkodzony(Geometria geo, string co, Action<Lot>? stale, Action<Lot>? raz)
    {
        var l = new Lot(geo); l.Lec(5); l.Y.WrogCzas = -1; l.B.Rozkaz(BotyRozkazy.PilotKrazy, l.Y, l.S); l.Lec(40);
        raz?.Invoke(l); l.Lec(200, () => stale?.Invoke(l));
        return new[] { ($"krążenie, {co}: trzyma wysokość i przechył", l.WysMin > 540 && l.WysMax < 660 && l.PrzeMax < 27, $"{l}") };
    }

    public static void Uruchom(Geometria geo, Action<string, bool, string> sprawdz)
    {
        var proby = new Func<(string, bool, string)[]>[]
        {
            () => {   // spokojny lot 5 min, potem powrót pilota
                var l = new Lot(geo); l.Y.K.Ustaw(Kabina.I("TRYM_W"), 0.12f); l.Y.K.Ustaw(Kabina.I("TRYM_K"), -0.05f); l.Lec(60); l.Lec(240);
                var a = ("trzyma kurs, wysokość i prędkość", Blad(l.Kurs, 90) < 4 && l.WysMin > 560 && l.WysMax < 640 && l.IasMin > 128 && l.IasMax < 152 && l.PrzeMax < 10, $"{l}");
                double dr = Math.Abs(l.S.Ster.Pochylenie); bool trym = Math.Abs(l.Y.K.W[Kabina.I("TRYM_W")] - 0.12f) < 1e-6 && Math.Abs(l.Y.K.W[Kabina.I("TRYM_K")] + 0.05f) < 1e-6; l.B.BezPilota = false; l.Lec(5);
                return new[] { a, ("oddaje stery od razu, trymery nietknięte", !l.B.Pilot.Steruje && l.Byl("oddaję stery") && Math.Abs(l.S.Ster.Pochylenie) < 1e-9 && trym, $"drążek {dr:F2}, po 5 s Vy {l.S.Vy:F1} m/s, {l}") };
            },
            () => {   // przejęcie w zakręcie i opadaniu, nisko, z klapami
                var l = new Lot(geo, wys: 90, kt: 100); l.S.KlapyKat = 0.5; l.Y.K.Ustaw(Kabina.I("KLAPY"), 1);
                l.S.Q = Kw.ZKatow(90 * Jedn.Deg, -3 * Jedn.Deg, 35 * Jedn.Deg); l.Lec(20); double min = l.WysMin; l.Lec(160);
                return new[] { ("przejęcie nisko w zakręcie z klapami: wyprowadza i wznosi się na 500 ft", min > 45 && l.S.Poz.Y is > 135 and < 180 && l.S.KlapyKat < 0.03 && Math.Abs(l.Prze) < 8, $"najniżej {min:F0} m, klapy {l.S.KlapyKat:F2}, {l}") };
            },
            () => {   // ciężki, burza
                var l = new Lot(geo, turb: 4.6, wys: 900, lb: 54000); l.Lec(180);
                return new[] { ("chmura burzowa: utrzymuje samolot", l.PrzeMax < 35 && l.WysMin > 700 && l.IasMin > 90 && Blad(l.Kurs, 90) < 20, $"{l}") };
            },
            () => {   // jeden silnik
                var l = new Lot(geo); l.Lec(20); l.Y.K.Ustaw(Kabina.I("ZAP_L"), 0); l.Y.K.Ustaw(Kabina.I("CHOR_L"), 1); l.Lec(240);
                return new[] { ("lewy silnik stoi: leci dalej prosto", !l.Y.Dziala[0] && l.PrzeMax < 25 && l.IasMin > 90 && l.S.Poz.Y > 400 && Blad(l.Kurs, 90) < 12, $"{l}") };
            },
            () => {   // bez silników
                var l = new Lot(geo, wys: 300); l.S.Wiatr.PredkoscKt = 5; l.Y.K.Ustaw(Kabina.I("ZAP_L"), 0); l.Y.K.Ustaw(Kabina.I("ZAP_P"), 0); double vy = 0;
                l.Lec(200, () => { if (!l.S.NaWodzie && l.S.WysNadWoda < 3) vy = l.S.Vy; });
                return new[] { ("bez silników: szybuje i siada na wodzie", l.Byl("oba silniki stoją") && l.S.NaWodzie && vy > -3 && !l.S.Urwane[0] && !l.S.Urwane[1] && !l.B.Pilot.Steruje, $"tuż nad wodą Vy {vy:F1} m/s, uderzenie {l.S.MaxUderzenieG:F1} g, kadłub rozbity {l.Y.KadlubRozbity}, {l}") };
            },
            () => {   // rozkazy: nawigator i krążenie
                var l = new Lot(geo); l.B.Aktywne.Add("navigator"); l.Lec(5); l.Y.WrogCzas = -1;   // bez Zero: lot trwa 14 min, a niebroniony samolot bywał strącany (walkę sprawdzają wrog i boty_celnosc)
                l.B.Rozkaz(BotyRozkazy.PilotNawigator, l.Y, l.S);
                double nam = l.Y.Misja.SektorNamiarDeg * Jedn.Deg, r = l.Y.Misja.SektorOdlKm * 1000, x = Math.Sin(nam) * r, z = -Math.Cos(nam) * r;
                double Odl() => Math.Sqrt(Math.Pow(l.S.Poz.X - x, 2) + Math.Pow(l.S.Poz.Z - z, 2));
                double o0 = Odl(); l.Lec(240); double o1 = Odl();
                var a = ("kurs nawigatora: zbliża się do sektora", o0 - o1 > 10000 && l.PrzeMax < 27, $"{o0 / 1000:F0} → {o1 / 1000:F0} km, {l}");
                double cx = l.S.Poz.X, cz = l.S.Poz.Z, maks = 0; l.B.Rozkaz(BotyRozkazy.PilotKrazy, l.Y, l.S);
                l.Lec(600, () => maks = Math.Max(maks, Math.Sqrt(Math.Pow(l.S.Poz.X - cx, 2) + Math.Pow(l.S.Poz.Z - cz, 2))));
                return new[] { a, ("krążenie: zostaje w okolicy i na wysokości", maks < 7000 && l.WysMin > 540 && l.WysMax < 660 && l.PrzeMax < 27, $"do {maks / 1000:F1} km, {l}") };
            },
            // krążenie po postrzale: stałe uszkodzenia zamiast losowej walki, granice jak w zwykłym krążeniu
            () => Uszkodzony(geo, "dziury w prawym skrzydle, lotki na pół linki", l => Linka(l, "LINKA_LOT", 0.5), l => { foreach (var p in l.S.Pasy) if (p.Strona > 0) p.Dziury = 0.55; }),
            () => Uszkodzony(geo, "staje prawy silnik, nikt nie robi chorągiewki", null, l => l.Y.K.Ustaw(Kabina.I("ZAP_P"), 0)),
            () => Uszkodzony(geo, "przerwana linka steru wysokości", l => Linka(l, "LINKA_WYS", 0), null),
            () => Uszkodzony(geo, "przerwana linka lotek", l => Linka(l, "LINKA_LOT", 0), null),
            () => {   // P.D.I. od bombardiera
                var l = new Lot(geo, wys: 450); l.Lec(5);
                l.Y.K.Ustaw(Kabina.I("BOM_GLOWNY"), 1);   // MASTER ON zasila celownik i P.D.I.
                l.Y.CelownikMaCel = true; l.Y.CelownikCel = new W3(9000, 0, 1500);
                double min = 1e9; l.Lec(170, () => min = Math.Min(min, Math.Sqrt(Math.Pow(l.S.Poz.X - 9000, 2) + Math.Pow(l.S.Poz.Z - 1500, 2))));
                return new[] { ("P.D.I.: przelatuje nad celem bombardiera, potem prosto", min < 100 && !l.Y.CelownikMaCel && Math.Abs(l.Prze) < 8, $"minął o {min:F0} m, {l}") };
            },
            () => {   // autopilot włączony przez pilota
                var l = new Lot(geo);
                foreach (var (id, v) in new[] { ("AP_KLATKA_K", 1f), ("AP_KLATKA_H", 1f), ("AP_ZAWOR_1", 1.5f), ("AP_ZAWOR_2", 1.5f), ("AP_ZAWOR_3", 1.5f), ("AP_BLOKADA", 1f), ("AP", 1f), ("KURS_AP", 90f) }) l.Y.K.Ustaw(Kabina.I(id), v);
                l.B.BezPilota = false; l.Lec(8); bool ap = l.Y.ApWlaczony; l.B.BezPilota = true; l.Lec(60); bool nadal = l.Y.ApWlaczony;
                l.B.Rozkaz(BotyRozkazy.PilotKrazy, l.Y, l.S); l.Lec(60);
                return new[] { ("autopilot: pilnuje go, na rozkaz krążenia wyłącza", ap && nadal && !l.Y.ApWlaczony && l.PrzeMax is > 10 and < 27, $"AP {ap}/{nadal}/{l.Y.ApWlaczony}, {string.Join(" | ", l.Meld)}, {l}") };
            },
            () => {   // rozbieg porzucony i kotwica
                var s = new Lot(geo); s.S.UstawNaWodzie(new W3(0, 0, 0), 70 * Jedn.Deg); s.Y.PoUstawieniu(s.S, false); s.Lec(3); bool cisza = !s.B.Pilot.Steruje;
                s.B.BezPilota = false; s.Y.K.Ustaw(Kabina.I("PRZEP_L"), 0.9f); s.Y.K.Ustaw(Kabina.I("PRZEP_P"), 0.9f);
                for (int i = 0; i < 60 && s.S.PoWodzieKt < 35; i++) s.Lec(1);
                double v = s.S.PoWodzieKt; s.B.BezPilota = true; s.Lec(60);
                return new[] { ("na wodzie: stojącego nie rusza, porzucony rozbieg przerywa", cisza && v > 30 && s.S.NaWodzie && s.S.PoWodzieKt < 12 && !s.B.Pilot.Steruje, $"z {v:F0} do {s.S.PoWodzieKt:F0} kt") };
            },
            () => {   // pożar silnika: mechanik odcina paliwo i zamyka osłony, bot-pilot od razu daje chorągiewkę
                var l = new Lot(geo); l.Lec(10); l.Y.Wywolaj(Awaria.PozarSilnikaL, l.S); double t = 0, zgasl = -1, chor = -1;
                l.Lec(150, () => { t += 1.0 / 120; if (chor < 0 && l.Y.K.Wl(Kabina.I("CHOR_L"))) chor = t; if (zgasl < 0 && l.Y.PozarSilnika[0] <= 0) zgasl = t; });
                int gada = l.Meld.FindAll(m => m.Contains("chorągiewce — najpierw")).Count;
                return new[] { ("pożar silnika: chorągiewka do 3 s, zgaszony w 15–40 s, leci dalej", chor is > 0 and < 3 && zgasl is > 15 and < 40 && l.Y.Oslony[0] < 0.2 && l.Y.Dziala[1] && l.WysMin > 400 && gada == 0, $"chorągiewka {chor:F1} s, zgasł {zgasl:F0} s, {l}") };
            },
            () => {   // pożar zbiornika w skrzydle: bot-pilot nurkuje, ogień gaśnie, wraca na wysokość
                var l = new Lot(geo, wys: 1200); l.Lec(10); l.Y.Wywolaj(Awaria.PozarZbiornikaP, l.S); double t = 0, zgasl = -1;
                l.Lec(90, () => { t += 1.0 / 120; if (zgasl < 0 && l.Y.PozarSkrzydla[1] <= 0) zgasl = t; });
                double vMax = l.IasMax, hMin = l.WysMin; l.Lec(120); bool cale = !l.S.UrwaneCale[0] && !l.S.UrwaneCale[1];
                return new[] { ("pożar zbiornika w skrzydle: nurkowanie gasi w 90 s, bez przekroczenia Vne", zgasl > 0 && cale && vMax < l.S.Vne && hMin > 290, $"zgasł po {zgasl:F0} s, do {vMax:F0} kt, najniżej {hMin:F0} m, {l}") };
            },
        };
        if (Environment.GetEnvironmentVariable("PROBA") is { Length: > 0 } nr) proby = Array.ConvertAll(nr.Split(','), n => proby[int.Parse(n)]);   // tylko wybrane próby
        var w = new (string, bool, string)[proby.Length][];
        System.Threading.Tasks.Parallel.For(0, proby.Length, i => w[i] = proby[i]());
        foreach (var g in w) foreach (var (co, ok, ile) in g) sprawdz(co, ok, ile);
    }
}
