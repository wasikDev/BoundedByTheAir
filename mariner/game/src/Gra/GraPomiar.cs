// Test wydajności (Ustawienia → Grafika → „Uruchom test” z menu głównego albo flaga --pomiar; --pomiar_wyjdz zamyka grę po teście).
// Lot solo na 1500 ft w stałej pogodzie (zachmurzenie, ziarno 4242, 15:00), autopilot trzyma kurs; kamera sama przechodzi
// przez odcinki: kabina na wprost, rozglądanie w kabinie, orbita wokół samolotu z zewnątrz, widok spod samolotu na niebo i chmury.
// Na czas testu V-Sync i limit klatek wyłączone; po teście wracają ustawienia gracza, lot trwa dalej.
// Raport: PomiarWydajnosci.Zapisz (user://wydajnosc/), wynik też na ekranie (LicznikWydajnosci). Esc przerywa (raport „przerwany”).
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;
using Mariner.Ustawienia;

namespace Mariner.Gra;

public partial class Gra
{
    const int ZiarnoPomiaru = 4242;
    const string ScenaPomiaru = "zachmurzenie (ziarno 4242), 15:00, 1500 ft, autopilot";
    // odcinki: nazwa, czas [s]; pierwszy to rozgrzewka (kompilacja shaderów, FFT, wczytanie), bez zapisu
    static readonly (string Nazwa, double Czas)[] OdcinkiPomiaru =
    {
        ("rozgrzewka", 6), ("Kabina — na wprost", 15), ("Kabina — rozglądanie", 12), ("Zewnątrz — orbita", 15), ("Zewnątrz — spod, niebo", 12),
    };

    LicznikWydajnosci licznikWyd = null!;
    bool pomiarTrwa, pomiarWyjdz;
    int pomiarOdc;
    double pomiarT, pomiarWynikDo;
    ulong pomiarUs;
    int pomiarKlatek0;
    float pomiarYaw0;
    readonly List<OdcinekPomiaru> pomiarDane = new();

    /// <summary>Z _Ready: licznikWyd na ekranie i obsługa prośby z menu ustawień.</summary>
    void PrzygotujPomiar()
    {
        licznikWyd = new LicznikWydajnosci { Name = "LicznikWydajnosci", Ukryj = () => hud.Czysty };
        AddChild(licznikWyd);
        PomiarWydajnosci.Prosba += StartPomiaru;
        TreeExiting += () => PomiarWydajnosci.Prosba -= StartPomiaru;
    }

    /// <summary>Lot solo do testu: w powietrzu, stała pogoda i pora, fotel pilota, autopilot.</summary>
    void StartPomiaru()
    {
        if (gra || pomiarTrwa) return;
        startZimny = false;
        sim.UstawWPowietrzu(new W3(0, 1500 * Jedn.Ft, 0), Sim.Pogoda.WiatrZ * Jedn.Deg, 140);
        prevPoz = sim.Poz; prevQ = sim.Q;
        sys.Gotowy(sim, true);
        pogodaStart = 1; ziarnoPogody = ZiarnoPomiaru; poraGodz = 15;
        startFotel = true; startStanowisko = "";
        kameraZewn = false; widok3 = false;
        Rozpocznij(0, "");
        if (!gra) return;
        // autopilot Sperry A-3 (Systemy.cs: AP + sprzęgło + bezpiecznik + odblokowane żyroskopy + zawory serwa): lot prosto
        foreach (var (id, v) in new[] { ("AP", 1f), ("AP_BLOKADA", 1f), ("BEZP12_6", 1f), ("AP_KLATKA_K", 1f), ("AP_KLATKA_H", 1f), ("AP_ZAWOR_1", 1.5f), ("AP_ZAWOR_2", 1.5f), ("AP_ZAWOR_3", 1.5f) })
            if (Kabina.Jest(id)) sys.K.Ustaw(Kabina.I(id), v);
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        pomiarDane.Clear();
        pomiarOdc = 0; pomiarT = 0; pomiarTrwa = true; pomiarWynikDo = 0; pomiarUs = 0; pomiarKlatek0 = 0;
        GD.Print("POMIAR start");
    }

