// Statystyka testu wydajności (bez Godota, testowalna): czasy klatek z kolejnych odcinków testu → klatki/s, 1 % najgorszych,
// percentyle, czas GPU/CPU, wywołania rysowania; raport tekstowy i wiersz CSV do porównywania kart.
// Zbieranie w silniku: src/Gra/GraPomiar.cs (test) i src/Gra/LicznikWydajnosci.cs (licznik na ekranie).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Mariner.Ustawienia;

/// <summary>Jeden odcinek testu (np. „kabina pilota”): próbki co klatkę.</summary>
public sealed class OdcinekPomiaru
{
    public readonly string Nazwa;
    public readonly List<float> KlatkaMs = new(), GpuMs = new(), CpuMs = new();
    public long SumaWywolan, SumaTrojkatow;

    public OdcinekPomiaru(string nazwa) { Nazwa = nazwa; }

    public void Dodaj(double klatkaMs, double gpuMs, double cpuMs, long wywolania, long trojkaty)
    {
        if (!(klatkaMs > 0) || !double.IsFinite(klatkaMs)) return;
        KlatkaMs.Add((float)klatkaMs); GpuMs.Add((float)gpuMs); CpuMs.Add((float)cpuMs);
        SumaWywolan += wywolania; SumaTrojkatow += trojkaty;
    }

    public int Klatek => KlatkaMs.Count;
    public double CzasS => KlatkaMs.Sum(x => (double)x) / 1000;
    /// <summary>Średnie klatki/s = liczba klatek / czas (nie średnia z chwilowych fps, która zawyża wynik).</summary>
    public double SredniFps => CzasS > 0 ? Klatek / CzasS : 0;
    public double NajgorszyProcFps(double proc) => Statystyka.NajgorszeFps(KlatkaMs, proc);
    public double Percentyl(double p) => Statystyka.Percentyl(KlatkaMs, p);
    public double SrGpu => GpuMs.Count > 0 ? GpuMs.Average() : 0;
    public double SrCpu => CpuMs.Count > 0 ? CpuMs.Average() : 0;
    public double SrWywolan => Klatek > 0 ? (double)SumaWywolan / Klatek : 0;
    public double SrTrojkatow => Klatek > 0 ? (double)SumaTrojkatow / Klatek : 0;
}

public static class Statystyka
{
    /// <summary>Percentyl czasu klatki (p 0…100), interpolacja liniowa.</summary>
    public static double Percentyl(IReadOnlyList<float> ms, double p)
    {
        if (ms.Count == 0) return 0;
        var s = ms.OrderBy(x => x).ToArray();
        double poz = Math.Clamp(p, 0, 100) / 100 * (s.Length - 1);
        int a = (int)Math.Floor(poz), b = Math.Min(s.Length - 1, a + 1);
        return s[a] + (s[b] - s[a]) * (poz - a);
    }

    /// <summary>„1 % low”: klatki/s liczone ze średniego czasu najgorszego proc % klatek (co najmniej jednej).</summary>
    public static double NajgorszeFps(IReadOnlyList<float> ms, double proc)
    {
        if (ms.Count == 0) return 0;
        int n = Math.Max(1, (int)Math.Ceiling(ms.Count * proc / 100));
        double sr = ms.OrderByDescending(x => x).Take(n).Average(x => (double)x);
        return sr > 0 ? 1000 / sr : 0;
    }

    /// <summary>Krótka ocena dla gracza (progi zgadnięte: 60/40 i 30 kl./s; symulator — 1 % najgorszych liczy się bardziej niż średnia).</summary>
    public static string Ocena(double srFps, double low1)
    {
        if (srFps >= 60 && low1 >= 40) return "PŁYNNIE — można podnieść jakość";
        if (srFps >= 40 && low1 >= 25) return "DOBRZE — gra płynna";
        if (srFps >= 28) return "GRYWALNIE — przy walce i chmurach mogą być przycięcia; spróbuj niższego presetu lub rozdzielczości renderu";
        return "ZA WOLNO — obniż preset (aż do Niskie) i rozdzielczość renderu (do 50 %)";
    }

