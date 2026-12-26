// Ustawienia gracza (grafika, mysz, dźwięk): same dane, bez Godota — zapis do prostego pliku klucz=wartość
// (user://ustawienia.cfg), presety jakości dla słabszych komputerów i pilnowanie zakresów.
// Część Godota (zastosowanie w silniku, plik) jest w src/Gra/Ustawienia.cs, okno w src/Gra/MenuUstawien.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Mariner.Ustawienia;

public enum Preset { Niskie, Srednie, Wysokie, BardzoWysokie, Wlasne }

public sealed class UstawieniaDane
{
    public const int Wersja = 3;   // 2 (2026-12-21): jakość chmur 0…4, SSAO, FFT oceanu, cząstki, FSR 1/2, licznik 0…2

    // --- grafika ---
    public Preset Preset = Preset.Wysokie;
    public bool PelnyEkran;
    public int OknoSzer = 1600, OknoWys = 900;
    public double SkalaRenderu = 1.0;      // 0,5…1,0 (poniżej 1 skalowanie FSR)
    public int Skalowanie = 0;             // 0 FSR 1.0 (tanie, tylko przy < 100 %), 1 FSR 2.2 (ostrzejsze, z wygładzaniem czasowym; działa też przy 100 %)
    public bool Vsync = true;
    public int LimitFps = 0;               // 0 = bez limitu
    public int Cienie = 3;                 // 0 wył., 1 niskie, 2 średnie, 3 wysokie
    public int Wygladzanie = 2;            // 0 wył., 1 FXAA, 2 MSAA 2× + FXAA, 3 MSAA 4× + FXAA
    public int ZasiegKm = 60;              // 15…60
    public int Ocean = 2;                  // gęstość siatki oceanu 0…2
    public bool OceanFft = true;           // drobne fale 6 cm…3 m z FFT na GPU (Gra/OceanFft.cs); wył. = szum w shaderze
    public int JakoscChmur = 3;            // 0 wył., 1…4 = 24/32/44/64 kroki promienia w chmurach objętościowych
    public int Ssao = 1;                   // 0 wył., 1 niskie (pół rozdzielczości), 2 wysokie (pełna rozdzielczość)
    public int Czastki = 2;                // 0 mało (35 %), 1 średnio (65 %), 2 wszystkie (dym, bryzgi, ogień, odłamki)
    public bool Poswiata = true;           // glow
    public int LicznikFps;                 // 0 wył., 1 klatki/s, 2 szczegółowy (czas klatki, CPU/GPU, 1 % najgorszych, wywołania rysowania)
    public bool Chmury => JakoscChmur > 0;
    // --- misja (menu główne; obowiązuje u hosta i w locie solo) ---
    public bool StartWBazie = true;        // misja od odprawy na lądzie (Gra/GraBaza.cs); false = od razu w samolocie
    public int PoraDnia = 1;               // indeks Pogoda.PoryGodz, −1 losowo
    public int Pogoda = 0;                 // RodzajPogody, −1 losowo
    // --- sterowanie ---
    public double CzuloscMyszy = 1.0;      // mnożnik 0,2…3,0
    public bool OdwrocY;
    public double CzuloscDrazka = 1.0;     // drążek myszą (Sim/DrazekMyszy.cs), mnożnik 0,2…3,0
    public double PowrotDrazka = 0.6;      // drążek myszą: po tylu s bez ruchu myszy wraca na środek, 0…3 (0 = nie wraca)
    public bool OdwrocDrazek;              // drążek myszą: mysz do siebie = nos w dół
    public int PoleWidzenia = 66;          // pionowe FOV z oczu, 45…75°
    public int SilaDrgan = 100;            // drgania kabiny w widoku z oczu, 0…150 % (0 = brak)
    public bool Napisy = true;             // napisy meldunków (radio, interkom, ATA) na dole ekranu
    public int RozmiarNapisow = 1;         // 0 małe, 1 średnie, 2 duże
    public bool KomfortKamery;             // bez ruchu głowy od przeciążeń i bez przechyłu przy zataczaniu, upadku i lataniu; drgania 35 % (choroba lokomocyjna)
    public bool ObjawyStresu = true;       // serce, oddech i drżenie rąk gracza w niebezpieczeństwie (Gra/Emocje.cs)
    public bool BotyNaWolnych = true;      // host: boty obsadzają stanowiska bez graczy (Sim/BotyZalogi.cs)
    public bool TrybNauki = true;          // wiersz TY mówi, czego brakuje, i podświetla następny element; wskaźniki przy stanowiskach
    public bool IkonyAlarmow = true;       // ikony alarmów w prawym górnym rogu
    public bool Kontrolki = true;          // mrugające kontrolki przy wskaźnikach (ułatwienie, nie sprzęt PBM-3D)
    // --- dźwięk (0…100 %) ---
    public bool Interkom = true;           // rozmowa głosowa przez interkom (mikrofon i głosy innych graczy)
    public int GlosInterkomu = 100;        // głośność głosów innych graczy, 0…150 %
    public int CzuloscMikrofonu = 100;     // wzmocnienie mikrofonu, 25…400 %
    public int GlosOgolna = 100, GlosSamolot = 100, GlosEfekty = 100, GlosRadio = 100, GlosMuzyka = 60;

