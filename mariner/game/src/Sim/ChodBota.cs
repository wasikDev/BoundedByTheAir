// Bot chodzący po kadłubie (od 2026-12-22, prośba usera: mechanik ma dochodzić do naprawy, a nie pojawiać się na miejscu).
// Trasa: A* po siatce 4 cm z tych samych reguł co chód gracza (Wnetrze.Ruch: podłogi, drzwi, meble, schodki), wygładzona do
// odcinków prostych; liczona w tle, żeby host nie gubił klatek. Klapę schodków 53 bot otwiera przed sobą i zamyka za sobą.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Mariner.Sim;

public static class TrasaZalogi
{
    const double Siatka = 0.04, MaxStopien = 0.32;   // podest pilotów i próg dźwigara mają 0,30 m; bokiem na schodki się nie wchodzi

    /// <summary>Punkty stóp od startu do celu (oba na podłodze); null = nie da się dojść. wn musi mieć klapę otwartą (KlapaZamknieta = null).</summary>
    public static List<W3>? Znajdz(Wnetrze wn, W3 start, W3 cel)
    {
        static (int, int, int) Klucz(W3 p) => ((int)Math.Round(p.X / Siatka), (int)Math.Round(p.Y / 0.25), (int)Math.Round(p.Z / Siatka));
        double H(W3 p) => Math.Sqrt((p.X - cel.X) * (p.X - cel.X) + (p.Z - cel.Z) * (p.Z - cel.Z));
        var kosztDo = new Dictionary<(int, int, int), double>();
        var skad = new Dictionary<(int, int, int), (W3 P, (int, int, int) Z)>();
        var kol = new PriorityQueue<(W3 P, double K), double>();
        var k0 = Klucz(start);
        kosztDo[k0] = 0; skad[k0] = (start, k0); kol.Enqueue((start, 0), H(start));
        while (kol.TryDequeue(out var w, out _))
        {
            var kw = Klucz(w.P);
            if (w.K > kosztDo[kw] + 1e-9) continue;
            if (H(w.P) < 0.08 && Math.Abs(w.P.Y - cel.Y) < 0.15)
            {
                var pkt = new List<W3> { cel };
                for (var k = kw; k != k0; k = skad[k].Z) pkt.Add(skad[k].P);
                pkt.Add(start); pkt.Reverse();
                return Wygladz(wn, pkt);
            }
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                {
                    if (i == 0 && j == 0) continue;
                    var (x, h, s) = wn.Ruch(w.P.X, w.P.Y, w.P.Z, i * Siatka, j * Siatka);
                    if (Math.Abs(x - w.P.X - i * Siatka) > 0.005 || Math.Abs(s - w.P.Z - j * Siatka) > 0.005) continue;   // zablokowany
                    if (Math.Abs(h - w.P.Y) > Stopien(wn, x, s) || wn.PrzyKrawedziSchodkow(x, s, 0.08)) continue;
                    var n = new W3(x, h, s); var kn = Klucz(n);
                    double koszt = w.K + Siatka * Math.Sqrt(i * i + j * j) + 2 * Math.Abs(h - w.P.Y);
                    if (kosztDo.TryGetValue(kn, out double st) && st <= koszt + 1e-9) continue;
                    kosztDo[kn] = koszt; skad[kn] = (n, kw); kol.Enqueue((n, koszt), koszt + H(n));
                }
        }
        return null;
    }

    /// <summary>Na schodkach zmiana wysokości jest ciągła (nie wchodzi się na nie od spodu ani z boku).</summary>
    static double Stopien(Wnetrze wn, double x, double s) => wn.WOtworzePokladu(x, s, 0) ? 0.15 : MaxStopien;

    static List<W3> Wygladz(Wnetrze wn, List<W3> p)
    {
        var w = new List<W3> { p[0] };
        for (int i = 0; i < p.Count - 1;)
        {
            int j = Math.Min(p.Count - 1, i + 60);
            while (j > i + 1 && !Prosto(wn, p[i], p[j])) j -= Math.Max(1, (j - i) / 5);
            w.Add(p[j]); i = j;
        }
        return w;
    }

