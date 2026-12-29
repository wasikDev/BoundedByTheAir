using System;
using Mariner.Sim;

/// <summary>Postawa stojącej załogi przy przeciążeniach (Sim/PostawaZalogi.cs, 2026-12-21): lot spokojny i zakręt skoordynowany
/// nie przewracają; popchnięcie drążka (bliskie 0 g) i ostry ślizg tak; ciężkie g spowalnia chód; kołysanie na wodzie nie przewraca.</summary>
static class PostawaTest
{
    public static int Bledy;
    const double Dt = 1.0 / 120;

    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {j} (oczekiwane {min}…{max})");
    }

    // stojący: pokład lotniczy za pilotami (s 4,6) i pokład główny przy strzelcach burtowych (s 14,4)
    static readonly (string Nazwa, W3 Stopy)[] Miejsca = { ("pokład lotniczy", new W3(0, 2.25, 4.6)), ("burty", new W3(0, 1.05, 14.4)) };

    class Obs
    {
        public PostawaZalogi[] P = { new(), new() };
        public double MinPion = 9, MaxPion = -9, MaxBok, MinChod = 1;
        public void Krok(Samolot s)
        {
            for (int i = 0; i < P.Length; i++)
            {
                var r = Miejsca[i].Stopy + new W3(0, 1.0, 0) - s.SrodekMasyModelu;
                P[i].NaWodzie = s.NaWodzie;
                P[i].Krok(Dt, PostawaZalogi.Odczuwana(PostawaZalogi.Sila(s.SilaWlasciwa, s.Q), s.Om, s.Eps, r));
                MinPion = Math.Min(MinPion, P[i].Pion); MaxPion = Math.Max(MaxPion, P[i].Pion);
                MaxBok = Math.Max(MaxBok, P[i].Bok); MinChod = Math.Min(MinChod, P[i].MnoznikChodu);
            }
        }
        public int Upadki => P[0].Upadki + P[1].Upadki;
        public override string ToString() => $"pion {MinPion:F2}…{MaxPion:F2} g, odchylenie maks. {Math.Atan(MaxBok) / Jedn.Deg:F0}°, chód min. {MinChod:F2}, upadki {P[0].Upadki}/{P[1].Upadki}";
    }

    static Samolot Lot()
    {
        Ocean.UstawStan(1.0);
        var s = new Samolot(Program_Geo, 50000);
        s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        s.UstawWPowietrzu(new W3(0, 3000 * Jedn.Ft, 0), 0, 140);
        s.Ster.Obroty[0] = s.Ster.Obroty[1] = (2300 - 1200) / 1600.0;
        s.Ster.Przepustnica[0] = s.Ster.Przepustnica[1] = 0.7;
        return s;
    }

    static double iP;
    /// <summary>Drążek trzyma Vy ≈ 0, lotki przechylenie celPrze, ster kierunku zeruje ślizg.</summary>
    static void Autopilot(Samolot s, double celPrzeDeg)
    {
        s.Q.Katy(out _, out double poch, out double prze);
        double e = -s.Vy; iP = Math.Clamp(iP + e * Dt, -30, 30);
        double celPoch = Math.Clamp(1.0 * e + 0.3 * iP, -10, 15);
        // pilot dobiera wychylenie steru; od 115 kt potrzebuje na nie więcej siły (Samolot.Wychylenie), najwyżej tyle, ile ma jeden człowiek
        double opor = Math.Max(1, s.IasKt * s.IasKt / (s.VPelnySterWys * s.VPelnySterWys));
        s.Ster.Pochylenie = Math.Clamp(opor * (0.15 * (celPoch - poch / Jedn.Deg) - 2.0 * s.Om.X + 0.02 * Math.Abs(celPrzeDeg)), -1, 1);
        s.Ster.Przechylenie = Math.Clamp(1.5 * (celPrzeDeg * Jedn.Deg - prze) + 0.8 * s.Om.Z, -1, 1);
        s.Ster.Kierunek = Math.Clamp(3 * s.Beta, -1, 1);
    }

    public static Geometria Program_Geo = null!;

    public static void Uruchom(Geometria geo)
    {
        Program_Geo = geo;
        {   // analitycznie: lot poziomy = 1 g w dół; obrót wokół osi pionowej ciągnie na zewnątrz
            var g = PostawaZalogi.Odczuwana(new W3(0, Jedn.G, 0), W3.Zero, W3.Zero, new W3(0, 0, -10));
            S("lot poziomy: odczuwane g w dół", -g.Y / Jedn.G, 0.999, 1.001, "g");
            var gw = PostawaZalogi.Odczuwana(new W3(0, Jedn.G, 0), new W3(0, 0.5, 0), W3.Zero, new W3(0, 0, -10));
            S("odchylanie 0,5 rad/s, 10 m przed środkiem masy: ciągnie do przodu", -gw.Z, 2.4, 2.6, "m/s²");
        }
        {
            var s = Lot(); var o = new Obs(); iP = 0;
            for (int i = 0; i < 120 * 25; i++) { Autopilot(s, 0); s.Krok(Dt); if (i > 120 * 5) o.Krok(s); }
            Console.WriteLine($"  lot poziomy 140 kt: {o}");
            S("lot poziomy: nikt się nie przewraca", o.Upadki, 0, 0);
            S("lot poziomy: najmniej g w podłogę", o.MinPion, 0.9, 1.1, "g");
        }
        {
            var s = Lot(); var o = new Obs(); iP = 0;
            for (int i = 0; i < 120 * 5; i++) { Autopilot(s, 0); s.Krok(Dt); }
            for (int i = 0; i < 120 * 30; i++) { Autopilot(s, 30); s.Krok(Dt); if (i > 120 * 8) o.Krok(s); }
            s.Q.Katy(out _, out _, out double prze);
            Console.WriteLine($"  zakręt skoordynowany (przechylenie {prze / Jedn.Deg:F0}°, ślizg {s.Beta / Jedn.Deg:F1}°): {o}");
            S("zakręt 30° skoordynowany: nikt się nie przewraca", o.Upadki, 0, 0);
            S("zakręt 30°: g w podłogę", o.MaxPion, 1.05, 1.3, "g");
        }
        {
            var s = Lot(); var o = new Obs(); iP = 0;
            for (int i = 0; i < 120 * 5; i++) { Autopilot(s, 0); s.Krok(Dt); }
            for (int i = 0; i < 120 * 3; i++) { s.Ster.Pochylenie = -1; s.Krok(Dt); o.Krok(s); }
            Console.WriteLine($"  drążek do przodu 3 s: {o}");
            S("popchnięcie drążka: przewraca stojących (prawie 0 g)", o.Upadki, 1, 99);
            S("popchnięcie drążka: najmniej g w podłogę", o.MinPion, -3, 0.35, "g");
            for (int i = 0; i < 120 * 12; i++) { Autopilot(s, 0); s.Krok(Dt); o.Krok(s); }
            S("po wyrównaniu wstają (0 = obaj stoją)", (int)o.P[0].S + (int)o.P[1].S, 0, 0);
        }
        {
            var s = Lot(); var o = new Obs(); iP = 0;
            for (int i = 0; i < 120 * 5; i++) { Autopilot(s, 0); s.Krok(Dt); }
            for (int i = 0; i < 120 * 1.5; i++) { s.Ster.Pochylenie = 0.8; s.Krok(Dt); o.Krok(s); }
            Console.WriteLine($"  ściągnięcie drążka 1,5 s (Nz maks. {s.PrzeciazenieMax:F1}): {o}");
            S("ściągnięcie: g w podłogę rośnie", o.MaxPion, 1.8, 3.5, "g");
            S("ściągnięcie: chód wolniejszy", o.MinChod, 0, 0.9);
        }
        {
            var s = Lot(); var o = new Obs(); iP = 0;
            for (int i = 0; i < 120 * 5; i++) { Autopilot(s, 0); s.Krok(Dt); }
            for (int i = 0; i < 120 * 4; i++) { s.Ster.Kierunek = 1; s.Ster.Przechylenie = 0; s.Krok(Dt); o.Krok(s); }
            Console.WriteLine($"  pełny ster kierunku 4 s (ślizg {s.Beta / Jedn.Deg:F0}°): {o}");
        }
        foreach (double morze in new[] { 1.0, 1.8 })
        {   // na wodzie, silniki na biegu jałowym, 60 s kołysania
            Ocean.UstawStan(morze);
            var s = new Samolot(geo, 50000); var o = new Obs();
            s.UstawNaWodzie(W3.Zero, 0);
            for (int i = 0; i < 120 * 70; i++) { s.Krok(Dt); if (i > 120 * 10) o.Krok(s); }
            Console.WriteLine($"  na wodzie, morze {morze:F1}: {o}");
            S($"kołysanie na wodzie (morze {morze:F1}): nikt się nie przewraca", o.Upadki, 0, 0);
        }
        Ocean.UstawStan(1.0);
        Lot2(geo);
        Chwyt3(geo);
        Powierzchnie(geo);
        LotBokiem(geo);
        PrzechylBezChwytu(geo);
        KazdePolozenie(geo);
        Ragdoll4(geo);
        MiejscaNaprawy(geo);
        Szarpniecia(geo);
        PasWodaMijanie(geo);
    }

    /// <summary>2026-12-22: rzucanie samolotem w chmurze burzowej wybija stojących z równowagi, pasat i szkwały nie; Shift trzyma.</summary>
    static void Szarpniecia(Geometria geo)
    {
        var wn = new Wnetrze(geo.Wnetrze);
        var miejsca = new[] { ("pokład lotniczy", new W3(0, 2.25, 4.6)), ("burty", new W3(0, 1.05, 14.4)), ("tunel ogonowy", new W3(0, 3.6, 21.5)) };
        foreach (var rp in new[] { RodzajPogody.Pogodnie, RodzajPogody.Szkwaly, RodzajPogody.Burza })
        {
            Pogoda.Ustaw(rp, 5);
            var s = new Samolot(geo, 50000); iP = 0;
            s.Wiatr.PredkoscKt = Pogoda.WiatrKt; s.Wiatr.Turbulencja = Pogoda.Turb;
            s.UstawWPowietrzu(new W3(0, 900, 0), 0, 140);
            s.Ster.Obroty[0] = s.Ster.Obroty[1] = 0.69; s.Ster.Przepustnica[0] = s.Ster.Przepustnica[1] = 0.7;
            var bez = new PostawaZalogi[3]; var trz = new PostawaZalogi[3]; var chwieje = new double[3]; var maks = new double[3]; var ran = new double[3];
            for (int k = 0; k < 3; k++) { bez[k] = new PostawaZalogi(); trz[k] = new PostawaZalogi { Chwyt = true }; }
            for (int i = 0; i < 120 * 125; i++)
            {
                Autopilot(s, 0); s.Krok(Dt);
                if (i < 600) continue;
                for (int k = 0; k < 3; k++)
                {
                    var st = miejsca[k].Item2;
                    var g = PostawaZalogi.Odczuwana(PostawaZalogi.Sila(s.SilaWlasciwa, s.Q), s.Om, s.Eps, st + new W3(0, 1, 0) - s.SrodekMasyModelu);
                    bez[k].Krok(Dt, g);
                    if (bez[k].OstatnieUderzenie > 0) { ran[k] += Math.Clamp((bez[k].OstatnieUderzenie - PostawaZalogi.ProgUrazu) / 4, 0, 1); bez[k].OstatnieUderzenie = 0; }   // szansa z RanyZalogi.Uderzenie
                    if (k != 1) trz[k].Krok(Dt, g, false, st, wn);   // przy burtach ze środka nie ma czego się złapać
                    maks[k] = Math.Max(maks[k], bez[k].Szarpniecie);
                    if (bez[k].Szarpniecie > PostawaZalogi.SzarpZatacza) chwieje[k] += Dt;
                }
            }
            for (int k = 0; k < 3; k++) Console.WriteLine($"  {rp}, {miejsca[k].Item1}: 2 min, upadki {bez[k].Upadki}, chwieje się {chwieje[k]:F0} s, szarpnięcie maks. {maks[k]:F2}; z chwytem {trz[k].Upadki}; spodziewanych obić {ran[k]:F1}");
            int u = bez[0].Upadki + bez[1].Upadki + bez[2].Upadki;
            if (rp == RodzajPogody.Burza) { S("burza: z tyłu upada bez chwytu", bez[1].Upadki + bez[2].Upadki, 2, 25); S("burza: trzymający się stoi", trz[0].Upadki + trz[2].Upadki, 0, 0); }
            else S($"{rp}: nikt nie upada", u, 0, 0);
        }
        Pogoda.Ustaw(RodzajPogody.Pogodnie, 1944, false);
    }

    /// <summary>2026-12-22: strzelec burtowy na pasie, brodzenie w wodzie, mijanie się.</summary>
    static void PasWodaMijanie(Geometria geo)
    {
        var p = new PasStrzelca();
        for (int i = 0; i < 240; i++) p.Krok(Dt, new W3(0, -Jedn.G, 0));
        S("pas: w spokojnym locie stoi prosto", p.Wychylenie.Dl, 0, 0.001, "m");
        for (int i = 0; i < 240; i++) p.Krok(Dt, new W3(0.25 * Jedn.G, -Jedn.G, 0));
        S("pas: 0,25 g w bok wychyla", p.Wychylenie.X, 0.08, 0.2, "m"); S("pas: przy 0,25 g dalej strzela", p.WisiNaPasie ? 1 : 0, 0, 0);
        double mx = 0; for (int i = 0; i < 240; i++) { p.Krok(Dt, new W3(3 * Jedn.G, 1 * Jedn.G, 0)); mx = Math.Max(mx, p.Wychylenie.Dl); }
        S("pas: 3 g w bok na plecach — nie dalej niż luz", mx, 0.3, PasStrzelca.Luz + 0.001, "m"); S("pas: wisi, nie strzela", p.WisiNaPasie ? 1 : 0, 1, 1);
        for (int i = 0; i < 360; i++) p.Krok(Dt, new W3(0, -Jedn.G, 0));
        S("pas: po uspokojeniu wraca do km", p.Wychylenie.Dl + (p.WisiNaPasie ? 9 : 0), 0, 0.02, "m");
        double sucho = Systemy.ChodWWodzie(Systemy.GlebokoscWody(9, 1.05, _ => 0)), pas = Systemy.GlebokoscWody(9, 1.05, k => k == 2 ? 13 : 0);
        S("woda: na sucho bez zmian", sucho, 1, 1); S("woda: 13 m³ w przedziale środkowym, głębokość nad pokładem", pas, 0.75, 0.95, "m");
        S("woda: po pas idzie się wolno", Systemy.ChodWWodzie(pas), 0.34, 0.5); S("woda: na pokładzie lotniczym nad zalaną kuchnią sucho", Systemy.GlebokoscWody(5, 2.25, _ => 5), 0, 0, "m");
        // dwóch idzie na siebie w osi, przejście między łóżkami: miną się, ale wolno
        var wn = new Wnetrze(geo.Wnetrze); var a = new W3(0, 1.05, 8.6); var b = new W3(0.01, 1.05, 9.6); double t = 0;
        for (; t < 20 && a.Z < 9.5; t += Dt)
        {
            W3 Krok(W3 ja, double ds, W3 inny) { var (m, x, z) = PostawaZalogi.Mijanie(ja, 0, ds, inny); var (nx, h, ns) = wn.Ruch(ja.X, ja.Y, ja.Z, x * Dt, ds * m + z * Dt); return new W3(nx, h, ns); }
            var a2 = Krok(a, 1.4 * Dt, b); b = Krok(b, -1.4 * Dt, a); a = a2;
        }
        S("mijanie w przejściu między łóżkami: przechodzą, wolniej niż w pustym (0,64 s)", t, 0.7, 4, "s");
    }

    /// <summary>2026-12-21: bot-mechanik przy kablu wieżyczki ogonowej stał pod kadłubem w powietrzu. Każde miejsce pracy
    /// przy każdej instalacji (siatka punktów w jej pudłach) musi mieć stanie na podłodze w kadłubie, nie dalej niż ~2,5 m.</summary>
    static void MiejscaNaprawy(Geometria geo)
    {
        var wn = new Wnetrze(geo.Wnetrze);
        if (!wn.Jest) return;
        var y = new Systemy();
        int zle = 0, ile = 0; double maxOdl = 0; string gorsze = "";
        foreach (var ins in y.Instalacje)
            foreach (var (mn, mx) in ins.Pudla)
                for (int i = 0; i <= 4; i++) for (int j = 0; j <= 2; j++) for (int k = 0; k <= 2; k++)
                {
                    ins.Miejsce = new W3(mn.X + (mx.X - mn.X) * j / 2, mn.Y + (mx.Y - mn.Y) * k / 2, mn.Z + (mx.Z - mn.Z) * i / 4);
                    if (ins.MiejscePracy() is not W3 m) continue;
                    ile++;
                    var st = wn.MiejsceDoStania(m);
                    bool ok = st is W3 p && wn.Podloga(p.X, p.Z, p.Y) is double fl && Math.Abs(fl - p.Y) < 0.01 && Math.Abs(p.X) <= wn.PolSzer(p.Z, p.Y + 0.9);
                    if (!ok) { zle++; gorsze = $"{ins.Id} przy {m.X:F2}/{m.Y:F2}/{m.Z:F2}"; continue; }
                    var r = (W3)st! + new W3(0, 1.2, 0) - m;   // ręce stojącego vs miejsce pracy
                    if (r.Dl > maxOdl) { maxOdl = r.Dl; if (r.Dl > 2.5) gorsze = $"{ins.Id}: {r.Dl:F1} m od {m.X:F2}/{m.Y:F2}/{m.Z:F2}"; }
                }
        Console.WriteLine($"  miejsca napraw: {ile} punktów, bez stania {zle}, ręce najdalej {maxOdl:F2} m {(gorsze != "" ? "(" + gorsze + ")" : "")}");
        S("każde miejsce naprawy ma stanie na podłodze w kadłubie (bez stania)", zle, 0, 0);
    }

    // ---------------- etap 4: ragdoll awatara ----------------
    static void Ragdoll4(Geometria geo)
    {
        var wn = new Wnetrze(geo.Wnetrze);
        if (!wn.Jest) return;
        bool wKadlubie(RagdollZalogi r)
        {
            foreach (var p in r.P) if (double.IsNaN(p.X + p.Y + p.Z) || Math.Abs(p.X) > wn.PolSzer(p.Z, p.Y) + 0.02) return false;
            return true;
        }
        double Rozciagniecie(RagdollZalogi r)
        {   // największa zmiana długości kości (udo, łydka, ręka) względem postawy stojącej, m
            double m = 0;
            foreach (var (a, b, l) in new[] { (RagdollZalogi.BiodroL, RagdollZalogi.KolanoL, 0.45), (RagdollZalogi.KolanoP, RagdollZalogi.StopaP, 0.45), (RagdollZalogi.BarkL, RagdollZalogi.LokiecL, 0.291) })
                m = Math.Max(m, Math.Abs((r.P[a] - r.P[b]).Dl - l));
            return m;
        }
        {   // upadek na pokład lotniczy przy 1 g
            var stopy = new W3(0, 2.25, 4.6);
            var r = new RagdollZalogi(); r.ZPostawy(stopy, 0.4);
            for (int i = 0; i < 60 * 3; i++) r.Krok(1.0 / 60, new W3(0.3 * Jedn.G, -Jedn.G, 0), stopy + new W3(0, 0.16, 0), 0.06, null, wn);
            double maxY = 0; foreach (var p in r.P) maxY = Math.Max(maxY, p.Y);
            Console.WriteLine($"  ragdoll leży: miednica h {r.P[0].Y:F2}, najwyżej {maxY:F2}, rozciągnięcie kości {Rozciagniecie(r):F3} m");
            S("ragdoll leżący: wszystko nisko nad pokładem (najwyższy punkt)", maxY, 2.25, 2.85, "m");
            S("ragdoll leżący: kości trzymają długość", Rozciagniecie(r), 0, 0.05, "m");
            S("ragdoll leżący: w kadłubie (1)", wKadlubie(r) ? 1 : 0, 1, 1);
        }
        {   // miotanie: losowe g ±3 g, miednica goni kulę ciała z PostawaZalogi przez 30 s
            var los = new Random(11); var cm = new Samolot(geo, 50000).SrodekMasyModelu;
            var p = new PostawaZalogi(); p.Reset(); p.S = PostawaZalogi.Stan.Leci; p.Srodek = new W3(0, 2.0, 9.0);
            var r = new RagdollZalogi(); r.ZPostawy(new W3(0, 1.05, 9.0), 0);
            bool ok = true; double maxRoz = 0; W3 f = W3.Zero;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 60 * 30; i++)
            {
                if (i % 30 == 0) f = new W3(los.NextDouble() * 6 - 3, los.NextDouble() * 6 - 3, los.NextDouble() * 6 - 3) * Jedn.G;
                p.S = PostawaZalogi.Stan.Leci;
                p.KrokLotu(1.0 / 60, f, W3.Zero, W3.Zero, cm, wn);
                r.Krok(1.0 / 60, -f, p.Srodek, 0.25, null, wn);
                ok &= wKadlubie(r); maxRoz = Math.Max(maxRoz, Rozciagniecie(r));
            }
            double ms = sw.Elapsed.TotalMilliseconds / (60 * 30);
            Console.WriteLine($"  ragdoll miotany 30 s: rozciągnięcie kości maks. {maxRoz:F3} m, czas {ms:F3} ms na klatkę (z kulą ciała)");
            S("ragdoll miotany: zawsze w kadłubie (1)", ok ? 1 : 0, 1, 1);
            S("ragdoll miotany: kości trzymają długość", maxRoz, 0, 0.12, "m");
            S("ragdoll: koszt na postać i klatkę", ms, 0, 0.2, "ms");
        }
    }

    // ---------------- etap 3: chwyt ----------------
    static void Chwyt3(Geometria geo)
    {
        var wn = new Wnetrze(geo.Wnetrze);
        if (!wn.Jest) return;
        var cm = new Samolot(geo, 50000).SrodekMasyModelu;
        W3 F(double gx, double gy, double gz) => new(-gx * Jedn.G, -gy * Jedn.G, -gz * Jedn.G);
        foreach (var (opis, st) in new[] { ("pokład główny, oś (s 13,6)", new W3(0, 1.05, 13.6)), ("pokład lotniczy, oś (s 4,6)", new W3(0, 2.25, 4.6)),
                                            ("między łóżkami (s 9,0)", new W3(0, 1.05, 9.0)), ("podest pilotów (s 3,4)", new W3(0, 2.55, 3.4)) })
        {
            double d = wn.Uchwyt(st.X, st.Y + 1.45, st.Z, out var pk);
            Console.WriteLine($"  uchwyt z barku stojącego, {opis}: {d:F2} m (punkt x {pk.X:F2} h {pk.Y:F2} s {pk.Z:F2})");
            if (st.Z < 13) S($"stojący w osi sięga do czegoś: {opis}", d, 0, PostawaZalogi.Zasieg, "m");   // na szerokim pokładzie przy burtach (s 13,6) trzeba podejść do burty
        }
        {   // boczne 0,8 g przy 1 g w dół (~39°): bez chwytu upada, trzymając się stoi
            var stopy = new W3(0.4, 1.05, 13.6);
            var bez = new PostawaZalogi(); var z = new PostawaZalogi { Chwyt = true };
            for (int i = 0; i < 120 * 3; i++)
            {
                var g = new W3(0.8 * Jedn.G, -Jedn.G, 0);
                if (bez.S == PostawaZalogi.Stan.Leci) bez.KrokLotu(Dt, F(0.8, -1, 0), W3.Zero, W3.Zero, cm, wn); else bez.Krok(Dt, g, false, stopy, wn);
                z.Krok(Dt, g, false, stopy, wn);
            }
            S("boczne 0,8 g bez chwytu: upada", bez.Upadki, 1, 1); S("boczne 0,8 g bez chwytu: po 3 s nie stoi (1 leży, 2 leci)", (int)bez.S, 1, 2);
            S("boczne 0,8 g, trzyma się: stoi (0)", (int)z.S, 0, 0);
            S("trzyma się: nie zatacza się (dryf m/s)", Math.Sqrt(z.VX * z.VX + z.VS * z.VS), 0, 0.01, "m/s");
        }
        {   // nieważkość: trzymający się nie odlatuje, wisi; na plecach dalej wisi; 4 g w bok wyrywa z rąk
            var stopy = new W3(0.5, 1.05, 13.6);
            var p = new PostawaZalogi { Chwyt = true };
            for (int i = 0; i < 60; i++) p.Krok(Dt, new W3(0, 0, 0), false, stopy, wn);
            S("0 g z chwytem: wisi na rękach (3 = trzyma)", (int)p.S, 3, 3);
            var c0 = p.Srodek;
            for (int i = 0; i < 120 * 3; i++) p.KrokTrzymania(Dt, F(0, 1, 0), W3.Zero, W3.Zero, cm, wn, W3.Zero);
            S("na plecach (1 g w górę) staje na suficie (kod 5)", p.Kod, 5, 5);
            // ręka za ręką do przodu 0,5 m/s przez 3 s (wciąż w nieważkości)
            for (int i = 0; i < 120 * 3; i++) p.KrokTrzymania(Dt, F(0, 0, 0), W3.Zero, W3.Zero, cm, wn, new W3(0, 0, -0.5));
            Console.WriteLine($"  ręka za ręką 3 s do przodu: s {c0.Z:F2} → {p.Srodek.Z:F2}, h {p.Srodek.Y:F2}");
            S("ręka za ręką: przesunął się do przodu (gródź 24 na s 12,03 zatrzymuje)", c0.Z - p.Srodek.Z, 1.0, 1.6, "m");
            int w0 = p.Wyrwania;
            for (int i = 0; i < 120 && p.S == PostawaZalogi.Stan.Trzyma; i++) p.KrokTrzymania(Dt, F(0, 0, 4), W3.Zero, W3.Zero, cm, wn, W3.Zero);   // do tyłu: daleko do grodzi, trzymają same ręce
            S("4 g do tyłu: wyrywa z rąk (2 = leci)", (int)p.S, 2, 2);
            S("4 g do tyłu: licznik wyrwań", p.Wyrwania - w0, 1, 1);
        }
        {   // złapanie się w locie i wstanie: leci wolno, Shift — wisi; potem 1 g — podciąga się i staje
            var stopy = new W3(0.5, 1.05, 13.6);
            var p = new PostawaZalogi();
            for (int i = 0; i < 60; i++) p.Krok(Dt, new W3(0, 0, 0), false, stopy, wn);
            S("bez chwytu przy 0 g: leci (2)", (int)p.S, 2, 2);
            p.Chwyt = true;
            p.KrokLotu(Dt, F(0, 0, 0), W3.Zero, W3.Zero, cm, wn);
            S("w locie Shift: złapał się (3)", (int)p.S, 3, 3);
            W3 st = default;
            for (int i = 0; i < 120 * 4 && p.S == PostawaZalogi.Stan.Trzyma; i++) st = p.KrokTrzymania(Dt, F(0, -1, 0), W3.Zero, W3.Zero, cm, wn, W3.Zero);
            S("przy 1 g podciąga się i stoi (0)", (int)p.S, 0, 0);
            S("stoi na pokładzie głównym", st.Y, 1.0, 1.1, "m");
            // ciężko ranny (1 g siły) nie utrzyma się na plecach przy 1,3 g
            var r = new PostawaZalogi { Chwyt = true, SilaChwytu = 1.0 };
            for (int i = 0; i < 60; i++) r.Krok(Dt, new W3(0, 0, 0), false, stopy, wn);
            for (int i = 0; i < 120 && r.S == PostawaZalogi.Stan.Trzyma; i++) r.KrokTrzymania(Dt, F(0, 1.3, 0), W3.Zero, W3.Zero, cm, wn, W3.Zero, true);
            S("ciężko ranny na plecach 1,3 g: puszcza (2)", (int)r.S, 2, 2);
            // za szybko — nie złapie
            var q = new PostawaZalogi(); q.Reset(); q.S = PostawaZalogi.Stan.Leci; q.Srodek = new W3(0, 2.0, 13.6); q.V = new W3(0, 0, -6); q.Chwyt = true;
            q.KrokLotu(Dt, F(0, 0, 0), W3.Zero, W3.Zero, cm, wn);
            S("6 m/s: nie złapie się (2 = leci)", (int)q.S, 2, 2);
        }
    }

    // ---------------- Shift: chodzenie po burcie, suficie i grodzi ----------------
    static void Powierzchnie(Geometria geo)
    {
        var wn = new Wnetrze(geo.Wnetrze);
        if (!wn.Jest) return;
        var cm = new Samolot(geo, 50000).SrodekMasyModelu;
        W3 F(double gx, double gy, double gz) => new(-gx * Jedn.G, -gy * Jedn.G, -gz * Jedn.G);
        // stojący na pokładzie, samolot kładzie się na burtę: Krok, a po oderwaniu KrokTrzymania
        (PostawaZalogi, W3) Poloz(W3 stopy, W3 g, double t = 3)
        {
            var p = new PostawaZalogi { Chwyt = true }; var st = stopy;
            for (int i = 0; i < 120 * t; i++)
            {
                double k = Math.Min(1, i / 60.0);
                var gg = new W3(0, -1, 0) * (1 - k) + g * k;
                if (p.S == PostawaZalogi.Stan.Trzyma) st = p.KrokTrzymania(Dt, F(gg.X, gg.Y, gg.Z), W3.Zero, W3.Zero, cm, wn, W3.Zero);
                else p.Krok(Dt, gg * Jedn.G, false, st, wn);
            }
            return (p, st);
        }
        foreach (var (opis, st, g, kod) in new[] {
            ("na lewej burcie, pokład główny", new W3(0, 1.05, 13.6), new W3(-1, 0, 0), 6), ("na prawej burcie, pokład główny", new W3(0, 1.05, 13.6), new W3(1, 0, 0), 7),
            ("na lewej burcie, pokład lotniczy", new W3(0, 2.25, 4.6), new W3(-1, 0, 0), 6), ("na lewej burcie, między łóżkami", new W3(0, 1.05, 9.0), new W3(-1, 0, 0), 6),
            ("na suficie, pokład główny", new W3(0, 1.05, 13.6), new W3(0, 1, 0), 5), ("na burcie przy 70° przechyłu", new W3(0, 1.05, 13.6), new W3(0.94, -0.34, 0), 7) })
        {
            var (p, _) = Poloz(st, g);
            S($"Shift, stoi {opis} (kod {kod})", p.Kod, kod, kod);
            Console.WriteLine($"  {opis}: x {p.Srodek.X:F2} h {p.Srodek.Y:F2} s {p.Srodek.Z:F2}, oczy {p.OczyNad + PostawaZalogi.R:F2} m nad powierzchnią");
        }
        {   // chód po lewej burcie: 3 s do tyłu, potem do przodu przez gródź 24 (drzwi w osi), wciąż w kadłubie
            var (p, _) = Poloz(new W3(0, 1.05, 13.2), new W3(-1, 0, 0));
            double z0 = p.Srodek.Z, v = 1.4 * p.MnoznikChodu; bool wKadlubie = true;
            void Idz(double t, W3 r)
            {
                for (int i = 0; i < 120 * t; i++)
                {
                    p.KrokTrzymania(Dt, F(-1, 0, 0), W3.Zero, W3.Zero, cm, wn, r);
                    wKadlubie &= Math.Abs(p.Srodek.X) < wn.PolSzer(p.Srodek.Z, p.Srodek.Y) && double.IsFinite(p.Srodek.Dl);
                }
            }
            Idz(1.5, new W3(0, 0, v)); S("chód po burcie do tyłu 1,5 s", p.Srodek.Z - z0, 0.7, 1.4, "m");
            Idz(14, new W3(0, 0, -v));
            Console.WriteLine($"  po burcie do przodu: s {p.Srodek.Z:F2} x {p.Srodek.X:F2} h {p.Srodek.Y:F2}, kod {p.Kod}");
            S("po burcie przez drzwi grodzi 24 (s < 11,5)", p.Srodek.Z, 0, 11.5, "m");
            S("cały czas w kadłubie", wKadlubie ? 1 : 0, 1, 1);
            // samolot wraca do poziomu: schodzi z burty i staje na podłodze
            W3 st = default; for (int i = 0; i < 120 * 6 && p.S == PostawaZalogi.Stan.Trzyma; i++) st = p.KrokTrzymania(Dt, F(0, -1, 0), W3.Zero, W3.Zero, cm, wn, W3.Zero);
            S("po wyrównaniu staje na podłodze (0)", p.Kod, 0, 0);
        }
        {   // skoki: g kręci się dookoła (beczka) co 6 s — trzymający nie spada ani nie przeskakuje
            var (p, st) = Poloz(new W3(0, 1.05, 13.6), new W3(0, -1, 0), 1);
            double maxSkok = 0; int lotow = 0; var pop = p.Srodek; bool byl = false;
            for (int i = 0; i < 120 * 12; i++)
            {
                double k = i / 720.0 * 2 * Math.PI; var g = new W3(Math.Sin(k), -Math.Cos(k), 0);
                if (p.S == PostawaZalogi.Stan.Trzyma)
                {
                    st = p.KrokTrzymania(Dt, F(g.X, g.Y, 0), W3.Zero, W3.Zero, cm, wn, W3.Zero);
                    if (byl) maxSkok = Math.Max(maxSkok, (p.Srodek - pop).Dl);
                    byl = true; pop = p.Srodek;
                }
                else { p.Krok(Dt, g * Jedn.G, false, st, wn); byl = false; }
                if (p.S is PostawaZalogi.Stan.Leci or PostawaZalogi.Stan.Upadl) lotow++;
            }
            S("beczka z Shiftem: klatek w locie albo leżąc", lotow, 0, 0);
            S("beczka z Shiftem: największy skok ciała w klatce", maxSkok, 0, 0.06, "m");
        }
        // po każdej burcie i suficie wzdłuż pokładu głównego w obie strony, w kierunkach z patrzenia: nigdzie nie klinuje się na stałe
        foreach (var (opis, g, s0, s1) in new[] { ("lewa burta", new W3(-1, 0, 0), 15.5, 6.3), ("prawa burta", new W3(1, 0, 0), 15.5, 6.3), ("sufit", new W3(0, 1, 0), 15.5, 8.6),
                                                  ("lewa burta", new W3(-1, 0, 0), 8.6, 15.5), ("prawa burta", new W3(1, 0, 0), 8.6, 15.5), ("sufit", new W3(0, 1, 0), 8.6, 15.5) })
        {
            var (p, _) = Poloz(new W3(0, 1.05, s0), g); double v = Math.Sign(s1 - s0) * 0.84, t = 0;
            for (; t < 60 && (p.Srodek.Z - s1) * v < 0; t += Dt) p.KrokTrzymania(Dt, F(g.X, g.Y, 0), W3.Zero, W3.Zero, cm, wn, new W3(0, 0, v));
            S($"{opis}: z s {s0} do {s1} (utknął na s {p.Srodek.Z:F2} x {p.Srodek.X:F2} h {p.Srodek.Y:F2} przy 60 s)", t, 5, 40, "s");
        }
        {   // puszczenie na burcie: odpada
            var (p, _) = Poloz(new W3(0, 1.05, 13.6), new W3(-1, 0, 0)); p.Chwyt = false;
            p.KrokTrzymania(Dt, F(-1, 0, 0), W3.Zero, W3.Zero, cm, wn, W3.Zero);
            S("puszczony Shift na burcie: leci (2)", p.Kod, 2, 2);
        }
    }

    /// <summary>Prawdziwy lot bokiem (80–90° przechyłu): dokąd ciągnie g i gdzie stoi załogant z trzymanym Shiftem.</summary>
    static void LotBokiem(Geometria geo)
    {
        var wn = new Wnetrze(geo.Wnetrze);
        if (!wn.Jest) return;
        foreach (var (opis, drazek, noga) in new[] { ("drążek w neutrum", 0.0, 0.0), ("drążek oddany, noga przeciwna", -0.35, -1.0), ("noga przeciwna", 0.0, -1.0), ("ciasny zakręt, drążek ściągnięty", 0.5, 0.0) })
        {
            var s = Lot(); iP = 0;
            for (int i = 0; i < 120 * 5; i++) { Autopilot(s, 0); s.Krok(Dt); }
            var p = new PostawaZalogi { Chwyt = true }; var st = new W3(0, 1.05, 13.6); var kody = new double[10];
            W3 suma = W3.Zero; int n = 0;
            for (int i = 0; i < 120 * 14; i++)
            {
                s.Q.Katy(out _, out _, out double prze);
                s.Ster.Przechylenie = Math.Clamp(1.5 * (85 * Jedn.Deg - prze) + 0.8 * s.Om.Z, -1, 1);
                bool bokiem = prze > 70 * Jedn.Deg;
                s.Ster.Pochylenie = bokiem ? drazek : 0.1; s.Ster.Kierunek = bokiem ? noga : 0;
                s.Krok(Dt);
                if (p.S == PostawaZalogi.Stan.Trzyma) st = p.KrokTrzymania(Dt, PostawaZalogi.Sila(s.SilaWlasciwa, s.Q), s.Om, s.Eps, s.SrodekMasyModelu, wn, W3.Zero);
                else if (p.S == PostawaZalogi.Stan.Leci) st = p.KrokLotu(Dt, PostawaZalogi.Sila(s.SilaWlasciwa, s.Q), s.Om, s.Eps, s.SrodekMasyModelu, wn);
                else p.Krok(Dt, PostawaZalogi.Odczuwana(PostawaZalogi.Sila(s.SilaWlasciwa, s.Q), s.Om, s.Eps, st + new W3(0, 1, 0) - s.SrodekMasyModelu), false, st, wn);
                if (bokiem) { kody[p.Kod] += Dt; suma += PostawaZalogi.Odczuwana(PostawaZalogi.Sila(s.SilaWlasciwa, s.Q), s.Om, s.Eps, st - s.SrodekMasyModelu); n++; }
            }
            var sr = suma / Math.Max(1, n) / Jedn.G;
            Console.WriteLine($"  bokiem, {opis}: {n * Dt:F1} s, średnie g w prawo {sr.X:F2}, w górę {sr.Y:F2}, do tyłu {sr.Z:F2}; stoi {kody[0]:F1} s, wisi {kody[3]:F1}, podłoga {kody[4]:F1}, sufit {kody[5]:F1}, burty {kody[6]:F1}/{kody[7]:F1}, grodzie {kody[8]:F1}/{kody[9]:F1}, leci {kody[2]:F1}");
            S($"bokiem, {opis}: z Shiftem na burcie", kody[6] + kody[7], drazek < 0 ? 3 : 5, 9, "s");
        }
    }

    /// <summary>Każde położenie samolotu (przechył do 180°, nos do −60°), 1 g w podłogę jak w skoordynowanym locie: po 3 s nie stoi spokojnie.</summary>
    static void KazdePolozenie(Geometria geo)
    {
        var wn = new Wnetrze(geo.Wnetrze);
        if (!wn.Jest) return;
        int stoi = 0;
        foreach (int nos in new[] { 0, -30, -60 })
        {
            string w = "";
            foreach (int kat in new[] { 0, 30, 40, 50, 60, 90, 120, 150, 180 })
            {
                var q = Kw.ZKatow(0, nos * Jedn.Deg, kat * Jedn.Deg); var f = PostawaZalogi.Sila(new W3(0, Jedn.G, 0), q);
                var p = new PostawaZalogi(); var st = new W3(0, 2.25, 4.6); var cm = new W3(0, 3, 9);
                for (int i = 0; i < 360; i++)
                    if (p.S == PostawaZalogi.Stan.Leci) st = p.KrokLotu(Dt, f, W3.Zero, W3.Zero, cm, wn);
                    else { var (dx, ds) = p.Krok(Dt, -f, false, st, wn); if (p.S != PostawaZalogi.Stan.Leci) { var (x, h, z) = wn.Ruch(st.X, st.Y, st.Z, dx, ds); st = new W3(x, h, z); } }
                w += $" {kat}°:{p.S}/{p.Bok:F2}";
                if (kat >= 50 && p.S == PostawaZalogi.Stan.Stoi) stoi++;
            }
            Console.WriteLine($"  nos {nos}°:{w}");
        }
        S("przechył od 50° w każdym położeniu: nikt nie stoi", stoi, 0, 0);
    }

    /// <summary>Skoordynowany zakręt o danym przechyle, bez Shiftu: przy 30° stoi, przy 45° się zatacza, od 50° leży albo leci na burtę. Kabina pilotów i pokład główny.</summary>
    static void PrzechylBezChwytu(Geometria geo)
    {
        var wn = new Wnetrze(geo.Wnetrze);
        if (!wn.Jest) return;
        foreach (var (gdzie, start) in new[] { ("pokład główny", new W3(0, 1.05, 13.6)), ("kabina", new W3(0, 2.25, 4.6)) })
        foreach (int kat in new[] { 30, 45, 55, 85 })
        {
            var s = Lot(); iP = 0; var p = new PostawaZalogi(); var st = start; double maxPrze = 0, bok = 0, stoi = 0, maxX = 0, chodzi = 0; int n = 0;
            for (int i = 0; i < 120 * 12; i++)
            {
                s.Q.Katy(out _, out _, out double prze);
                s.Ster.Przechylenie = i < 240 ? 0 : Math.Clamp(1.5 * (kat * Jedn.Deg - prze) + 0.8 * s.Om.Z, -1, 1);
                s.Ster.Pochylenie = i < 240 ? 0.1 : 0.3;
                if (kat <= 55) Autopilot(s, i < 240 ? 0 : kat);   // zakręt skoordynowany; 85° autopilot już nie utrzyma
                s.Krok(Dt); maxPrze = Math.Max(maxPrze, prze / Jedn.Deg);
                var f = PostawaZalogi.Sila(s.SilaWlasciwa, s.Q);
                if (p.S == PostawaZalogi.Stan.Leci) st = p.KrokLotu(Dt, f, s.Om, s.Eps, s.SrodekMasyModelu, wn);
                else
                {
                    var (dx, ds) = p.Krok(Dt, PostawaZalogi.Odczuwana(f, s.Om, s.Eps, st + new W3(0, 1, 0) - s.SrodekMasyModelu), false, st, wn);
                    if (p.S != PostawaZalogi.Stan.Leci) { var (x, h, z) = wn.Ruch(st.X, st.Y, st.Z, dx, ds); chodzi += Math.Abs(x - st.X); st = new W3(x, h, z); }
                }
                if (Math.Abs(prze) < (kat - 5) * Jedn.Deg) continue;
                n++; bok += p.Bok; stoi += p.S == PostawaZalogi.Stan.Stoi ? 1 : 0; maxX = Math.Max(maxX, st.X);
            }
            Console.WriteLine($"  {gdzie}, przechył {kat}° (maks. {maxPrze:F0}°): {n * Dt:F1} s, stoi {100 * stoi / n:F0}%, tg odchylenia śr. {bok / n:F2}, zepchnięty do x {maxX:F2} m, upadki {p.Upadki}");
            if (kat <= 30) S($"{gdzie}, ustalony przechył {kat}°: stoi (ułamek czasu)", stoi / n, 0.99, 1);
            if (kat == 45) S($"{gdzie}, 45°: spycha w stronę niższej burty", maxX, 0.2, 1.3, "m");
            if (kat == 55) S($"{gdzie}, 55°: na nogach (ułamek czasu)", stoi / n, 0, 0.3);
            if (kat == 85) { S("przechył 85° bez Shiftu: na nogach (ułamek czasu)", stoi / n, 0, 0.3); S("przechył 85°: ląduje przy niższej burcie", maxX, 0.3, 1.3, "m"); }
        }
    }

    // ---------------- etap 2: lot ciała po wnętrzu ----------------
    static void Lot2(Geometria geo)
    {
        var wn = new Wnetrze(geo.Wnetrze);
        if (!wn.Jest) { Console.WriteLine("  model bez wnętrza — pomijam lot"); return; }
        var cm = new Samolot(geo, 50000).SrodekMasyModelu;
        W3 F(double gx, double gy, double gz) => new(-gx * Jedn.G, -gy * Jedn.G, -gz * Jedn.G);   // f z żądanego G (w g)
        PostawaZalogi Start(W3 stopy, W3 f)
        {
            var p = new PostawaZalogi();
            for (int i = 0; i < 120 && p.S != PostawaZalogi.Stan.Leci; i++) p.Krok(Dt, PostawaZalogi.Odczuwana(f, W3.Zero, W3.Zero, stopy - cm), false, stopy);
            return p;
        }
        bool wSrodku = true; double gorszy = 0; int przezGrodz = 0;
        W3? poprz = null;
        void Sprawdz(PostawaZalogi p)
        {
            var c = p.Srodek;
            if (poprz is W3 pp && Math.Abs(pp.Z - c.Z) < 0.5 && !wn.Przejscie(c.X, pp.Z, c.Z, c.Y - 0.4) && !wn.Przejscie(pp.X, pp.Z, c.Z, pp.Y - 0.4))   // 0,4 jak w Zderz; przy 0,3 przelot pod samym nadprożem liczył się jako „przez ścianę”
                { przezGrodz++; Console.WriteLine($"    przez gródź {pp} -> {c}"); }
            poprz = c;
            double wyst = Math.Abs(c.X) - wn.PolSzer(c.Z, c.Y);
            if (double.IsNaN(c.X + c.Y + c.Z) || wyst > 0.01) { wSrodku = false; gorszy = Math.Max(gorszy, double.IsNaN(wyst) ? 99 : wyst); }
        }
        {   // lot na plecach: G 1 g do góry, stojący na pokładzie lotniczym
            var stopy = new W3(0, 2.25, 4.6);
            var p = Start(stopy, F(0, 1, 0));
            S("na plecach: nogi tracą podłogę (2 = leci)", (int)p.S, 2, 2);
            double maxY = 0;
            for (int i = 0; i < 120 * 3; i++) { p.KrokLotu(Dt, F(0, 1, 0), W3.Zero, W3.Zero, cm, wn); Sprawdz(p); maxY = Math.Max(maxY, p.Srodek.Y); }
            Console.WriteLine($"  na plecach: środek ciała do h {maxY:F2} m, uderzenie {p.MaxUderzenie:F1} m/s, x {p.Srodek.X:F2} s {p.Srodek.Z:F2}");
            S("na plecach: ciało leży na suficie (h środka)", p.Srodek.Y, 3.2, 4.4, "m");
            S("na plecach: uderzenie w sufit", p.MaxUderzenie, 1.8, 6.0, "m/s");   // od 2026-12-26 głową naprzód, z krótszej drogi niż biodra
            // powrót do 1 g: spada na pokład, ląduje, wstaje
            for (int i = 0; i < 120 * 6 && p.S == PostawaZalogi.Stan.Leci; i++) { p.KrokLotu(Dt, F(0, -1, 0), W3.Zero, W3.Zero, cm, wn); Sprawdz(p); }
            S("po wyrównaniu ląduje na podłodze (1 = leży)", (int)p.S, 1, 1);
            var st = p.Stopy(wn);
            S("ląduje na pokładzie lotniczym (h stóp)", st.Y, 2.2, 2.3, "m");
            for (int i = 0; i < 120 * 3; i++) p.Krok(Dt, new W3(0, -Jedn.G, 0), false, st);
            S("po chwili wstaje (0 = stoi)", (int)p.S, 0, 0);
        }
        {   // rzut w burtę: 2 g w prawo przy 0 g w dół, pokład główny
            var stopy = new W3(0, 1.05, 13.6);
            var p = Start(stopy, F(0, 0, 0));
            for (int i = 0; i < 120 * 2; i++) { p.KrokLotu(Dt, F(2, 0, 0), W3.Zero, W3.Zero, cm, wn); Sprawdz(p); }
            double lim = wn.PolSzer(p.Srodek.Z, p.Srodek.Y) - PostawaZalogi.R;
            Console.WriteLine($"  rzut w burtę 2 g: x {p.Srodek.X:F2} (granica {lim:F2}), uderzenie {p.MaxUderzenie:F1} m/s");
            S("rzut w burtę: ciało przy prawej burcie", p.Srodek.X, lim - 0.05, lim + 0.01, "m");
            S("rzut w burtę: uderzenie 2 g z ~0,9 m", p.MaxUderzenie, 4, 8, "m/s");
            S("rana od takiego uderzenia możliwa (próg 3 m/s)", p.MaxUderzenie > PostawaZalogi.ProgUrazu ? 1 : 0, 1, 1);
        }
        {   // wzdłuż: 3 g do przodu (gwałtowne zatrzymanie na wodzie) — gródź zatrzymuje, nie przelatuje się przez ścianę
            var stopy = new W3(0.5, 1.05, 13.6);   // prawa strona, drzwi grodzi 24 są po lewej (x −0,25)
            var p = Start(stopy, F(0, 0, 0));
            for (int i = 0; i < 120 * 2; i++) { p.KrokLotu(Dt, F(0, -0.2, -3), W3.Zero, W3.Zero, cm, wn); Sprawdz(p); }
            Console.WriteLine($"  3 g do przodu z s 13,6: s {p.Srodek.Z:F2}, uderzenie {p.MaxUderzenie:F1} m/s");
            S("3 g do przodu: zatrzymuje go gródź 24 (s 12,03 + promień)", p.Srodek.Z, 12.2, 12.5, "m");
        }
        {   // losowe g przez 60 s z kilku miejsc: ciało nigdy nie wychodzi poza poszycie
            var los = new Random(7);
            foreach (var stopy in new[] { new W3(0, 2.25, 4.6), new W3(0, 1.05, 9.0), new W3(0, 1.05, 14.4), new W3(0, 2.55, 3.4), new W3(-0.4, 0.75, 6.5) })
            {
                var p = Start(stopy, F(0, 0, 0)); poprz = null;
                W3 f = F(0, 0, 0), om = W3.Zero;
                for (int i = 0; i < 120 * 60; i++)
                {
                    if (i % 60 == 0) { f = F(los.NextDouble() * 6 - 3, los.NextDouble() * 6 - 3, los.NextDouble() * 6 - 3); om = new W3(los.NextDouble() - 0.5, los.NextDouble() - 0.5, los.NextDouble() - 0.5); }
                    if (p.S != PostawaZalogi.Stan.Leci) { p.Reset(); p.S = PostawaZalogi.Stan.Leci; }
                    p.KrokLotu(Dt, f, om, W3.Zero, cm, wn); Sprawdz(p);
                }
            }
            S("losowe g 5×60 s: ciało zawsze w kadłubie (1 = tak)", wSrodku ? 1 : 0, 1, 1);
            S("losowe g: ani razu przez gródź poza drzwiami", przezGrodz, 0, 0);
            if (!wSrodku) Console.WriteLine($"    największe wyjście poza poszycie {gorszy:F2} m");
        }
        {   // 2026-12-21: po locie ciało klinowało się w zęzie za s 15 (leciało bez końca przy 1 g) albo wstawało w koi i w stole
            var los = new Random(3); int nieLaduje = 0, wMeblu = 0, uniesiony = 0, n = 0; double najdluzej = 0;
            for (int t = 0; t < 400; t++)
            {
                double s0 = 3 + los.NextDouble() * 13;
                if (wn.Podloga(0, s0, s0 < 7.1 ? 2.6 : 1.1) is not double fl) continue;
                var p = new PostawaZalogi { S = PostawaZalogi.Stan.Leci, Srodek = new W3(los.NextDouble() * 0.6 - 0.3, fl + 1, s0), V = new W3(los.NextDouble() * 6 - 3, 2, los.NextDouble() * 4 - 2) };
                W3 st = default; int i = 0;
                for (; i < 120 * 8 && p.S == PostawaZalogi.Stan.Leci; i++) st = p.KrokLotu(Dt, F(0, -1, 0), W3.Zero, W3.Zero, cm, wn);
                n++; najdluzej = Math.Max(najdluzej, i * Dt);
                if (p.S != PostawaZalogi.Stan.Upadl) { nieLaduje++; continue; }
                if (wn.Kolizja(st.X, st.Z, st.Y)) wMeblu++;
                if (wn.Podloga(st.X, st.Z, st.Y) is not double f0 || Math.Abs(f0 - st.Y) > 0.02) uniesiony++;
            }
            Console.WriteLine($"  lądowania z {n} miejsc przy 1 g: najdłużej {najdluzej:F1} s");
            S("lądowanie: nikt nie zostaje w powietrzu ani w zęzie", nieLaduje, 0, 0);
            S("lądowanie: nikt nie kończy w meblu", wMeblu, 0, 0);
            S("lądowanie: zawsze na podłodze", uniesiony, 0, 0);
        }
        {   // w drzwiach nad schodkami 53 rzuciło nim: spada na schodki, nie przeskakuje w jednej klatce
            var p = new PostawaZalogi(); p.Spadnij(new W3(-0.5, 2.25, 6.4));
            W3 st = default; for (int i = 0; i < 120 * 5 && p.S == PostawaZalogi.Stan.Leci; i++) st = p.KrokLotu(Dt, F(0, -1, 0), W3.Zero, W3.Zero, cm, wn);
            S("spada na schodki: leży (1)", (int)p.S, 1, 1);
            S("spada na schodki: niżej niż pokład lotniczy", st.Y, 0.74, 1.8, "m");
        }
        {   // zabity: pada, nie wstaje, nie chwyta się
            var p = new PostawaZalogi { Bezwladny = true, Chwyt = true };
            for (int i = 0; i < 120 * 6; i++) p.Krok(Dt, new W3(0, -Jedn.G, 0), false, new W3(0, 2.25, 4.6), wn);
            S("zabity leży i nie wstaje (1)", (int)p.S, 1, 1);
        }
        {   // prawdziwy manewr: drążek do przodu 3 s
            var s = Lot(); iP = 0;
            var stopy = new W3(0, 2.25, 4.6);
            var p = new PostawaZalogi(); int loty = 0; double maxUd = 0;
            for (int i = 0; i < 120 * 5; i++) { Autopilot(s, 0); s.Krok(Dt); }
            for (int i = 0; i < 120 * 15; i++)
            {
                if (i < 120 * 3) s.Ster.Pochylenie = -1; else Autopilot(s, 0);
                s.Krok(Dt);
                var stan = p.S;
                if (p.S == PostawaZalogi.Stan.Leci) stopy = p.KrokLotu(Dt, PostawaZalogi.Sila(s.SilaWlasciwa, s.Q), s.Om, s.Eps, s.SrodekMasyModelu, wn);
                else p.Krok(Dt, PostawaZalogi.Odczuwana(PostawaZalogi.Sila(s.SilaWlasciwa, s.Q), s.Om, s.Eps, stopy + new W3(0, 1, 0) - s.SrodekMasyModelu), false, stopy);
                if (stan != PostawaZalogi.Stan.Leci && p.S == PostawaZalogi.Stan.Leci) loty++;
                maxUd = Math.Max(maxUd, p.MaxUderzenie);
                if (p.S == PostawaZalogi.Stan.Leci) Sprawdz(p);
            }
            Console.WriteLine($"  drążek do przodu 3 s, pokład lotniczy: oderwania {loty}, uderzenie maks. {maxUd:F1} m/s, na końcu stan {p.S}");
            S("drążek do przodu: ciało odrywa się od podłogi", loty, 1, 9);
            S("drążek do przodu: po 12 s wyrównanego lotu z powrotem na nogach albo leży (nie leci)", p.S == PostawaZalogi.Stan.Leci ? 1 : 0, 0, 0);
        }
    }
}