    /// <summary>Co klatkę w trakcie gry, przed ustawieniem kamery: prowadzi kamerę po odcinkach i zbiera czasy klatek.</summary>
    void KrokPomiaru(double delta)
    {
        if (!pomiarTrwa)
        {
            if (pomiarWynikDo > 0 && czasGry > pomiarWynikDo) { licznikWyd.Test = ""; pomiarWynikDo = 0; }
            return;
        }
        if (Input.IsActionJustPressed("menu")) { KoniecPomiaru(true); return; }
        // czas klatki z zegara ściennego: delta Godota jest przycinana przy wolnych klatkach (limit kroków fizyki na klatkę)
        ulong teraz = Time.GetTicksUsec();
        double msKlatki = pomiarUs > 0 ? (teraz - pomiarUs) / 1000.0 : delta * 1000;
        pomiarUs = teraz;
        var (nazwa, czas) = OdcinkiPomiaru[pomiarOdc];
        if (pomiarOdc > 0)
        {
            var vr = GetViewport().GetViewportRid();
            pomiarDane[^1].Dodaj(msKlatki, RenderingServer.ViewportGetMeasuredRenderTimeGpu(vr), RenderingServer.ViewportGetMeasuredRenderTimeCpu(vr),
                PomiarWydajnosci.Info(RenderingServer.RenderingInfo.TotalDrawCallsInFrame), PomiarWydajnosci.Info(RenderingServer.RenderingInfo.TotalPrimitivesInFrame));
        }
        float t = (float)pomiarT;
        switch (pomiarOdc)
        {
            case 0:   // rozgrzewka: najpierw z zewnątrz, potem kabina — shadery obu widoków skompilowane przed pomiarem
                kameraZewn = pomiarKlatek0 < 60; widok3 = false;
                orbitaOdl = 45; orbitaPitch = -0.12f; orbitaYaw = 2.6f;
                pomiarKlatek0++;
                break;
            case 1:   // kabina, na wprost (fotel zajęty w rozgrzewce)
                kameraZewn = false; widok3 = false;
                if (pomiarT == 0 && pomiarOdc == 1) pomiarYaw0 = ja.Yaw;
                if (pomiarOdc == 1) { ja.Yaw = pomiarYaw0; ja.Pitch = -0.08f; }
                break;
            case 2:   // rozglądanie: wolne wahadło w lewo/prawo z lekkim spojrzeniem w górę
                kameraZewn = false; widok3 = false;
                ja.Yaw = pomiarYaw0 + 1.3f * Mathf.Sin(t * 0.55f); ja.Pitch = 0.12f * Mathf.Sin(t * 0.9f);
                break;
            case 3:   // orbita 45 m wokół samolotu
                kameraZewn = true; widok3 = false;
                orbitaOdl = 45; orbitaPitch = -0.12f; orbitaYaw = 2.6f + t * 0.42f;
                break;
            case 4:   // spod samolotu: samolot na tle nieba i chmur
                kameraZewn = true; widok3 = false;
                orbitaOdl = 160; orbitaPitch = 0.45f; orbitaYaw = 1.2f + t * 0.15f;
                break;
        }
        licznikWyd.Test = pomiarOdc == 0 ? $"TEST WYDAJNOŚCI — przygotowanie ({Math.Max(0, czas - pomiarT):F0} s) · Esc przerywa"
            : $"TEST WYDAJNOŚCI — {nazwa} ({pomiarOdc}/{OdcinkiPomiaru.Length - 1}, {czas - pomiarT:F0} s) · Esc przerywa";
        pomiarT += msKlatki / 1000;
        if (pomiarT < czas || pomiarOdc == 0 && pomiarKlatek0 < 120) return;   // rozgrzewka: co najmniej 6 s i 120 klatek
        pomiarT = 0;
        pomiarOdc++;
        if (pomiarOdc >= OdcinkiPomiaru.Length) { KoniecPomiaru(false); return; }
        pomiarDane.Add(new OdcinekPomiaru(OdcinkiPomiaru[pomiarOdc].Nazwa));
        GD.Print($"POMIAR odcinek {OdcinkiPomiaru[pomiarOdc].Nazwa}");
    }

    void KoniecPomiaru(bool przerwany)
    {
        pomiarTrwa = false;
        var vp = GetViewport();
        var nagl = PomiarWydajnosci.Naglowek(vp, ScenaPomiaru);
        var d = Ustawienia.D;
        string raport = Statystyka.Raport(nagl, pomiarDane, d.Zapisz(), przerwany);
        var okno = vp.GetVisibleRect().Size;
        var ster = OS.GetVideoAdapterDriverInfo();
        string csv = Statystyka.WierszCsv(Time.GetDatetimeStringFromSystem(false, true), RenderingServer.GetVideoAdapterName(), ster.Length > 1 ? ster[1] : "",
            UstawieniaDane.NazwyPresetow[(int)d.Preset], $"{okno.X}x{okno.Y}", d.SkalaRenderu, pomiarDane, przerwany);
        string plik = PomiarWydajnosci.Zapisz(raport, csv);
        GD.Print(raport);
        GD.Print($"POMIAR zapisany {plik}");

        var razem = new OdcinekPomiaru("RAZEM");
        foreach (var o in pomiarDane) for (int i = 0; i < o.Klatek; i++) razem.Dodaj(o.KlatkaMs[i], o.GpuMs[i], o.CpuMs[i], 0, 0);
        licznikWyd.Test = razem.Klatek == 0 ? "Test wydajności przerwany przed pomiarem."
            : $"TEST WYDAJNOŚCI{(przerwany ? " (przerwany)" : "")}: średnio {razem.SredniFps:F0} kl./s, 1% low {razem.NajgorszyProcFps(1):F0} kl./s, GPU {razem.SrGpu:F1} ms\n"
              + Statystyka.Ocena(razem.SredniFps, razem.NajgorszyProcFps(1)) + "\n"
              + (plik != "" ? "Raport: " + plik : "Raportu nie udało się zapisać (szczegóły w konsoli).");
        pomiarWynikDo = czasGry + 40;
        Ustawienia.Zastosuj(this);   // V-Sync i limit klatek gracza z powrotem
        if (pomiarWyjdz) GetTree().Quit();
    }
}