    public static readonly int[] LimityFps = { 0, 30, 45, 60, 75, 90, 120, 144, 165, 240 };
    public static readonly (int W, int H)[] Okna = { (1280, 720), (1366, 768), (1600, 900), (1920, 1080), (2560, 1440) };
    public static readonly string[] NazwyPresetow = { "Niskie (słaby komputer)", "Średnie", "Wysokie", "Bardzo wysokie", "Własne" };
    public static readonly string[] NazwyCieni = { "Wyłączone", "Niskie", "Średnie", "Wysokie" };
    public static readonly string[] NazwySkalowania = { "FSR 1.0 (szybsze)", "FSR 2.2 (ostrzejsze, wygładza)" };
    public static readonly string[] NazwyChmur = { "Wyłączone", "Niskie", "Średnie", "Wysokie", "Bardzo wysokie" };
    public static readonly int[] KrokiChmur = { 0, 24, 32, 44, 64 };
    public static readonly string[] NazwySsao = { "Wyłączone", "Niskie", "Wysokie" };
    public static readonly string[] NazwyCzastek = { "Mało", "Średnio", "Wszystkie" };
    public static readonly float[] UdzialCzastek = { 0.35f, 0.65f, 1.0f };
    public static readonly string[] NazwyLicznika = { "Wyłączony", "Klatki/s", "Szczegółowy (ms, CPU/GPU)" };
    public static readonly string[] NazwyWygladzania = { "Wyłączone", "FXAA", "MSAA 2× + FXAA", "MSAA 4× + FXAA" };
    public static readonly string[] NazwyOceanu = { "Niska", "Średnia", "Wysoka" };

    public UstawieniaDane Kopia() => (UstawieniaDane)MemberwiseClone();

    /// <summary>Ustawia parametry grafiki z presetu (okno, mysz i dźwięk zostają).</summary>
    public void ZastosujPreset(Preset p)
    {
        Preset = p;
        switch (p)
        {
            // Niskie/Średnie/Wysokie = te same wartości co przed 2026-12-21 (chmury i SSAO były wtedy wiązane z oceanem i cieniami)
            case Preset.Niskie:
                SkalaRenderu = 0.7; Cienie = 0; Wygladzanie = 1; ZasiegKm = 20; Ocean = 0; Poswiata = false; Vsync = true; LimitFps = 60;
                OceanFft = false; JakoscChmur = 1; Ssao = 0; Czastki = 0; break;
            case Preset.Srednie:
                SkalaRenderu = 0.85; Cienie = 1; Wygladzanie = 1; ZasiegKm = 35; Ocean = 1; Poswiata = true; Vsync = true; LimitFps = 0;
                OceanFft = true; JakoscChmur = 2; Ssao = 0; Czastki = 1; break;
            case Preset.Wysokie:
                SkalaRenderu = 1.0; Cienie = 3; Wygladzanie = 2; ZasiegKm = 60; Ocean = 2; Poswiata = true; Vsync = true; LimitFps = 0;
                OceanFft = true; JakoscChmur = 3; Ssao = 1; Czastki = 2; break;
            case Preset.BardzoWysokie:   // dla mocnych kart (ok. RTX 3070 / RX 6800 i wyżej — ocena, niezmierzone)
                SkalaRenderu = 1.0; Cienie = 3; Wygladzanie = 3; ZasiegKm = 60; Ocean = 2; Poswiata = true; Vsync = true; LimitFps = 0;
                OceanFft = true; JakoscChmur = 4; Ssao = 2; Czastki = 2; break;
        }
    }

