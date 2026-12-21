// Ustawienia gracza (grafika, mysz, dźwięk): same dane, bez Godota — zapis do prostego pliku klucz=wartość
// (user://ustawienia.cfg), presety jakości dla słabszych komputerów i pilnowanie zakresów.
// Część Godota (zastosowanie w silniku, plik) jest w src/Gra/Ustawienia.cs, okno w src/Gra/MenuUstawien.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Mariner.Ustawienia;

public enum Preset { Niskie, Srednie, Wysokie, Wlasne }

public sealed class UstawieniaDane
{
    public const int Wersja = 1;

    // --- grafika ---
    public Preset Preset = Preset.Wysokie;
    public bool PelnyEkran;
    public int OknoSzer = 1600, OknoWys = 900;
    public double SkalaRenderu = 1.0;      // 0,5…1,0 (poniżej 1 skalowanie FSR)
    public bool Vsync = true;
    public int LimitFps = 0;               // 0 = bez limitu
    public int Cienie = 3;                 // 0 wył., 1 niskie, 2 średnie, 3 wysokie
    public int Wygladzanie = 2;            // 0 wył., 1 FXAA, 2 MSAA 2× + FXAA, 3 MSAA 4× + FXAA
    public int ZasiegKm = 60;              // 15…60
    public int Ocean = 2;                  // gęstość siatki oceanu 0…2
    public bool Poswiata = true;           // glow
    public bool Chmury = true;
    public bool LicznikFps;
    // --- misja (menu główne; obowiązuje u hosta i w locie solo) ---
    public int PoraDnia = 1;               // indeks Pogoda.PoryGodz, −1 losowo
    public int Pogoda = 0;                 // RodzajPogody, −1 losowo
    // --- sterowanie ---
    public double CzuloscMyszy = 1.0;      // mnożnik 0,2…3,0
    public bool OdwrocY;
    public int PoleWidzenia = 58;          // pionowe FOV z oczu, 45…75°
    public int SilaDrgan = 100;            // drgania kabiny w widoku z oczu, 0…150 % (0 = brak)
    public bool KomfortKamery;             // bez przechyłu kamery przy zataczaniu, upadku i lataniu po kadłubie (choroba lokomocyjna)
    public bool BotyNaWolnych = true;      // host: boty obsadzają stanowiska bez graczy (Sim/BotyZalogi.cs)
    public bool TrybNauki = true;          // wiersz TY mówi, czego brakuje, i podświetla następny element; wskaźniki przy stanowiskach
    // --- dźwięk (0…100 %) ---
    public int GlosOgolna = 100, GlosSamolot = 100, GlosEfekty = 100, GlosRadio = 100;

    public static readonly int[] LimityFps = { 0, 30, 45, 60, 75, 90, 120, 144, 165, 240 };
    public static readonly (int W, int H)[] Okna = { (1280, 720), (1366, 768), (1600, 900), (1920, 1080), (2560, 1440) };
    public static readonly string[] NazwyPresetow = { "Niskie (słaby komputer)", "Średnie", "Wysokie", "Własne" };
    public static readonly string[] NazwyCieni = { "Wyłączone", "Niskie", "Średnie", "Wysokie" };
    public static readonly string[] NazwyWygladzania = { "Wyłączone", "FXAA", "MSAA 2× + FXAA", "MSAA 4× + FXAA" };
    public static readonly string[] NazwyOceanu = { "Niska", "Średnia", "Wysoka" };

    public UstawieniaDane Kopia() => (UstawieniaDane)MemberwiseClone();

    /// <summary>Ustawia parametry grafiki z presetu (okno, mysz i dźwięk zostają).</summary>
    public void ZastosujPreset(Preset p)
    {
        Preset = p;
        switch (p)
        {
            case Preset.Niskie:
                SkalaRenderu = 0.7; Cienie = 0; Wygladzanie = 1; ZasiegKm = 20; Ocean = 0; Poswiata = false; Chmury = true; Vsync = true; LimitFps = 60; break;
            case Preset.Srednie:
                SkalaRenderu = 0.85; Cienie = 1; Wygladzanie = 1; ZasiegKm = 35; Ocean = 1; Poswiata = true; Chmury = true; Vsync = true; LimitFps = 0; break;
            case Preset.Wysokie:
                SkalaRenderu = 1.0; Cienie = 3; Wygladzanie = 2; ZasiegKm = 60; Ocean = 2; Poswiata = true; Chmury = true; Vsync = true; LimitFps = 0; break;
        }
    }

