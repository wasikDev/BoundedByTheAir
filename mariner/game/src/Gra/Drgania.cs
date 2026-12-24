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

    /// <summary>Wykrywacz uderzeń dna o fale: z niego jest huk (DzwiekBiblioteka), bryzg (BryzgiWody) i wstrząs niżej.</summary>
    public static readonly Mariner.Sim.UderzeniaDna Dno = new();
    /// <summary>O ile prawy silnik kręci się inaczej niż lewy: regulatory nigdy nie trzymają równo, więc różnica powoli płynie.
    /// Ta sama liczba stroi dźwięk (DzwiekSilniki) i drgania kabiny, dlatego dudnienie słychać i widać razem.</summary>
    public static double RozstrojPrawego { get; private set; } = 1.004;
    static double fazaDudnienia;
    static float trafienie; static double odTrafienia = 9;
    static float szarpniecie, obrP0, obrP1;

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

    static Vector3 kopniecie;
    /// <summary>Pocisk uderzył w nasz samolot; sila 0..1 (20 mm tuż obok = 1), kier = kierunek lotu pocisku (układ modelu). Najpierw kopnięcie
    /// kabiny w tę stronę i szybkie szarpnięcie ok. 9 Hz, a po mocnym trafieniu kadłub jeszcze kołysze się ok. 3 Hz (zgadnięte;
    /// 2026-12-24 ok. dwa razy mocniej, uwaga usera: „trafienia wciąż nie mają siły”).</summary>
    public static void Trafienie(float sila, Vector3 kier = default)
    {
        float zostalo = trafienie * Mathf.Exp(-(float)odTrafienia * 7);
        kopniecie = (kopniecie * zostalo + kier * sila) / Mathf.Max(0.01f, zostalo + sila);
        trafienie = Mathf.Min(1.6f, sila + 0.6f * trafienie * Mathf.Exp(-(float)odTrafienia * 9));
        odTrafienia = 0;
    }
    /// <summary>Kopnięcie i kołysanie kadłuba po trafieniu; ciężkie (powyżej ok. 0,5) kołyszą wyraźnie dłużej.</summary>
    static float Kopie(double hz, double gasnie) => trafienie * (float)(Math.Exp(-odTrafienia * gasnie) * Math.Sin(2 * Math.PI * hz * odTrafienia));
    static float Uderza(double hz, double faza = 0) => trafienie * (float)(Math.Exp(-odTrafienia * 9) * Math.Sin(2 * Math.PI * hz * odTrafienia + faza));

    /// <summary>Co klatkę, przed ustawieniem kamery: przelicza poziomy drgań z telemetrii.</summary>
    public static void Krok(float[]? tel, double dt)
    {
        t += dt; odTrafienia += dt;
        if (tel == null || tel.Length < Tel.Ile || tel[Tel.Pauza] > 0.5f) { Silniki = Woda = Trzepot = Turbulencja = Rozruch = szarpniecie = 0; Dno.Nowe = 0; return; }
        float obr = Mathf.Max(tel[Tel.Obr0], tel[Tel.Obr1]);
        float moc = Mathf.Clamp((Mathf.Max(0, tel[Tel.Moc0]) + Mathf.Max(0, tel[Tel.Moc1])) / 3800f, 0, 1);
        Silniki = obr < 150 ? 0 : Mathf.Clamp(0.25f + 0.45f * moc + 0.3f * obr / 2800f, 0, 1);
        float mala(float x) => x < 60 ? 0 : Mathf.Clamp((750 - x) / 400, 0, 1);
        Rozruch = Mathf.Max(mala(tel[Tel.Obr0]), mala(tel[Tel.Obr1]));
        // skok obrotów (zaskok, kaszel przy rozruchu, przerywanie) szarpie gondolą
        float skok(float o, float p) => Mathf.Abs(o - p) / Mathf.Max((float)dt, 1e-3f) * Mathf.Clamp((1300 - o) / 300, 0, 1);   // dodanie gazu nie szarpie
        float sk = Mathf.Max(skok(tel[Tel.Obr0], obrP0), skok(tel[Tel.Obr1], obrP1));
        obrP0 = tel[Tel.Obr0]; obrP1 = tel[Tel.Obr1];
        szarpniecie += (Mathf.Clamp(sk / 700f, 0, 1) - szarpniecie) * Mathf.Min(1, (float)dt * 10);
        RozstrojPrawego = 1.004 + 0.0025 * Szum(t * 0.11, 41);
        // dudnienie: różnica częstotliwości przechodzenia łopat (4 łopaty, reduktor 0,5625); przy różnych obrotach zlewa się w szorstkość
        double hz = (tel[Tel.Obr1] * RozstrojPrawego - tel[Tel.Obr0]) * Mariner.Sim.Silnik.Przekladnia * 4 / 60;
        fazaDudnienia = (fazaDudnienia + Math.Clamp(hz, -6, 6) * dt) % 1.0;
        bool naWodzie = tel[Tel.NaWodzie] > 0.5f;
        float ias = Mathf.Max(0, tel[Tel.Ias]);
        float morze = tel.Length > Tel.Morze ? Mathf.Clamp(tel[Tel.Morze], 0.3f, 3f) : 1f;
        float poWodzie = tel[Tel.PoWodzie];   // nie IAS: na kotwicy w burzy kabina drżała jak przy kołowaniu 28 kt
        // jednostajne szuranie dna po wodzie; pojedyncze uderzenia są osobno (Dno), w chwili, gdy kadłub naprawdę bije o falę
        float cel = naWodzie ? Mathf.Clamp(poWodzie / 60f, 0, 1.2f) * (0.16f + 0.14f * morze) : 0;
        Dno.Krok(dt, tel[Tel.SilaY], naWodzie, poWodzie);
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

    /// <summary>Lekkie klaśnięcia tylko drżą, mocne uderzenia rzucają kabiną: 0,3 zostaje 0,3, 1 daje 1,6, 1,5 daje 3 (zgadnięte).</summary>
    static double Uderzylo => Dno.Wstrzas * (0.7 + 0.9 * Dno.Wstrzas);

    /// <summary>Uderzenie dna: kadłub dzwoni ok. 6 Hz i gaśnie.</summary>
    static float Dzwoni(double hz, double faza = 0) => (float)(Uderzylo * Math.Sin(2 * Math.PI * hz * Dno.OdUderzenia + faza));

    /// <summary>Drżenie kabiny względem oczu, w metrach (układ samolotu). Przesunięcie, nie obrót: tablica i ramy okien drżą,
    /// a horyzont stoi, tak jak widzi to człowiek w trzęsącym się samolocie. 1 mm to przy tablicy ok. 1,7 piksela (1080 linii).</summary>
    public static Vector3 Kabina()
    {
        if (Sila <= 0) return Vector3.Zero;
        float ile = Sila * (Ustawienia.D.KomfortKamery ? 0.35f : 1);
        float obr = Mathf.Max(obrP0, obrP1);
        float dudni = 0.6f + 0.4f * Mathf.Cos((float)(2 * Math.PI * fazaDudnienia));   // dwa silniki raz razem, raz przeciw sobie
        // zakres szorstkiej pracy przy kołowaniu (ok. 1150 obr/min, zgadnięte), powyżej gładziej, z mocą znów mocniej
        float szorstko = Mathf.Exp(-Mathf.Pow((obr - 1150) / 260f, 2));
        float s = obr < 150 ? 0 : (0.0004f * Silniki + 0.0007f * szorstko + 0.0011f * Silniki * Silniki) * dudni;
        float r = Rozruch * 0.0012f + szarpniecie * 0.0045f, u = 0.006f, w = Woda * 0.0012f;
        return ile * new Vector3(
            s * 0.7f * Szum(t * 24, 51) + r * Szum(t * 6.3, 52) + w * Szum(t * 9, 53) + 0.3f * u * Dzwoni(7.4, 1) + 0.008f * Uderza(9.3, 0.6),
            s * Szum(t * 28, 54) + 0.6f * r * Szum(t * 8.1, 55) + w * Szum(t * 11, 56) - u * Dzwoni(5.8) + 0.010f * Uderza(8.1),
            s * 0.4f * Szum(t * 21, 57) + 0.4f * r * Szum(t * 5.2, 58)) + ile * 0.034f * Kopie(5.5, 7) * kopniecie;
    }

    /// <summary>Obrót głowy (pochylenie, odchylenie, przechylenie w radianach) do pomnożenia z bazą kamery z oczu.</summary>
    public static Basis Glowa()
    {
        if (Sila <= 0) return Basis.Identity;
        float ile = Sila * (Ustawienia.D.KomfortKamery ? 0.35f : 1);   // komfort kamery zostawia tylko ślad drgań
        // silniki: drobne brzęczenie (szybki szum ~ 25 Hz), woda: pojedyncze uderzenia ~ 3 Hz, trzepot ~ 8 Hz
        float s = Silniki * 0.0006f, w = Woda * 0.008f, b = Trzepot * 0.007f, tb = Turbulencja * 0.005f;
        float poch = s * Szum(t * 27, 1) + w * Szum(t * 3.1, 2) + b * Szum(t * 8, 3) + tb * Szum(t * 4, 4);
        float odch = s * Szum(t * 23, 5) + 0.3f * w * Szum(t * 2.3, 6) + 0.6f * b * Szum(t * 7, 7) + 0.5f * tb * Szum(t * 3.3, 8);
        float prze = s * Szum(t * 31, 9) + 0.5f * w * Szum(t * 2.7, 10) + 0.5f * b * Szum(t * 9, 11) + tb * Szum(t * 2.5, 12);
        // zimny silnik na małych obrotach kolebie gondolami, a z nimi kabiną; pilot, który się zapiera, trzęsie głową
        prze += Rozruch * 0.0016f * Szum(t * 7, 16); poch += Rozruch * 0.0008f * Szum(t * 6, 17) + Wysilek * 0.0016f * Szum(t * 9, 18);
        poch -= 0.006f * Dzwoni(5.8); prze += 0.0025f * Dzwoni(4.6, 0.7);   // uderzenie dna
        poch += 0.022f * Uderza(8.7); prze += 0.018f * Uderza(7.1, 0.9); odch += 0.011f * Uderza(9.9, 0.4);   // trafienie pociskiem
        float kol = Mathf.Min(1, trafienie) * Kopie(3.1, 3.5); poch += 0.007f * kol; prze -= 0.013f * kol * (kopniecie.X + 0.3f);
        poch *= ile; odch *= ile; prze *= ile;
        return new Basis(Vector3.Up, odch) * new Basis(Vector3.Right, poch) * new Basis(Vector3.Back, prze);
    }

    /// <summary>Drżenie kolumny (X), wolantu (Y) i pedałów (Z) w ułamku pełnego wychylenia: silniki, dno o fale, trzepotanie steru
    /// wysokości przed przeciągnięciem, zaparte ręce. Tylko obraz; powolne szarpanie od porywów liczy fizyka (Samolot.KrokWolantow).</summary>
    public static Vector3 Wolant()
    {
        float m = Mathf.Min(Sila, 1);
        if (m <= 0) return Vector3.Zero;
        float s = Silniki * 0.004f + Rozruch * 0.012f + szarpniecie * 0.02f, w = Woda * 0.05f + (float)Dno.Wstrzas * 0.06f, r = Wysilek * 0.018f;
        return m * new Vector3(s * Szum(t * 19, 21) + w * Szum(t * 5, 22) + Trzepot * 0.12f * Szum(t * 11, 23) + r * Szum(t * 9, 24) + 0.05f * Uderza(8.3),
            s * Szum(t * 21, 25) + w * Szum(t * 4.3, 26) + Trzepot * 0.05f * Szum(t * 9, 27) + r * Szum(t * 8, 28),
            0.6f * w * Szum(t * 3.7, 29) + Trzepot * 0.04f * Szum(t * 8, 30));
    }

    /// <summary>Drżenie wskazówki w stopniach (każda igła z własnym ziarnem): silniki + woda + trzepot.</summary>
    public static float Igla(int ziarno)
    {
        float a = Silniki * 0.35f + Rozruch * 0.6f + szarpniecie * 1.5f + Woda * 1.2f + (float)Dno.Wstrzas * 2.5f + Trzepot * 1.5f + Turbulencja * 0.8f + 5f * trafienie * (float)Math.Exp(-odTrafienia * 6);
        if (a <= 0.001f) return 0;
        return a * (0.7f * Szum(t * 17 + ziarno * 0.37, ziarno) + 0.3f * Szum(t * 41 + ziarno, ziarno + 77));
    }
}