    /// <summary>Który preset odpowiada obecnej grafice (inaczej Własne).</summary>
    public Preset RozpoznajPreset()
    {
        foreach (var p in new[] { Preset.Niskie, Preset.Srednie, Preset.Wysokie, Preset.BardzoWysokie })
        {
            var k = Kopia(); k.ZastosujPreset(p);
            if (Math.Abs(k.SkalaRenderu - SkalaRenderu) < 0.01 && k.Cienie == Cienie && k.Wygladzanie == Wygladzanie && k.ZasiegKm == ZasiegKm
                && k.Ocean == Ocean && k.Poswiata == Poswiata && k.Vsync == Vsync && k.LimitFps == LimitFps
                && k.OceanFft == OceanFft && k.JakoscChmur == JakoscChmur && k.Ssao == Ssao && k.Czastki == Czastki) return p;
        }
        return Preset.Wlasne;
    }

    public void Popraw()
    {
        OknoSzer = Math.Clamp(OknoSzer, 640, 7680); OknoWys = Math.Clamp(OknoWys, 360, 4320);
        SkalaRenderu = Math.Clamp(Math.Round(SkalaRenderu / 0.05) * 0.05, 0.5, 1.0);
        LimitFps = LimitFps <= 0 ? 0 : Math.Clamp(LimitFps, 20, 360);
        Cienie = Math.Clamp(Cienie, 0, 3); Wygladzanie = Math.Clamp(Wygladzanie, 0, 3);
        ZasiegKm = Math.Clamp(ZasiegKm, 15, 60); Ocean = Math.Clamp(Ocean, 0, 2);
        Skalowanie = Math.Clamp(Skalowanie, 0, 1); JakoscChmur = Math.Clamp(JakoscChmur, 0, 4); Ssao = Math.Clamp(Ssao, 0, 2);
        Czastki = Math.Clamp(Czastki, 0, 2); LicznikFps = Math.Clamp(LicznikFps, 0, 2);
        CzuloscMyszy = Math.Clamp(CzuloscMyszy, 0.2, 3.0);
        CzuloscDrazka = Math.Clamp(CzuloscDrazka, 0.2, 3.0); PowrotDrazka = Math.Clamp(PowrotDrazka, 0, 3);
        PoleWidzenia = Math.Clamp(PoleWidzenia, 45, 75);
        SilaDrgan = Math.Clamp(SilaDrgan, 0, 150); RozmiarNapisow = Math.Clamp(RozmiarNapisow, 0, 2);
        GlosOgolna = Math.Clamp(GlosOgolna, 0, 100); GlosSamolot = Math.Clamp(GlosSamolot, 0, 100);
        GlosInterkomu = Math.Clamp(GlosInterkomu, 0, 150); CzuloscMikrofonu = Math.Clamp(CzuloscMikrofonu, 25, 400);
        GlosEfekty = Math.Clamp(GlosEfekty, 0, 100); GlosRadio = Math.Clamp(GlosRadio, 0, 100); GlosMuzyka = Math.Clamp(GlosMuzyka, 0, 100);
        if (Preset != Preset.Wlasne && RozpoznajPreset() != Preset) Preset = Preset.Wlasne;
    }

    /// <summary>Głośność 0…100 % → decybele dla szyny dźwięku (0 % = wyciszenie).</summary>
    public static float Db(int proc) => proc <= 0 ? -80f : (float)(20 * Math.Log10(proc / 100.0));