    static string F(double v, string f = "0.0") => v.ToString(f, CultureInfo.InvariantCulture);

    /// <summary>Raport tekstowy: nagłówek (system, karta, ustawienia — gotowe wiersze), tabela odcinków, razem, ocena.</summary>
    public static string Raport(IReadOnlyList<(string Klucz, string Wartosc)> naglowek, IReadOnlyList<OdcinekPomiaru> odcinki, string ustawienia, bool przerwany)
    {
        var s = new StringBuilder();
        s.AppendLine("MARINER PBM-3D — TEST WYDAJNOŚCI" + (przerwany ? " (PRZERWANY — wynik niepełny)" : ""));
        s.AppendLine(new string('=', 64));
        foreach (var (k, w) in naglowek) s.AppendLine($"{k,-22} {w}");
        s.AppendLine();
        s.AppendLine("ODCINEK                  klatek   kl./s   1% low  0,1% low  p50 ms  p99 ms   GPU ms  CPU ms  wywołań  trójkątów");
        var wszystkie = new OdcinekPomiaru("RAZEM");
        foreach (var o in odcinki)
        {
            if (o.Klatek == 0) continue;
            s.AppendLine(Wiersz(o));
            for (int i = 0; i < o.Klatek; i++) wszystkie.Dodaj(o.KlatkaMs[i], o.GpuMs[i], o.CpuMs[i], 0, 0);
            wszystkie.SumaWywolan += o.SumaWywolan; wszystkie.SumaTrojkatow += o.SumaTrojkatow;
        }
        s.AppendLine(new string('-', 64));
        s.AppendLine(Wiersz(wszystkie));
        s.AppendLine();
        s.AppendLine("OCENA: " + Ocena(wszystkie.SredniFps, wszystkie.NajgorszyProcFps(1)));
        s.AppendLine("GPU ms = czas rysowania na karcie (Godot), CPU ms = przygotowanie rysowania; klatka może czekać też na symulację (fizyka, sieć).");
        s.AppendLine("1% low = klatki/s z najgorszego 1 % klatek (przycięcia).");
        s.AppendLine();
        s.AppendLine("USTAWIENIA (user://ustawienia.cfg):");
        s.Append(ustawienia);
        return s.ToString();
    }

    static string Wiersz(OdcinekPomiaru o) =>
        $"{o.Nazwa,-24} {o.Klatek,6} {F(o.SredniFps),7} {F(o.NajgorszyProcFps(1)),8} {F(o.NajgorszyProcFps(0.1)),9} {F(o.Percentyl(50), "0.00"),7} {F(o.Percentyl(99), "0.00"),7} {F(o.SrGpu, "0.00"),8} {F(o.SrCpu, "0.00"),7} {F(o.SrWywolan, "0"),8} {F(o.SrTrojkatow / 1000, "0") + " tys.",10}";

    /// <summary>Nagłówek CSV (jeden plik na wszystkie testy na tym komputerze).</summary>
    public const string NaglowekCsv = "data;karta;sterownik;preset;rozdzielczosc;skala;sr_fps;low1_fps;low01_fps;p99_ms;gpu_ms;cpu_ms;przerwany";

    public static string WierszCsv(string data, string karta, string sterownik, string preset, string rozdz, double skala, IReadOnlyList<OdcinekPomiaru> odcinki, bool przerwany)
    {
        var w = new OdcinekPomiaru("RAZEM");
        foreach (var o in odcinki)
            for (int i = 0; i < o.Klatek; i++) w.Dodaj(o.KlatkaMs[i], o.GpuMs[i], o.CpuMs[i], 0, 0);
        string Cz(string t) => t.Replace(';', ',').Replace('\n', ' ');
        return string.Join(";", Cz(data), Cz(karta), Cz(sterownik), Cz(preset), Cz(rozdz), F(skala, "0.00"), F(w.SredniFps), F(w.NajgorszyProcFps(1)),
            F(w.NajgorszyProcFps(0.1)), F(w.Percentyl(99), "0.00"), F(w.SrGpu, "0.00"), F(w.SrCpu, "0.00"), przerwany ? "1" : "0");
    }
}