    /// <summary>Czy idąc prosto od a dojdzie się do b (stopy na tej samej wysokości co b).</summary>
    static bool Prosto(Wnetrze wn, W3 a, W3 b)
    {
        double dx = b.X - a.X, ds = b.Z - a.Z, l = Math.Sqrt(dx * dx + ds * ds);
        int n = Math.Max(1, (int)Math.Ceiling(l / 0.03));
        var p = (x: a.X, h: a.Y, s: a.Z);
        for (int i = 1; i <= n; i++)
        {
            double h0 = p.h;
            p = wn.Ruch(p.x, p.h, p.s, dx / n, ds / n);
            if (Math.Abs(p.h - h0) > Stopien(wn, p.x, p.s) || wn.PrzyKrawedziSchodkow(p.x, p.s, 0.06)) return false;
            if (Math.Abs(p.x - a.X - dx * i / n) > 0.01 || Math.Abs(p.s - a.Z - ds * i / n) > 0.01) return false;
        }
        return Math.Abs(p.h - b.Y) < 0.05;
    }
}

public class ChodBota
{
    public const double Predkosc = 1.2;      // (zgadnięte) m/s; gracz idzie 1,4
    readonly Wnetrze wn;                     // własna kopia z klapą „otwartą”: trasa prowadzi przez schodki, klapę otwiera bot
    public ChodBota(GeoWnetrze dane) { wn = new Wnetrze(dane); }

    public double CzekaNaKlape;              // s czekania, aż człowiek zejdzie z klapy (0 = nie czeka); bot wtedy prosi o zejście
    public bool PozaFotelem;                 // idzie albo pracuje; false = siedzi na stanowisku
    public W3 Poz;                           // stopy, układ modelu
    public double Yaw;                       // jak u gracza: 0 = przodem do dziobu
    public bool WTle = true;                 // testy: false = trasa liczona od razu
    // połączenia z grą (testy zostawiają puste)
    public Func<W3, bool>? KtosNaKlapie;     // człowiek stoi na klapie albo na schodkach — nie ruszać jej
    public Func<W3, double>? Mnoznik;        // woda, mijanie ludzi
    W3 cel; bool maCel; List<W3>? trasa; int nr; Task<List<W3>?>? zadanie; bool otworzylem;

    public W3? Stanie(W3 przy) => wn.MiejsceDoStania(przy);

    /// <summary>Wstaje z fotela (przy = miejsce fotela na wysokości siedzenia).</summary>
    public void Wstan(W3 przy)
    {
        if (PozaFotelem || wn.MiejsceDoStania(przy) is not W3 p) return;
        PozaFotelem = true; Poz = p; maCel = false; trasa = null; zadanie = null;
    }

    public void Reset(StanKabiny? k = null)
    {
        PozaFotelem = false; maCel = false; trasa = null; zadanie = null;
        if (k != null) ZamknijKlape(k, true);
    }

    /// <summary>Trasa do c, a gdy c jest odgrodzone (kabina toalety nie ma w modelu wejścia) — do osi kadłuba na tej samej stacji.</summary>
    public List<W3>? Trasa(W3 a, W3 c) =>
        TrasaZalogi.Znajdz(wn, a, c) ?? (wn.MiejsceDoStania(new W3(0, c.Y, c.Z)) is W3 o ? TrasaZalogi.Znajdz(wn, a, o) : null);