    static string B(bool b) => b ? "1" : "0";
    static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    public string Zapisz()
    {
        var s = new StringBuilder();
        s.AppendLine("# Mariner PBM-3D — ustawienia gracza (zapisywane z menu Ustawienia)");
        void W(string k, string v) => s.Append(k).Append('=').Append(v).Append('\n');
        W("wersja", Wersja.ToString(CultureInfo.InvariantCulture));
        W("preset", Preset.ToString().ToLowerInvariant());
        W("pelny_ekran", B(PelnyEkran)); W("okno", $"{OknoSzer}x{OknoWys}");
        W("skala_renderu", F(SkalaRenderu)); W("skalowanie", Skalowanie == 1 ? "fsr2" : "fsr1"); W("vsync", B(Vsync)); W("limit_fps", LimitFps.ToString(CultureInfo.InvariantCulture));
        W("cienie", Cienie.ToString(CultureInfo.InvariantCulture)); W("wygladzanie", Wygladzanie.ToString(CultureInfo.InvariantCulture));
        W("zasieg_km", ZasiegKm.ToString(CultureInfo.InvariantCulture)); W("ocean", Ocean.ToString(CultureInfo.InvariantCulture));
        W("ocean_fft", B(OceanFft)); W("jakosc_chmur", JakoscChmur.ToString(CultureInfo.InvariantCulture));
        W("ssao", Ssao.ToString(CultureInfo.InvariantCulture)); W("czastki", Czastki.ToString(CultureInfo.InvariantCulture));
        W("poswiata", B(Poswiata)); W("licznik_fps", LicznikFps.ToString(CultureInfo.InvariantCulture));
        W("czulosc_myszy", F(CzuloscMyszy)); W("odwroc_y", B(OdwrocY)); W("pole_widzenia", PoleWidzenia.ToString(CultureInfo.InvariantCulture));
        W("czulosc_drazka", F(CzuloscDrazka)); W("odwroc_drazek", B(OdwrocDrazek)); W("powrot_drazka", F(PowrotDrazka));
        W("sila_drgan", SilaDrgan.ToString(CultureInfo.InvariantCulture));
        W("tryb_nauki", B(TrybNauki));
        W("boty", B(BotyNaWolnych)); W("objawy_stresu", B(ObjawyStresu)); W("ikony_alarmow", B(IkonyAlarmow)); W("kontrolki", B(Kontrolki));
        W("komfort_kamery", B(KomfortKamery)); W("napisy", B(Napisy)); W("rozmiar_napisow", RozmiarNapisow.ToString(CultureInfo.InvariantCulture));
        W("start_w_bazie", StartWBazie ? "1" : "0"); W("pora_dnia", PoraDnia.ToString(CultureInfo.InvariantCulture)); W("pogoda", Pogoda.ToString(CultureInfo.InvariantCulture));
        W("glos_ogolna", GlosOgolna.ToString(CultureInfo.InvariantCulture)); W("glos_samolot", GlosSamolot.ToString(CultureInfo.InvariantCulture));
        W("glos_efekty", GlosEfekty.ToString(CultureInfo.InvariantCulture)); W("glos_radio", GlosRadio.ToString(CultureInfo.InvariantCulture)); W("glos_muzyka", GlosMuzyka.ToString(CultureInfo.InvariantCulture));
        W("interkom", B(Interkom)); W("glos_interkomu", GlosInterkomu.ToString(CultureInfo.InvariantCulture)); W("czulosc_mikrofonu", CzuloscMikrofonu.ToString(CultureInfo.InvariantCulture));
        return s.ToString();
    }

