// Testy ustawień gracza (src/Ustawienia/UstawieniaDane.cs): dotnet run -c Release -- ustawienia
using System;
using Mariner.Ustawienia;

static class UstawieniaTest
{
    public static int Bledy;
    static void S(string co, bool ok)
    {
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}");
    }

    public static void Uruchom()
    {
        var d = new UstawieniaDane();
        S("domyślnie preset Wysokie = obecny wygląd gry", d.RozpoznajPreset() == Preset.Wysokie && d.Preset == Preset.Wysokie);
        var n = new UstawieniaDane(); n.ZastosujPreset(Preset.Niskie);
        S("Niskie: bez cieni, render 70 %, rzadki ocean, 60 kl./s", n.Cienie == 0 && Math.Abs(n.SkalaRenderu - 0.7) < 1e-9 && n.Ocean == 0 && n.LimitFps == 60);
        S("Niskie rozpoznane z wartości", n.RozpoznajPreset() == Preset.Niskie);
        n.CzuloscMyszy = 2.25; n.SilaDrgan = 0; n.ObjawyStresu = false; n.CzuloscDrazka = 0.6; n.OdwrocDrazek = true; n.PowrotDrazka = 0; n.OdwrocY = true; n.GlosRadio = 40; n.PelnyEkran = true; n.OknoSzer = 1920; n.OknoWys = 1080;
        var w = UstawieniaDane.Wczytaj(n.Zapisz());
        S("zapis → odczyt zachowuje wszystko", w.Zapisz() == n.Zapisz());
        S("mysz, radio, okno po odczycie", Math.Abs(w.CzuloscMyszy - 2.25) < 1e-9 && w.OdwrocY && w.GlosRadio == 40 && w.PelnyEkran && w.OknoSzer == 1920);
        S("drążek myszą: czułość i oś po odczycie, stary plik = domyślne", Math.Abs(w.CzuloscDrazka - 0.6) < 1e-9 && w.OdwrocDrazek && w.PowrotDrazka == 0 && UstawieniaDane.Wczytaj("czulosc_myszy=2").PowrotDrazka == 0.6 && UstawieniaDane.Wczytaj("czulosc_myszy=2").CzuloscDrazka == 1.0);
        S("drgania kabiny 0 % zapisane i odczytane (domyślnie 100 %)", w.SilaDrgan == 0 && !w.ObjawyStresu && new UstawieniaDane().ObjawyStresu && new UstawieniaDane().SilaDrgan == 100);
        S("drgania kabiny przycięte do 0…150 %", UstawieniaDane.Wczytaj("sila_drgan=400").SilaDrgan == 150 && UstawieniaDane.Wczytaj("sila_drgan=-3").SilaDrgan == 0);
        var z = UstawieniaDane.Wczytaj("preset=wysokie\ncienie=1\nczulosc_myszy=9\nglos_ogolna=-5\nskala_renderu=0,62\nzasieg_km=abc\nnieznany=1\nokno=zle");
        S("zmiana cieni przy presecie Wysokie → Własne", z.Preset == Preset.Wlasne);
        S("zakresy pilnowane (czułość ≤ 3, głośność ≥ 0, skala co 5 %)", z.CzuloscMyszy == 3.0 && z.GlosOgolna == 0 && Math.Abs(z.SkalaRenderu - 0.6) < 1e-9);
        S("złe wartości → domyślne", z.ZasiegKm == 60 && z.OknoSzer == 1600);
        S("pusty plik → domyślne", UstawieniaDane.Wczytaj("").Zapisz() == new UstawieniaDane().Zapisz());
        S("głośność: 100 % = 0 dB, 50 % ≈ −6 dB, 0 % = wyciszenie", UstawieniaDane.Db(100) == 0 && Math.Abs(UstawieniaDane.Db(50) + 6.02f) < 0.05 && UstawieniaDane.Db(0) <= -79);
        // wersja 2 (2026-12-21): jakość chmur, SSAO, FFT, cząstki, FSR 2, preset Bardzo wysokie, licznik 0…2
        var bw = new UstawieniaDane(); bw.ZastosujPreset(Preset.BardzoWysokie);
        S("Bardzo wysokie: chmury 64 kroki, SSAO wysokie, MSAA 4×, rozpoznane", UstawieniaDane.KrokiChmur[bw.JakoscChmur] == 64 && bw.Ssao == 2 && bw.Wygladzanie == 3 && bw.RozpoznajPreset() == Preset.BardzoWysokie);
        S("Wysokie = wygląd sprzed zmiany (chmury 44 kroki, SSAO niskie, FFT, wszystkie cząstki)", UstawieniaDane.KrokiChmur[d.JakoscChmur] == 44 && d.Ssao == 1 && d.OceanFft && d.Czastki == 2);
        S("Niskie: bez FFT, mało cząstek, chmury 24 kroki", !n.OceanFft && n.Czastki == 0 && UstawieniaDane.KrokiChmur[n.JakoscChmur] == 24);
        var st = UstawieniaDane.Wczytaj("preset=srednie\ncienie=1\nocean=1\nchmury=1\nlicznik_fps=1\nskala_renderu=0.85\nwygladzanie=1\nzasieg_km=35");
        S("plik wersji 1 (Średnie) → Średnie z nowymi polami, licznik wł.", st.Preset == Preset.Srednie && st.JakoscChmur == 2 && st.Ssao == 0 && st.LicznikFps == 1);
        var st2 = UstawieniaDane.Wczytaj("preset=wlasne\ncienie=3\nocean=0\nchmury=0");
        S("plik wersji 1 (Własne): chmury wył. → 0, SSAO z cieni", st2.JakoscChmur == 0 && !st2.Chmury && st2.Ssao == 1);
        var fs = new UstawieniaDane { Skalowanie = 1, LicznikFps = 2, Czastki = 1 }; fs.Popraw();
        var fs2 = UstawieniaDane.Wczytaj(fs.Zapisz());
        S("FSR 2, licznik szczegółowy i cząstki zapisane i odczytane", fs2.Skalowanie == 1 && fs2.LicznikFps == 2 && fs2.Czastki == 1 && fs2.Zapisz() == fs.Zapisz());
        S("zakresy nowych pól", UstawieniaDane.Wczytaj("jakosc_chmur=9\nssao=-1\nczastki=7\nlicznik_fps=5").JakoscChmur == 4 && UstawieniaDane.Wczytaj("ssao=-1").Ssao == 0);
        // statystyka testu wydajności
        var o = new OdcinekPomiaru("x");
        for (int i = 0; i < 99; i++) o.Dodaj(10, 5, 2, 100, 1000);
        o.Dodaj(100, 50, 2, 100, 1000);   // jedno przycięcie
        S("średnie kl./s = klatki / czas (100 klatek w 1,09 s ≈ 91,7)", Math.Abs(o.SredniFps - 100 / 1.09) < 0.01);
        S("1 % low = najgorsza klatka 100 ms → 10 kl./s", Math.Abs(o.NajgorszyProcFps(1) - 10) < 1e-6);
        S("p50 = 10 ms, średnie GPU 5,45 ms", Math.Abs(o.Percentyl(50) - 10) < 1e-6 && Math.Abs(o.SrGpu - 5.45) < 1e-4);
        string rap = Statystyka.Raport(new[] { ("Karta graficzna", "TEST") }, new[] { o }, "preset=wysokie\n", false);
        S("raport ma kartę, odcinek, ocenę i ustawienia", rap.Contains("TEST") && rap.Contains("OCENA") && rap.Contains("preset=wysokie") && rap.Contains("RAZEM"));
        S("CSV: tyle pól co nagłówek", Statystyka.WierszCsv("d", "k;a", "s", "p", "1x1", 1, new[] { o }, false).Split(';').Length == Statystyka.NaglowekCsv.Split(';').Length);
    }
}
