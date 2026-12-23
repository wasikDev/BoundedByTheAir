// Komunikaty (Sim/Komunikaty.cs) i alarmy (Sim/Alarmy.cs): dotnet run -c Release -- komunikaty
using System;
using System.IO;
using System.Text.RegularExpressions;
using Mariner.Sim;

static class KomunikatyTest
{
    public static void Uruchom(Action<string, bool> spr)
    {
        (string T, string E, string Dla, bool Al)[] p =
        {
            ("Mechanik: głowice lewego 268°C — za gorąco!", "MECHANIK", "engineer", false),
            ("Mechanik: prawy zgasł! Brak paliwa — zawór silnika / zbiornik.", "MECHANIK", "pilot", false),
            ("Bombardier: BOMBY POSZŁY! (2 × 500 lb) Pozostało 6.", "BOMBARDIER", "bombardier", false),
            ("Radar: echo okrętu 30° w prawo, 18 Mm.", "RADAR", "navigator", false),
            ("Nawigator: kurs 270°, do bazy, 40 Mm (ok. 17 min).", "NAWIGATOR", "pilot", false),
            ("Słuchawki ATA, kanał 1 · wieża: zgoda na start", "ATA", "copilot", false),
            ("POŻAR LEWEGO SILNIKA! Paliwo odciąć, chorągiewka, zapłon OFF!", "SILNIKI", "engineer", true),
            ("Woda w kadłubie! Przeciek w przedziale dziobowym (ok. 3 L/s).", "KADŁUB", "engineer", true),
            ("Dostajemy! 5 trafień — skrzydło.", "", "", true),
            ("Zero atakuje z godziny 6, wysoko!", "STRZELCY", "turret_tail", true),
            ("Przerwane: linka steru!", "INSTALACJE", "engineer", false),
            ("km burtowy lewy: koniec zapasu amunicji — trzeba donieść skrzynkę ze stojaka.", "AMUNICJA", "waist_L", false),
            ("ROZKAZ: patrol w sektorze 120°, zaatakować bombami lub torpedami.", "ROZKAZ", "*", false),
            ("Pilot 2 dołączył do załogi.", "", "", false),
        };
        foreach (var (t, e, dla, al) in p)
        {
            var r = Komunikaty.Rozpoznaj(t);
            spr($"„{t[..Math.Min(40, t.Length)]}” → {r.Etykieta} [{string.Join(",", r.Dla)}]{(r.Alarm ? " ALARM" : "")}", r.Etykieta == e && r.Alarm == al && (dla == "" ? r.Dla.Length == 0 : Array.IndexOf(r.Dla, dla) >= 0));
        }
        spr("treść bez powtórzonego nadawcy", Komunikaty.BezNadawcy("Mechanik: głowice", "MECHANIK") == "Głowice" && Komunikaty.BezNadawcy("Przerwane: linka", "INSTALACJE") == "Przerwane: linka");

        // każdy meldunek z kodu symulacji z nadawcą na początku („Mechanik: …”) ma regułę
        int ile = 0; string brak = "";
        foreach (var f in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "../../../../src/Sim"), "*.cs"))
            foreach (Match m in Regex.Matches(File.ReadAllText(f), "(?:Meldunki\\.Add\\(|Melduj\\(\\$?\"[^\"]*\", )\\$?\"([A-ZŻŁŚ][^\"{:]{2,14}): "))
            { ile++; if (Komunikaty.Rozpoznaj(m.Groups[1].Value + ": x").Etykieta == "") brak += m.Groups[1].Value + "; "; }
        spr($"nadawcy z kodu rozpoznani ({ile}){(brak == "" ? "" : " brak: " + brak)}", ile > 30 && brak == "");

        WejscieAlarmow W() => new()
        {
            Cht = new[] { 200.0, 200 }, OlejCisn = new[] { 80.0, 80 }, OlejTemp = new[] { 75.0, 75 }, PaliwoCisn = new[] { 17.0, 17 }, Mp = new[] { 30.0, 30 }, Obroty = new[] { 2300.0, 2300 },
            Pozar = new double[2], PradGen = new[] { 80.0, 80 }, Dziala = new[] { true, true }, PompaSucha = new bool[2], Napiecie = 28, Podcisnienie = 5, RadarJakosc = 1, Ias = 140,
        };
        int Zapalone(Alarmy x) { int n = 0; for (int i = 0; i < Alarmy.Ile; i++) if (x[(Alarm)i] != PoziomAlarmu.Brak) n++; return n; }
        void Kroki(Alarmy x, WejscieAlarmow w, double s) { for (double t = 0; t < s; t += 0.05) x.Krok(w, 0.05); }
        var a = new Alarmy();
        Kroki(a, W(), 10); spr("zwykły przelot: żaden alarm", Zapalone(a) == 0);
        var st = W(); st.Mp = new[] { 52.5, 52.5 }; st.Obroty = new[] { 2800.0, 2800 }; st.Cht = new[] { 230.0, 230 };
        Kroki(a, st, 10); spr("moc startowa: żaden alarm", Zapalone(a) == 0);
        st.Cht = new[] { 245.0, 245 }; Kroki(a, st, 3);   // AN: powyżej 232 °C tylko przez ograniczony czas
        spr("głowice 245 °C: żółte u obu", a[Alarm.GlowiceL] == PoziomAlarmu.Uwaga && a[Alarm.GlowiceP] == PoziomAlarmu.Uwaga && Zapalone(a) == 2);
        a = new(); Kroki(a, W(), 1);
        var g = W(); g.Cht[0] = 265;
        Kroki(a, g, 0.5); spr("krótkie przekroczenie jeszcze nie miga", a[Alarm.GlowiceL] == PoziomAlarmu.Brak);
        Kroki(a, g, 1); spr("głowice 265 °C: alarm tylko lewego", a[Alarm.GlowiceL] == PoziomAlarmu.Alarm && a[Alarm.GlowiceP] == PoziomAlarmu.Brak);
        g.Cht[0] = 258; Kroki(a, g, 3); spr("258 °C: histereza trzyma alarm", a[Alarm.GlowiceL] == PoziomAlarmu.Alarm);
        g.Cht[0] = 240; Kroki(a, g, 3); spr("240 °C: czerwone przechodzi w żółte", a[Alarm.GlowiceL] == PoziomAlarmu.Uwaga);
        g.Cht[0] = 225; Kroki(a, g, 3); spr("225 °C: gaśnie", a[Alarm.GlowiceL] == PoziomAlarmu.Brak);
        var z = W(); z.Dziala = new bool[2]; z.Obroty = new double[2]; z.OlejCisn = new double[2]; z.PaliwoCisn = new double[2]; z.PradGen = new double[2]; z.Napiecie = 0; z.Podcisnienie = 0; z.Ias = 0;
        a = new(); Kroki(a, z, 10); spr("zimny samolot: żaden alarm", Zapalone(a) == 0);
        var o = W(); o.OlejCisn[1] = 20; o.PaliwoCisn[1] = 8; a = new(); Kroki(a, o, 3);
        spr("ciśnienie oleju i paliwa prawego", a[Alarm.OlejCisnP] == PoziomAlarmu.Alarm && a[Alarm.PaliwoCisnP] == PoziomAlarmu.Alarm && Zapalone(a) == 2);
        spr("adresaci", Alarmy.Moj(Alarm.GlowiceL, "engineer") && !Alarmy.Moj(Alarm.GlowiceL, "radio") && Alarmy.Moj(Alarm.PozarKadluba, "radio"));
        for (int i = 0; i < Alarmy.Ile; i++) if (Alarmy.Podpis((Alarm)i) == "") spr($"brak podpisu {(Alarm)i}", false);
    }
}