    /// <summary>Wczytuje z tekstu; nieznane klucze i złe wartości pomija (zostają domyślne).</summary>
    public static UstawieniaDane Wczytaj(string? tekst)
    {
        var u = new UstawieniaDane();
        if (string.IsNullOrWhiteSpace(tekst)) return u;
        var m = new Dictionary<string, string>();
        foreach (var w in tekst.Split('\n'))
        {
            var l = w.Trim();
            if (l.Length == 0 || l[0] == '#') continue;
            int r = l.IndexOf('=');
            if (r > 0) m[l[..r].Trim().ToLowerInvariant()] = l[(r + 1)..].Trim();
        }
        bool Bo(string k, bool d) => m.TryGetValue(k, out var v) ? v is "1" or "true" or "tak" : d;
        int I(string k, int d) => m.TryGetValue(k, out var v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var x) ? x : d;
        double D(string k, double d) => m.TryGetValue(k, out var v) && double.TryParse(v.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && double.IsFinite(x) ? x : d;
        if (m.TryGetValue("preset", out var p)) u.Preset = p switch { "niskie" => Preset.Niskie, "srednie" => Preset.Srednie, "wysokie" => Preset.Wysokie, "bardzowysokie" => Preset.BardzoWysokie, _ => Preset.Wlasne };
        u.PelnyEkran = Bo("pelny_ekran", u.PelnyEkran);
        if (m.TryGetValue("okno", out var o))
        {
            var c = o.Split('x', 'X', '×');
            if (c.Length == 2 && int.TryParse(c[0], out var ws) && int.TryParse(c[1], out var wh)) { u.OknoSzer = ws; u.OknoWys = wh; }
        }
        u.SkalaRenderu = D("skala_renderu", u.SkalaRenderu); u.Vsync = Bo("vsync", u.Vsync); u.LimitFps = I("limit_fps", u.LimitFps);
        u.Cienie = I("cienie", u.Cienie); u.Wygladzanie = I("wygladzanie", u.Wygladzanie);
        u.ZasiegKm = I("zasieg_km", u.ZasiegKm); u.Ocean = I("ocean", u.Ocean);
        u.Skalowanie = m.TryGetValue("skalowanie", out var sk) && sk is "fsr2" or "2" ? 1 : 0;
        u.Poswiata = Bo("poswiata", u.Poswiata);
        u.LicznikFps = m.TryGetValue("licznik_fps", out var lf) && lf is "true" or "tak" ? 1 : I("licznik_fps", u.LicznikFps);
        u.OceanFft = Bo("ocean_fft", u.OceanFft); u.Czastki = I("czastki", u.Czastki);
        // plik w wersji 1: chmury wł./wył., kroki chmur szły za oceanem, SSAO za cieniami (≥ średnie) — odtworzyć ten sam wygląd
        u.JakoscChmur = m.ContainsKey("jakosc_chmur") ? I("jakosc_chmur", u.JakoscChmur) : Bo("chmury", true) ? Math.Clamp(u.Ocean, 0, 2) + 1 : 0;
        u.Ssao = m.ContainsKey("ssao") ? I("ssao", u.Ssao) : m.ContainsKey("cienie") ? (u.Cienie >= 2 ? 1 : 0) : u.Ssao;
        u.CzuloscMyszy = D("czulosc_myszy", u.CzuloscMyszy); u.OdwrocY = Bo("odwroc_y", u.OdwrocY); u.PoleWidzenia = I("pole_widzenia", u.PoleWidzenia);
        u.CzuloscDrazka = D("czulosc_drazka", u.CzuloscDrazka); u.OdwrocDrazek = Bo("odwroc_drazek", u.OdwrocDrazek); u.PowrotDrazka = D("powrot_drazka", u.PowrotDrazka);
        u.SilaDrgan = I("sila_drgan", u.SilaDrgan);
        u.TrybNauki = Bo("tryb_nauki", u.TrybNauki);
        u.ObjawyStresu = Bo("objawy_stresu", u.ObjawyStresu);
        u.BotyNaWolnych = Bo("boty", u.BotyNaWolnych);
        u.IkonyAlarmow = Bo("ikony_alarmow", u.IkonyAlarmow); u.Kontrolki = Bo("kontrolki", u.Kontrolki);
        u.KomfortKamery = Bo("komfort_kamery", u.KomfortKamery); u.Napisy = Bo("napisy", u.Napisy); u.RozmiarNapisow = I("rozmiar_napisow", u.RozmiarNapisow);
        u.StartWBazie = I("start_w_bazie", 1) != 0;
        u.PoraDnia = I("pora_dnia", u.PoraDnia); u.Pogoda = I("pogoda", u.Pogoda);
        u.GlosOgolna = I("glos_ogolna", u.GlosOgolna); u.GlosSamolot = I("glos_samolot", u.GlosSamolot);
        u.GlosEfekty = I("glos_efekty", u.GlosEfekty); u.GlosRadio = I("glos_radio", u.GlosRadio); u.GlosMuzyka = I("glos_muzyka", u.GlosMuzyka);
        u.Interkom = Bo("interkom", u.Interkom); u.GlosInterkomu = I("glos_interkomu", u.GlosInterkomu); u.CzuloscMikrofonu = I("czulosc_mikrofonu", u.CzuloscMikrofonu);
        // stary plik (wersja 1) z presetem: pola, których wtedy nie było (FFT, cząstki), wg tego presetu — reszta zostaje z pliku
        if (I("wersja", 1) < 2 && u.Preset != Preset.Wlasne && m.ContainsKey("preset"))
        {
            var k = new UstawieniaDane(); k.ZastosujPreset(u.Preset);
            if (!m.ContainsKey("ocean_fft")) u.OceanFft = k.OceanFft;
            if (!m.ContainsKey("czastki")) u.Czastki = k.Czastki;
        }
        // do wersji 2 domyślne pole widzenia było 58° i trafiało do każdego pliku: kto go nie ruszał, dostaje nowe
        if (I("wersja", 1) < 3 && u.PoleWidzenia == 58) u.PoleWidzenia = new UstawieniaDane().PoleWidzenia;
        u.Popraw();
        return u;
    }
}
