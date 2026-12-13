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
        n.CzuloscMyszy = 2.25; n.SilaDrgan = 0; n.OdwrocY = true; n.GlosRadio = 40; n.PelnyEkran = true; n.OknoSzer = 1920; n.OknoWys = 1080;
        var w = UstawieniaDane.Wczytaj(n.Zapisz());
        S("zapis → odczyt zachowuje wszystko", w.Zapisz() == n.Zapisz());
        S("mysz, radio, okno po odczycie", Math.Abs(w.CzuloscMyszy - 2.25) < 1e-9 && w.OdwrocY && w.GlosRadio == 40 && w.PelnyEkran && w.OknoSzer == 1920);
        S("drgania kabiny 0 % zapisane i odczytane (domyślnie 100 %)", w.SilaDrgan == 0 && new UstawieniaDane().SilaDrgan == 100);
        S("drgania kabiny przycięte do 0…150 %", UstawieniaDane.Wczytaj("sila_drgan=400").SilaDrgan == 150 && UstawieniaDane.Wczytaj("sila_drgan=-3").SilaDrgan == 0);
        var z = UstawieniaDane.Wczytaj("preset=wysokie\ncienie=1\nczulosc_myszy=9\nglos_ogolna=-5\nskala_renderu=0,62\nzasieg_km=abc\nnieznany=1\nokno=zle");
        S("zmiana cieni przy presecie Wysokie → Własne", z.Preset == Preset.Wlasne);
        S("zakresy pilnowane (czułość ≤ 3, głośność ≥ 0, skala co 5 %)", z.CzuloscMyszy == 3.0 && z.GlosOgolna == 0 && Math.Abs(z.SkalaRenderu - 0.6) < 1e-9);
        S("złe wartości → domyślne", z.ZasiegKm == 60 && z.OknoSzer == 1600);
        S("pusty plik → domyślne", UstawieniaDane.Wczytaj("").Zapisz() == new UstawieniaDane().Zapisz());
        S("głośność: 100 % = 0 dB, 50 % ≈ −6 dB, 0 % = wyciszenie", UstawieniaDane.Db(100) == 0 && Math.Abs(UstawieniaDane.Db(50) + 6.02f) < 0.05 && UstawieniaDane.Db(0) <= -79);
    }
}
