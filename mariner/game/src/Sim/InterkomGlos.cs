// Rozmowa głosowa przez interkom (2026-12-24): kodek i zasady słyszalności, bez Godota (testy: `interkom_glos`).
// Głos: mono 8 kHz, µ-law 8 bit (8 kB/s na mówiącego), paczki po 20 ms (160 próbek). Wystarcza na pasmo interkomu (300–3000 Hz)
// i mieści się w łączu przez Hamachi nawet przy czterech rozmówcach naraz.
// Kto może nadawać: zasilony interkom (obwód BEZP12_2 + napięcie), piloci — wtyczka mikrofonu w gnieździe.
// Kto słyszy: zasilony interkom; piloci — pokrętło ICS_n × STACJA_n × wtyczka słuchawek, bombardier — pokrętło głośności, reszta 0,8.
using System;

namespace Mariner.Sim;

public static class InterkomGlos
{
    public const int Czestotliwosc = 8000;
    public const int PaczkaProbek = 160;   // 20 ms

    /// <summary>Zasilony interkom (jak w Systemy: napięcie sieci > 18 V i bezpiecznik BEZP12_2).</summary>
    public static bool Zasilany(StanKabiny k, double napiecie) => napiecie > 18 && k.Wl(Kabina.I("BEZP12_2"));

    /// <summary>Powód, dla którego nie można nadawać (pusty = można). klucz = stanowisko gracza ("pilot", "copilot", "radio"…).</summary>
    public static string BrakNadawania(StanKabiny k, string klucz, double napiecie)
    {
        if (klucz == "") return "usiądź na stanowisku, żeby nadawać";
        if (!Zasilany(k, napiecie)) return "interkom bez zasilania (pulpit pilotów: bezpiecznik BEZP12_2)";
        if (klucz == "pilot" && !k.Wl(Kabina.I("WTYK_MIC_L"))) return "wtyczka mikrofonu wyjęta";
        if (klucz == "copilot" && !k.Wl(Kabina.I("WTYK_MIC_P"))) return "wtyczka mikrofonu wyjęta";
        return "";
    }

    /// <summary>Głośność w moich słuchawkach (0 = nic nie słychać); 1 ≈ normalnie.</summary>
    public static float Slyszalnosc(StanKabiny k, string klucz, double napiecie)
    {
        if (klucz == "" || !Zasilany(k, napiecie)) return 0;
        return klucz switch
        {
            "pilot" => k.W[Kabina.I("ICS_1")] * k.W[Kabina.I("STACJA_L")] * 2 * Kabina.Sluchawki(k, "L"),
            "copilot" => k.W[Kabina.I("ICS_2")] * k.W[Kabina.I("STACJA_P")] * 2 * Kabina.Sluchawki(k, "P"),
            "bombardier" => k.W[Kabina.I("BOM_GLOSNOSC")] * 1.33f,
            _ => 0.8f,
        };
    }

    /// <summary>Przycisk fizyczny w kabinie zamiast klawisza: przycisk na wolancie z wtyczką mikrofonu, rączka PULL (piloci), RL-24 (radio).</summary>
    public static bool PrzyciskFizyczny(StanKabiny k, string klucz) => klucz switch
    {
        "pilot" => k.Wl(Kabina.I("WOLANT_PRZYCISK_L")) && k.Wl(Kabina.I("WTYK_MIC_L")) || k.Wl(Kabina.I("ICS_PULL")) && k.Wl(Kabina.I("WTYK_MIC_L")),
        "copilot" => k.Wl(Kabina.I("WOLANT_PRZYCISK_P")) && k.Wl(Kabina.I("WTYK_MIC_P")),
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
