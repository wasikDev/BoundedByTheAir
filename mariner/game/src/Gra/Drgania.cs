// Drgania kabiny z telemetrii (host i klienci liczą to samo, bez ruchu w sieci): brzęczenie od silników,
// uderzenia kadłuba o fale przy rozbiegu i wodowaniu, trzepotanie przed przeciągnięciem i turbulencja (zmiany Nz).
// Służy kamerze z oczu (lekkie drżenie głowy) i wskazówkom przyrządów (drżenie igieł). Sila = 0 wyłącza (ustawienia).
using System;
using Godot;

namespace Mariner.Gra;

public static class Drgania
{
    /// <summary>Mnożnik drgań kamery 0..1,5 (menu ustawień; flaga --bez-drgan = 0). Wskazówki drżą niezależnie od niego.</summary>
    public static float Sila = 1f;

    /// <summary>Poziomy 0..1 z ostatniej klatki.</summary>
    public static float Silniki, Woda, Trzepot, Turbulencja, Rozruch;
    /// <summary>0..1: jak mocno własny pilot siłuje się ze sterami (ustawia Gra; poza fotelem pilota 0).</summary>
    public static float Wysilek;
    /// <summary>Odrzut km przy oku strzelca (rośnie z każdym strzałem, gaśnie w ~0,1 s).</summary>
    public static float Odrzut;

    static double t;
    static float nzPoprz = 1, nzSzum;

    // gładki szum 1D (wartości w węzłach całkowitych z hasza, interpolacja kosinusowa) — bez alokacji
    static float H(int i, int ziarno)
    {
        uint x = (uint)(i * 374761393 + ziarno * 668265263);
        x = (x ^ (x >> 13)) * 1274126177u;
        return ((x ^ (x >> 16)) & 0xFFFF) / 32767.5f - 1f;
    }

    public static float Szum(double czas, int ziarno)
    {
        int i = (int)Math.Floor(czas);
        float f = (float)(czas - i);
        f = f * f * (3 - 2 * f);
        return H(i, ziarno) * (1 - f) + H(i + 1, ziarno) * f;
    }

    /// <summary>Co klatkę, przed ustawieniem kamery: przelicza poziomy drgań z telemetrii.</summary>
    public static void Krok(float[]? tel, double dt)
    {
        t += dt;
        Odrzut *= Mathf.Exp(-(float)dt * 14);
        if (tel == null || tel.Length < Tel.Ile || tel[Tel.Pauza] > 0.5f) { Silniki = Woda = Trzepot = Turbulencja = Rozruch = 0; return; }
        float obr = Mathf.Max(tel[Tel.Obr0], tel[Tel.Obr1]);
        float moc = Mathf.Clamp((Mathf.Max(0, tel[Tel.Moc0]) + Mathf.Max(0, tel[Tel.Moc1])) / 3800f, 0, 1);
        Silniki = obr < 150 ? 0 : Mathf.Clamp(0.25f + 0.45f * moc + 0.3f * obr / 2800f, 0, 1);
        float mala(float x) => x < 60 ? 0 : Mathf.Clamp((750 - x) / 400, 0, 1);
        Rozruch = Mathf.Max(mala(tel[Tel.Obr0]), mala(tel[Tel.Obr1]));
        bool naWodzie = tel[Tel.NaWodzie] > 0.5f;
        float ias = Mathf.Max(0, tel[Tel.Ias]);
        float morze = tel.Length > Tel.Morze ? Mathf.Clamp(tel[Tel.Morze], 0.3f, 3f) : 1f;
        float cel = naWodzie ? Mathf.Clamp(ias / 60f, 0, 1.2f) * (0.4f + 0.4f * morze) : 0;
        Woda += (cel - Woda) * Mathf.Min(1, (float)dt * 4);
        // trzepotanie: od ok. 14° kąta natarcia (przed przeciągnięciem) — tylko w powietrzu
        float alfa = Mathf.RadToDeg(tel[Tel.Alfa]);
        Trzepot = naWodzie ? 0 : Mathf.Clamp((alfa - 13.5f) / 5f, 0, 1) * Mathf.Clamp(ias / 50f, 0, 1);
        // turbulencja: gwałtowne zmiany przeciążenia (porywy, ostre manewry)
        float nz = tel[Tel.Nz];
        float dnz = Mathf.Abs(nz - nzPoprz) / Mathf.Max((float)dt, 1e-3f);
        nzPoprz = nz;
        nzSzum += (Mathf.Clamp(dnz / 6f, 0, 1) - nzSzum) * Mathf.Min(1, (float)dt * 3);
        Turbulencja = naWodzie ? 0 : nzSzum;
    }