    /// <summary>Krok w stronę c; true = jest na miejscu. mozeIsc = false: samolotem rzuca, stoi i się trzyma.</summary>
    public bool Idz(double dt, W3 c, StanKabiny k, bool mozeIsc)
    {
        if (!maCel || (c - cel).Dl > 0.05)
        {
            cel = c; maCel = true; trasa = null; nr = 0;
            W3 a = Poz;
            if (WTle) zadanie = Task.Run(() => Trasa(a, c)); else { zadanie = null; trasa = Trasa(a, c) ?? new List<W3> { c }; }
        }
        if (trasa == null)
        {
            if (zadanie is not { IsCompleted: true } z) return false;
            // brak dojścia nie powinien się zdarzyć (test „boty” sprawdza wszystkie miejsca napraw); wtedy jak dawniej od razu na miejscu
            trasa = z.IsCompletedSuccessfully && z.Result != null ? z.Result : new List<W3> { c };
            zadanie = null;
            if (trasa.Count == 1) Poz = c;
        }
        ZamknijKlape(k, false);
        double bylo = CzekaNaKlape; CzekaNaKlape = 0;
        if (nr >= trasa.Count) return true;
        if (!mozeIsc) return false;
        if (KlapaPrzedNami() is W3 otw && Klapa(k) == 0)
        {
            if (KtosNaKlapie?.Invoke(otw) == true) { CzekaNaKlape = bylo + dt; return false; }   // czeka, aż człowiek zejdzie z klapy
            k.Ustaw(Kabina.I("WLAZ_53"), 1); otworzylem = true;
        }
        double nach = wn.Nachylenie(Poz.X, Poz.Z, Poz.Y);
        double droga = Predkosc * dt * (nach > 0.5 ? Math.Min(1, 0.6 / nach) : 1) * (Mnoznik?.Invoke(Poz) ?? 1);
        while (droga > 1e-9 && nr < trasa.Count)
        {
            double dx = trasa[nr].X - Poz.X, ds = trasa[nr].Z - Poz.Z, l = Math.Sqrt(dx * dx + ds * ds);
            if (l < 0.01) { Poz = trasa[nr]; nr++; continue; }
            double m = Math.Min(1, droga / l);
            var p = new W3(Poz.X + dx * m, Poz.Y, Poz.Z + ds * m);
            Poz = new W3(p.X, wn.Podloga(p.X, p.Z, Poz.Y) ?? Poz.Y, p.Z);
            Obroc(Math.Atan2(-dx, -ds), dt);
            droga -= l * m;
        }
        return nr >= trasa.Count;
    }

    public void Obroc(double yaw, double dt) => Yaw += Math.IEEERemainder(yaw - Yaw, 2 * Math.PI) * Math.Min(1, dt / 0.15);

    static int Klapa(StanKabiny k) => k.Poz(Kabina.I("WLAZ_53"));

    /// <summary>Punkt schodków pod klapą na najbliższych 0,8 m trasy (albo tu, gdzie bot stoi).</summary>
    W3? KlapaPrzedNami()
    {
        if (wn.WOtworzePokladu(Poz.X, Poz.Z, 0)) return Poz;
        double zost = 0.8; var a = Poz;
        for (int i = nr; i < trasa!.Count && zost > 0; i++)
        {
            var d = trasa[i] - a; double l = Math.Sqrt(d.X * d.X + d.Z * d.Z);
            for (double t = 0; t <= Math.Min(l, zost); t += 0.05)
            {
                var p = a + d * (l > 1e-6 ? t / l : 0);
                if (wn.WOtworzePokladu(p.X, p.Z, 0)) return p;
            }
            zost -= l; a = trasa[i];
        }
        return null;
    }

    void ZamknijKlape(StanKabiny k, bool odRazu)
    {
        if (!otworzylem) return;
        if (Klapa(k) == 0) { otworzylem = false; return; }       // ktoś już zamknął
        if (!odRazu && (wn.WOtworzePokladu(Poz.X, Poz.Z, 0.5) || trasa != null && KlapaPrzedNami() != null)) return;
        if (KtosNaKlapie?.Invoke(Poz) == true) return;
        k.Ustaw(Kabina.I("WLAZ_53"), 0); otworzylem = false;
    }
}
