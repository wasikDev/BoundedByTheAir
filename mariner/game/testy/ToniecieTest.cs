// Tonięcie samolotu i tratwa (Sim/Toniecie.cs, Ponton.cs, LinaKotwicy.cs): rozbity kadłub opiera się na skrzydłach, idzie pod wodę dopiero po czasie
// z Misja, zatrzymuje się w głębi; tratwa z ludźmi odchodzi od samolotu, ale nie odpływa daleko; miejsca w tratwie; kształt liny kotwicznej.
using System;
using System.Collections.Generic;
using Mariner.Sim;

static class ToniecieTest
{
    enum Tryb { Rozbity, Dziob, Ogon }

    static (Samolot S, Systemy Y) Nowy(Geometria geo, Tryb t, double wiatrKt)
    {
        var s = new Samolot(geo, 48000); s.Wiatr.PredkoscKt = wiatrKt; s.Wiatr.ZKierunku = 60; s.Wiatr.Turbulencja = 0;
        s.UstawNaWodzie(new W3(40000, 0, 0), 60 * Jedn.Deg); 
        var y = new Systemy { LosoweAwarie = false }; y.Misja = new Misja(5); y.Misja.Etap = EtapMisji.Patrol; y.Misja.Czas = 100; y.PoUstawieniu(s, false);
        for (int i = 0; i < 2; i++) { y.Dziala[i] = false; s.Silniki[i].Pracuje = false; s.Silniki[i].UstawObroty(0); }
        for (int i = 0; i < 360; i++) s.Krok(1 / 120.0);
        if (t == Tryb.Rozbity) { y.KadlubRozbity = true; for (int k = 0; k < 5; k++) y.Przeciek[k] = 300; }
        else { y.Przeciek[t == Tryb.Dziob ? 1 : 3] = 40; y.Przeciek[t == Tryb.Dziob ? 2 : 4] = 30; }
        return (s, y);
    }

    public static void Uruchom(Geometria geo, Action<string, bool, string> spr, bool tabela = false)
    {
        foreach (Tryb t in Enum.GetValues<Tryb>())
        {
            double wiatr = t == Tryb.Rozbity ? 14 : 0; var (s, y) = Nowy(geo, t, wiatr);
            double min60 = 9, minPrzed = 9, tZat = -1, pochMax = 0, wKadlubie = 99, odlPrzed = 0, odlPo = 0; var start = s.Poz; bool nan = false; int naDnie = 0;
            for (int i = 0; i < 60 * 480 && naDnie < 600; i++)
            {
                double c = i / 60.0;
                y.Krok(1 / 60.0, s); s.Krok(1 / 60.0); if (s.Tonie && s.V.Dl < 1e-6) naDnie++; y.Misja.CzasAwaryjnego = 0;
                if (i == 300) y.Ponton.Przelacz(s);
                if (i == 3600) { y.Ponton.Opusc(s, 11, true); }
                s.Q.Katy(out double kurs, out double p, out double r); nan |= double.IsNaN(s.Poz.Y + p + r);
                if (tZat < 0 && s.Tonie) { tZat = c; odlPrzed = Odl(); }
                if (!s.Tonie) minPrzed = Math.Min(minPrzed, s.Poz.Y);
                if (s.Tonie && c < tZat + 40) { if (Math.Abs(p) > Math.Abs(pochMax)) pochMax = p; odlPo = Odl(); }
                if (i > 300 && !s.Tonie) { double dx = y.Ponton.X - s.Poz.X, dz = y.Ponton.Z - s.Poz.Z; wKadlubie = Math.Min(wKadlubie, Math.Sqrt(dx * dx + dz * dz)); }
                if (tabela && i % 1200 == 0) Console.WriteLine($"  {t} t={c:F0} y={s.Poz.Y:F2} p={p / Jedn.Deg:F1} r={r / Jedn.Deg:F1} przesunięcie={(s.Poz - start).Dl:F0} v={s.V.Dl:F2} tratwa={y.Ponton.Stan} {Odl():F0} m");
            }
            double Odl() { double dx = y.Ponton.X - s.Poz.X, dz = y.Ponton.Z - s.Poz.Z; return Math.Sqrt(dx * dx + dz * dz); }
            spr($"{t}: przed zatonięciem trzyma się na wodzie", minPrzed > -3.5, $"najniżej {minPrzed:F1} m");
            spr($"{t}: zaczyna iść pod wodę", tZat > 200, $"po {tZat:F0} s");
            spr($"{t}: schodzi w głąb i zatrzymuje się", !nan && s.Poz.Y < Samolot.GlebokoscKoncowa + 1 && s.Poz.Y > Samolot.GlebokoscKoncowa - 5 && s.V.Dl < 0.1, $"{s.Poz.Y:F1} m, {s.V.Dl:F2} m/s");
            spr($"{t}: przechyla się wyraźnie na jeden koniec", Math.Abs(pochMax) > 10 * Jedn.Deg, $"{pochMax / Jedn.Deg:F0}°");
            if (t == Tryb.Dziob) spr("przecieki z przodu: dziobem w dół", pochMax < 0, "");
            if (t == Tryb.Ogon) spr("przecieki z tyłu: ogonem w dół", pochMax > 0, "");
            spr($"{t}: tratwa jest w pobliżu i poza kadłubem, gdy samolot tonie", odlPrzed is > 25 and < 75, $"{odlPrzed:F0} m, po 40 s {odlPo:F0} m, najbliżej {wKadlubie:F1} m");
        }

        var m = new List<W3>(); double blisko = 9;
        for (int i = 0; i < Ponton.Zaloga; i++) m.Add(Ponton.Miejsce(i).Biodra);
        for (int i = 0; i < m.Count; i++) for (int k = 0; k < i; k++) blisko = Math.Min(blisko, (m[i] - m[k]).Dl);
        spr("w tratwach jest miejsce dla całej załogi", Ponton.Miejsc >= Ponton.Zaloga && blisko > 0.3, $"{Ponton.Miejsc} miejsc, najbliżsi {blisko:F2} m");

        foreach (double d in new[] { 0.5, 20, Math.Sqrt(Samolot.KotwicaLina * Samolot.KotwicaLina - Samolot.KotwicaGlebokosc * Samolot.KotwicaGlebokosc) * 0.97 })
        {
            var od = new W3(0, 1.5, 0); var kon = new W3(d, -Samolot.KotwicaGlebokosc, 0); var l = LinaKotwicy.Punkty(od, kon, Samolot.KotwicaLina, 14); bool ok = (l[0] - od).Dl < 0.05;
            foreach (var p in l) ok &= !double.IsNaN(p.X) && p.X > -0.05 && p.X < d + 0.05;
            for (int i = 1; i < l.Count; i++) ok &= l[i].Y < l[i - 1].Y;
            spr($"lina kotwiczna, kotwica {d:F0} m dalej: od dziobu w dół, w stronę kotwicy", ok, $"pod wodą {l[^1].X:F1} m od dziobu");
        }
    }
}