    /// <summary>Obrót głowy (pochylenie, odchylenie, przechylenie w radianach) do pomnożenia z bazą kamery z oczu.</summary>
    public static Basis Glowa()
    {
        if (Sila <= 0 && Odrzut < 0.01f) return Basis.Identity;
        float ile = Sila * (Ustawienia.D.KomfortKamery ? 0.35f : 1);   // komfort kamery zostawia tylko ślad drgań
        // silniki: drobne brzęczenie (szybki szum ~ 25 Hz), woda: pojedyncze uderzenia ~ 3 Hz, trzepot ~ 8 Hz
        float s = Silniki * 0.0006f, w = Woda * 0.008f, b = Trzepot * 0.007f, tb = Turbulencja * 0.005f;
        float poch = s * Szum(t * 27, 1) + w * Szum(t * 3.1, 2) + b * Szum(t * 8, 3) + tb * Szum(t * 4, 4);
        float odch = s * Szum(t * 23, 5) + 0.3f * w * Szum(t * 2.3, 6) + 0.6f * b * Szum(t * 7, 7) + 0.5f * tb * Szum(t * 3.3, 8);
        float prze = s * Szum(t * 31, 9) + 0.5f * w * Szum(t * 2.7, 10) + 0.5f * b * Szum(t * 9, 11) + tb * Szum(t * 2.5, 12);
        // zimny silnik na małych obrotach kolebie gondolami, a z nimi kabiną; pilot, który się zapiera, trzęsie głową
        prze += Rozruch * 0.0016f * Szum(t * 7, 16); poch += Rozruch * 0.0008f * Szum(t * 6, 17) + Wysilek * 0.0016f * Szum(t * 9, 18);
        poch *= ile; odch *= ile; prze *= ile;
        float o = Mathf.Min(Odrzut, 2.5f) * Sila;
        poch += o * (0.0035f + 0.003f * Szum(t * 37, 13)); odch += o * 0.002f * Szum(t * 29, 14); prze += o * 0.0015f * Szum(t * 33, 15);
        return new Basis(Vector3.Up, odch) * new Basis(Vector3.Right, poch) * new Basis(Vector3.Back, prze);
    }

    /// <summary>Drżenie kolumny (X), wolantu (Y) i pedałów (Z) w ułamku pełnego wychylenia: silniki, dno o fale, trzepotanie steru
    /// wysokości przed przeciągnięciem, zaparte ręce. Tylko obraz; powolne szarpanie od porywów liczy fizyka (Samolot.KrokWolantow).</summary>
    public static Vector3 Wolant()
    {
        float m = Mathf.Min(Sila, 1);
        if (m <= 0) return Vector3.Zero;
        float s = Silniki * 0.004f + Rozruch * 0.012f, w = Woda * 0.05f, r = Wysilek * 0.018f;
        return m * new Vector3(s * Szum(t * 19, 21) + w * Szum(t * 5, 22) + Trzepot * 0.12f * Szum(t * 11, 23) + r * Szum(t * 9, 24),
            s * Szum(t * 21, 25) + w * Szum(t * 4.3, 26) + Trzepot * 0.05f * Szum(t * 9, 27) + r * Szum(t * 8, 28),
            0.6f * w * Szum(t * 3.7, 29) + Trzepot * 0.04f * Szum(t * 8, 30));
    }

    /// <summary>Drżenie wskazówki w stopniach (każda igła z własnym ziarnem): silniki + woda + trzepot.</summary>
    public static float Igla(int ziarno)
    {
        float a = Silniki * 0.35f + Woda * 1.2f + Trzepot * 1.5f + Turbulencja * 0.8f;
        if (a <= 0.001f) return 0;
        return a * (0.7f * Szum(t * 17 + ziarno * 0.37, ziarno) + 0.3f * Szum(t * 41 + ziarno, ziarno + 77));
    }
}
