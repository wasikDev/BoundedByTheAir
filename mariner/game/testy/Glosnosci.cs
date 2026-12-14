// Pomiar głośności syntetycznych dźwięków (dBFS) — do wyrównania miksu bez odsłuchu: kliknięcia kabiny przy
// ich głośnościach z Kokpit.KlikDb, silnik/śmigło/wiatr w kabinie na postoju, w rozruchu i w przelocie.
using System;
using Mariner.Audio;

static class Glosnosci
{
    static (double rms, double szczyt) Poziom(float[] s, int od = 0, int ile = -1)
    {
        if (ile < 0) ile = s.Length - od;
        double e = 0, p = 0;
        for (int i = od; i < od + ile; i++) { e += s[i] * s[i]; p = Math.Max(p, Math.Abs(s[i])); }
        return (Math.Sqrt(e / Math.Max(1, ile)), p);
    }
    static double Db(double a) => a <= 1e-9 ? -120 : 20 * Math.Log10(a);

    public static void Uruchom()
    {
        float[] klikDb = { -4, -5, -7, -5, -11, -9 };   // jak Kokpit.KlikDb
        for (int k = 0; k < Synteza.IleKlikow; k++)
        {
            var s = Synteza.Klikniecie((Synteza.Klik)k);
            // RMS z 50 ms wokół szczytu (krótki dźwięk: liczy się jego „głośność chwilowa”)
            int ip = 0; for (int i = 0; i < s.Length; i++) if (Math.Abs(s[i]) > Math.Abs(s[ip])) ip = i;
            int od = Math.Max(0, ip - Synteza.Fs / 100), ile = Math.Min(s.Length - od, Synteza.Fs / 20);
            var (r, p) = Poziom(s, od, ile);
            Console.WriteLine($"  klik {(Synteza.Klik)k,-11} szczyt {Db(p) + klikDb[k],6:F1} dBFS  RMS50ms {Db(r) + klikDb[k],6:F1} dBFS  (KlikDb {klikDb[k]})");
        }
        var sil = Poziom(Synteza.Silnik()); var sm = Poziom(Synteza.Smiglo()); var wi = Poziom(Synteza.Wiatr());
        foreach (var (nazwa, obr, moc, tas) in new[] { ("rozruch/mały gaz", 700.0, 80.0, 0.0), ("start", 2800.0, 1900.0, 80.0), ("przelot", 2100.0, 1000.0, 150.0) })
        {
            Miks.Silnik(obr, moc, out _, out double gs); Miks.Smiglo(obr, moc, out _, out double gm); Miks.Wiatr(tas, out _, out double gw);
            // w kabinie: odległość do silnika ~3,9 m przy UnitSize 25 → wzmocnienie do MaxDb +6
            double kab = 6 + 20 * Math.Log10(0.63);   // MaxDb +6, w kabinie −4 dB (Dzwiek.Aktualizuj)
            double suma = Math.Pow(gs * sil.rms, 2) + Math.Pow(gm * sm.rms, 2);
            double e = Db(Math.Sqrt(2 * suma)) + kab, w = Db(gw * 0.6 * wi.rms);
            Console.WriteLine($"  {nazwa,-17} silniki+śmigła ~{e,6:F1} dBFS RMS (przed filtrem kabiny 2,2 kHz), wiatr {w,6:F1}");
        }
    }
}