    /// <summary>Który preset odpowiada obecnej grafice (inaczej Własne).</summary>
    public Preset RozpoznajPreset()
    {
        foreach (var p in new[] { Preset.Niskie, Preset.Srednie, Preset.Wysokie })
        {
            var k = Kopia(); k.ZastosujPreset(p);
            if (Math.Abs(k.SkalaRenderu - SkalaRenderu) < 0.01 && k.Cienie == Cienie && k.Wygladzanie == Wygladzanie && k.ZasiegKm == ZasiegKm
                && k.Ocean == Ocean && k.Poswiata == Poswiata && k.Chmury == Chmury && k.Vsync == Vsync && k.LimitFps == LimitFps) return p;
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
        CzuloscMyszy = Math.Clamp(CzuloscMyszy, 0.2, 3.0);
        PoleWidzenia = Math.Clamp(PoleWidzenia, 45, 75);
        SilaDrgan = Math.Clamp(SilaDrgan, 0, 150);
        GlosOgolna = Math.Clamp(GlosOgolna, 0, 100); GlosSamolot = Math.Clamp(GlosSamolot, 0, 100);
        GlosEfekty = Math.Clamp(GlosEfekty, 0, 100); GlosRadio = Math.Clamp(GlosRadio, 0, 100);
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
        W("skala_renderu", F(SkalaRenderu)); W("vsync", B(Vsync)); W("limit_fps", LimitFps.ToString(CultureInfo.InvariantCulture));
        W("cienie", Cienie.ToString(CultureInfo.InvariantCulture)); W("wygladzanie", Wygladzanie.ToString(CultureInfo.InvariantCulture));
        W("zasieg_km", ZasiegKm.ToString(CultureInfo.InvariantCulture)); W("ocean", Ocean.ToString(CultureInfo.InvariantCulture));
        W("poswiata", B(Poswiata)); W("chmury", B(Chmury)); W("licznik_fps", B(LicznikFps));
        W("czulosc_myszy", F(CzuloscMyszy)); W("odwroc_y", B(OdwrocY)); W("pole_widzenia", PoleWidzenia.ToString(CultureInfo.InvariantCulture));
        W("sila_drgan", SilaDrgan.ToString(CultureInfo.InvariantCulture));
        W("tryb_nauki", B(TrybNauki));
        W("boty", B(BotyNaWolnych));
        W("komfort_kamery", B(KomfortKamery));
        W("pora_dnia", PoraDnia.ToString(CultureInfo.InvariantCulture)); W("pogoda", Pogoda.ToString(CultureInfo.InvariantCulture));
        W("glos_ogolna", GlosOgolna.ToString(CultureInfo.InvariantCulture)); W("glos_samolot", GlosSamolot.ToString(CultureInfo.InvariantCulture));
        W("glos_efekty", GlosEfekty.ToString(CultureInfo.InvariantCulture)); W("glos_radio", GlosRadio.ToString(CultureInfo.InvariantCulture));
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
        if (m.TryGetValue("preset", out var p)) u.Preset = p switch { "niskie" => Preset.Niskie, "srednie" => Preset.Srednie, "wysokie" => Preset.Wysokie, _ => Preset.Wlasne };
        u.PelnyEkran = Bo("pelny_ekran", u.PelnyEkran);
        if (m.TryGetValue("okno", out var o))
        {
            var c = o.Split('x', 'X', '×');
            if (c.Length == 2 && int.TryParse(c[0], out var ws) && int.TryParse(c[1], out var wh)) { u.OknoSzer = ws; u.OknoWys = wh; }
        }
        u.SkalaRenderu = D("skala_renderu", u.SkalaRenderu); u.Vsync = Bo("vsync", u.Vsync); u.LimitFps = I("limit_fps", u.LimitFps);
        u.Cienie = I("cienie", u.Cienie); u.Wygladzanie = I("wygladzanie", u.Wygladzanie);
        u.ZasiegKm = I("zasieg_km", u.ZasiegKm); u.Ocean = I("ocean", u.Ocean);
        u.Poswiata = Bo("poswiata", u.Poswiata); u.Chmury = Bo("chmury", u.Chmury); u.LicznikFps = Bo("licznik_fps", u.LicznikFps);
        u.CzuloscMyszy = D("czulosc_myszy", u.CzuloscMyszy); u.OdwrocY = Bo("odwroc_y", u.OdwrocY); u.PoleWidzenia = I("pole_widzenia", u.PoleWidzenia);
        u.SilaDrgan = I("sila_drgan", u.SilaDrgan);
        u.TrybNauki = Bo("tryb_nauki", u.TrybNauki);
        u.BotyNaWolnych = Bo("boty", u.BotyNaWolnych);
        u.KomfortKamery = Bo("komfort_kamery", u.KomfortKamery);
        u.PoraDnia = I("pora_dnia", u.PoraDnia); u.Pogoda = I("pogoda", u.Pogoda);
        u.GlosOgolna = I("glos_ogolna", u.GlosOgolna); u.GlosSamolot = I("glos_samolot", u.GlosSamolot);
        u.GlosEfekty = I("glos_efekty", u.GlosEfekty); u.GlosRadio = I("glos_radio", u.GlosRadio);
        u.Popraw();
        return u;
    }
}
