// Boty na wolnych stanowiskach (Sim/BotyZalogi.cs): dotnet run -c Release -- boty
// 1) zimny samolot, żywy tylko pilot (zapłon BOTH, przepustnice) — boty mechanika, radia, radaru, nawigatora i 2. pilota kończą rozruch;
// 2) kontakt: bot radia nadaje CONTACT i baza potwierdza (etap misji „zameldowano”); 3) strzelec: wyprzedzenie i seria.
using System;
using Mariner.Sim;

static class BotyTest
{
    const double Dt = 1.0 / 120;
    public static int Bledy;

    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F2} {j} (oczekiwane {min}…{max})");
    }

    public static void Uruchom(Geometria geo)
    {
        var s = new Samolot(geo, 50000);
        s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        var y = new Systemy { LosoweAwarie = false };
        s.UstawNaWodzie(new W3(0, 0, 0), 70 * Jedn.Deg);
        y.PoUstawieniu(s, false);
        y.ZimnyCiemny(s);
        y.MechanikAI = true;
        y.Misja.Qnh = 30.05;   // QNH misji jest losowe (ziarno z zegara); 29,92 = nastawa domyślna i 2. pilot nie miałby nic do zrobienia (test wtedy padał)
        var b = new BotyZalogi(7);
        foreach (var st in new[] { "copilot", "engineer", "radio", "radar", "navigator" }) b.Aktywne.Add(st);
        int I(string id) => Kabina.I(id);

        // 1. rozruch z zimnego: pilot (człowiek) daje BOTH i uchyla przepustnice, gdy jest prąd; resztę robią boty
        double tSilniki = -1, tRadio = -1, tRadar = -1, tMech = -1, tNaw = -1, tDp = -1;
        var meld = new System.Collections.Generic.List<string>();
        for (int i = 0; i < 420 * 120; i++)
        {
            double t = i * Dt;
            if (y.Napiecie > 18 && y.K.Poz(I("ZAP_L")) != 3)
            { y.K.Ustaw(I("ZAP_L"), 3); y.K.Ustaw(I("ZAP_P"), 3); y.K.Ustaw(I("PRZEP_L"), 0.06f); y.K.Ustaw(I("PRZEP_P"), 0.06f); }
            b.Krok(Dt, s, y);
            y.Krok(Dt, s); s.Krok(Dt);
            meld.AddRange(y.Meldunki); y.Meldunki.Clear();
            var w = BotyZalogi.Wskazania(y);
            if (tSilniki < 0 && y.Dziala[0] && y.Dziala[1]) tSilniki = t;
            if (tMech < 0 && ListaRozruchu.Rozruch("engineer", y.K, w) == null) tMech = t;
            if (tRadio < 0 && ListaRozruchu.Rozruch("radio", y.K, w) == null) tRadio = t;
            if (tRadar < 0 && ListaRozruchu.Rozruch("radar", y.K, w) == null) tRadar = t;
            if (tNaw < 0 && ListaRozruchu.Rozruch("navigator", y.K, w) == null) tNaw = t;
            if (tDp < 0 && ListaRozruchu.RuchRozruchu("pilot", y.K, w, 2).Gotowe && Math.Abs(y.K.W[I("BARO_L")] - y.Misja.Qnh) < 0.01) tDp = t;
            if (tMech > 0 && tRadio > 0 && tRadar > 0 && tNaw > 0 && tDp > 0 && t > tMech + 5) break;
        }
        S("oba silniki pracują po (s)", tSilniki, 30, 300, "s");
        S("mechanik: rozruch skończony (s)", tMech, 30, 360, "s");
        S("radio: rozruch skończony (s)", tRadio, 10, 360, "s");
        S("radar: rozruch skończony (s, lampy 60 s)", tRadar, 60, 360, "s");
        S("nawigator: kompas (s)", tNaw, 5, 360, "s");
        S("2. pilot: pulpit i QNH (s)", tDp, 1, 120, "s");
        S("agregat wyłączony po rozruchu", y.K.Wl(I("FE_GEN_POM")) ? 1 : 0, 0, 0);
        S("prądnice silników włączone (ładują od ~1300 obr/min)", y.K.Wl(I("FE_GEN_L")) && y.K.Wl(I("FE_GEN_P")) ? 1 : 0, 1, 1);
        Console.WriteLine($"  meldunki: {meldunkiOpis(meld)}");

        // 2. kontakt: bot radia stroi GO-9, nadaje CONTACT, baza potwierdza → etap Zameldowano
        y.Misja.Etap = EtapMisji.Kontakt;
        double tZam = -1;
        for (int i = 0; i < 240 * 120; i++)
        {
            b.Krok(Dt, s, y);
            y.Krok(Dt, s); s.Krok(Dt);
            meld.AddRange(y.Meldunki); y.Meldunki.Clear();
            if (y.Misja.Etap == EtapMisji.Zameldowano) { tZam = i * Dt; break; }
        }
        S("baza potwierdziła meldunek bota radia po (s)", tZam, 20, 200, "s");
        S("potwierdzenia kontaktu", y.MeldunkiKontaktu, 1, 1);

        // 3. nawigator: poprawka na wiatr (WCA = asin(W·sin(WD−TC)/TAS))
        S("kurs bez wiatru = kurs drogi", BotyZalogi.KursZWiatrem(45, 140, 0, 0), 44.9, 45.1, "°");
        S("wiatr 20 kt z prawej (090°), droga 000°, TAS 140", BotyZalogi.KursZWiatrem(0, 140, 90, 20), 8.0, 8.4, "°");

        // 4. strzelec: punkt wyprzedzenia trafia cel (bez błędu), seria w zasięgu po czasie reakcji
        var wylot = new W3(0, 500, 0); var vN = new W3(0, 0, -70);
        var pC = new W3(400, 520, -200); var vC = new W3(-120, 0, 40);
        var p = BotStrzelca.Wyprzedzenie(wylot, vN, pC, vC);
        double tl = p.Dl / Km.V0;   // pocisk: V0 wzdłuż p + prędkość samolotu, opad
        var pocisk = wylot + (p.Norm() * Km.V0 + vN) * tl - new W3(0, 0.5 * 9.81 * tl * tl, 0);
        var cel = pC + vC * tl;
        S("chybienie przy idealnym celowaniu", (pocisk - cel).Dl, 0, 3, "m");
        var bs = new BotStrzelca(3);
        var zero = new Mysliwiec(5, 0); zero.Pojaw(wylot, 1.2, 600, 30);
        var km = new Km(1);
        int strzal = 0; double pierwszy = -1;
        for (int i = 0; i < 4 * 120; i++)
        {
            var (k, sp, _) = bs.Krok(Dt, wylot, vN, new[] { zero }, km, _ => true);
            if (sp) { strzal++; if (pierwszy < 0) pierwszy = i * Dt; }
            if (k == null) { Bledy++; Console.WriteLine("  [!!] strzelec nie widzi celu"); break; }
        }
        S("pierwsza seria po (s, reakcja)", pierwszy, 0.6, 3.0, "s");
        S("część czasu ze spustem (krótkie serie)", strzal / (4.0 * 120), 0.1, 0.8);
        var bs2 = new BotStrzelca(4);
        var (k2, _, _) = bs2.Krok(Dt, wylot, vN, new[] { zero }, km, _ => false);
        S("cel poza polem ostrzału — brak celu", k2 == null ? 0 : 1, 0, 0);
    }

    static string meldunkiOpis(System.Collections.Generic.List<string> m)
    {
        int n = 0; var sb = new System.Text.StringBuilder();
        foreach (var x in m) if (x.StartsWith("Mechanik") || x.StartsWith("Radio") || x.StartsWith("Drugi") || x.StartsWith("Nawigator") || x.StartsWith("Radar")) { if (n++ < 12) sb.Append("\n    ").Append(x); }
        return $"{n}{sb}";
    }
}
