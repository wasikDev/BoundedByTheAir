// Rozmowa głosowa przez interkom (2026-12-24): kodek i zasady słyszalności, bez Godota (testy: `interkom_glos`).
// Głos: mono 8 kHz, µ-law 8 bit (8 kB/s na mówiącego), paczki po 20 ms (160 próbek). Wystarcza na pasmo interkomu (300–3000 Hz)
// i mieści się w łączu przez Hamachi nawet przy czterech rozmówcach naraz.
// Kto może nadawać: zasilony interkom (obwód D9 mechanika + napięcie), piloci — wtyczka mikrofonu w gnieździe i suwak pulpitu 15 nie na radiostacji ATA.
// Kto słyszy: zasilony interkom; piloci — suwak pulpitu 15, pokrętło ICS_n × STACJA_n × wtyczka słuchawek, bombardier — pokrętło głośności, reszta 0,8.
using System;

namespace Mariner.Sim;

public static class InterkomGlos
{
    public const int Czestotliwosc = 8000;
    public const int PaczkaProbek = 160;   // 20 ms

    /// <summary>Zasilony interkom (jak w Systemy: napięcie sieci > 18 V i wyłącznik obwodu D9 u mechanika).</summary>
    public static bool Zasilany(StanKabiny k, double napiecie) => napiecie > 18 && Kabina.ObwodWl(k, Kabina.ObwInterkom);

    /// <summary>Powód, dla którego nie można nadawać (pusty = można). klucz = stanowisko gracza ("pilot", "copilot", "radio"…).</summary>
    public static string BrakNadawania(StanKabiny k, string klucz, double napiecie)
    {
        if (klucz == "") return "usiądź na stanowisku, żeby nadawać";
        if (!Zasilany(k, napiecie)) return "interkom bez zasilania (prąd i wyłącznik obwodu D9 u mechanika)";
        if (klucz == "pilot" && !k.Wl(Kabina.I("WTYK_MIC_L"))) return "wtyczka mikrofonu wyjęta";
        if (klucz == "copilot" && !k.Wl(Kabina.I("WTYK_MIC_P"))) return "wtyczka mikrofonu wyjęta";
        if (klucz is "pilot" or "copilot" && !Kabina.NaInterkomie(k, klucz == "pilot" ? "L" : "P")) return "mikrofon na radiostacji ATA (suwak interkomu, pulpit 15: położenie 3 albo 4)";
        return "";
    }

    /// <summary>Głośność w moich słuchawkach (0 = nic nie słychać); 1 ≈ normalnie.</summary>
    public static float Slyszalnosc(StanKabiny k, string klucz, double napiecie)
    {
        if (klucz == "" || !Zasilany(k, napiecie)) return 0;
        return klucz switch
        {
            "pilot" => Kabina.NaInterkomie(k, "L") ? Kabina.GlosnoscPilota(k, "L") : 0,
            "copilot" => Kabina.NaInterkomie(k, "P") ? Kabina.GlosnoscPilota(k, "P") : 0,
            "bombardier" => k.W[Kabina.I("BOM_GLOSNOSC")] * 1.33f,
            _ => 0.8f,
        };
    }

    /// <summary>Przycisk fizyczny w kabinie zamiast klawisza: przycisk na wolancie z wtyczką mikrofonu (piloci), RL-24 (radio).</summary>
    public static bool PrzyciskFizyczny(StanKabiny k, string klucz) => klucz switch
    {
        "pilot" => Kabina.MowiInterkomem(k, "L"),
        "copilot" => Kabina.MowiInterkomem(k, "P"),
        "radio" => k.Wl(Kabina.I("RL24_PTT")),
        _ => false,
    };

    // ---------------- kodek ----------------
    public static byte KodujMu(float x)
    {
        const int Bias = 0x84, Max = 32635;
        int s = (int)Math.Clamp(x * 32767f, -32767f, 32767f);
        int znak = s < 0 ? 0x80 : 0;
        if (s < 0) s = -s;
        if (s > Max) s = Max;
        s += Bias;
        int wykl = 7;
        for (int maska = 0x4000; (s & maska) == 0 && wykl > 0; maska >>= 1) wykl--;
        int mant = (s >> (wykl + 3)) & 0x0F;
        return (byte)~(znak | (wykl << 4) | mant);
    }

    public static float DekodujMu(byte b)
    {
        b = (byte)~b;
        int znak = b & 0x80, wykl = (b >> 4) & 7, mant = b & 0x0F;
        int s = (((mant << 3) + 0x84) << wykl) - 0x84;
        return (znak != 0 ? -s : s) / 32768f;
    }

    /// <summary>Zmniejsza częstotliwość próbkowania średnią z okna (prosty filtr dolnoprzepustowy); stan zostaje między wywołaniami.</summary>
    public sealed class Decymator
    {
        readonly double krok;           // próbek wejścia na próbkę wyjścia
        double suma, ile, granica;
        public Decymator(double czestWejscia) { krok = czestWejscia / Czestotliwosc; granica = krok; }
        public void Dodaj(float x, System.Collections.Generic.List<float> wyj)
        {
            suma += x; ile++; granica -= 1;
            if (granica <= 0) { wyj.Add((float)(suma / ile)); suma = 0; ile = 0; granica += krok; }
        }
        public void Zeruj() { suma = 0; ile = 0; granica = krok; }
    }
}
