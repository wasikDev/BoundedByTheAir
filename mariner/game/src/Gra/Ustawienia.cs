// Ustawienia gracza w silniku: wczytanie/zapis user://ustawienia.cfg i zastosowanie (okno, skala renderu, cienie,
// wygładzanie, zasięg widoczności, ocean, poświata, chmury, limit klatek, szyny dźwięku). Dane: src/Ustawienia/UstawieniaDane.cs.
// Na Windows plik leży w %APPDATA%\Godot\app_userdata\Mariner PBM-3D\ustawienia.cfg.
using System;
using Godot;
using Mariner.Ustawienia;

namespace Mariner.Gra;

public static class Ustawienia
{
    public const string Plik = "user://ustawienia.cfg";
    public const string SzynaSamolot = "Samolot", SzynaEfekty = "Efekty", SzynaRadio = "Radio", SzynaMuzyka = "Muzyka";
    public static UstawieniaDane D { get; private set; } = new();
    public static event Action? Zmienione;

    /// <summary>Wczytuje plik (brak pliku = domyślne). --grafika=niskie|srednie|wysokie nadpisuje preset (zrzuty, testy).</summary>
    public static void Wczytaj()
    {
        string t = FileAccess.FileExists(Plik) ? FileAccess.GetFileAsString(Plik) : "";
        D = UstawieniaDane.Wczytaj(t);
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--grafika="))
                D.ZastosujPreset(a[10..] switch { "niskie" => Preset.Niskie, "srednie" => Preset.Srednie, "bardzowysokie" or "ultra" => Preset.BardzoWysokie, _ => Preset.Wysokie });
    }

    public static bool Zapisz()
    {
        using var f = FileAccess.Open(Plik, FileAccess.ModeFlags.Write);
        if (f == null) { GD.PushWarning($"Ustawienia: nie mogę zapisać {Plik}: {FileAccess.GetOpenError()}"); return false; }
        f.StoreString(D.Zapisz());
        return true;
    }

    /// <summary>Podmienia ustawienia i stosuje je w działającej grze.</summary>
    public static void Ustaw(UstawieniaDane nowe, Node wezel)
    {
        nowe.Popraw();
        D = nowe;
        Zastosuj(wezel);
    }

    /// <summary>Szyna dźwięku o tej nazwie (tworzy, jeśli jej nie ma; wysyła do Master).</summary>
    public static int Szyna(string nazwa)
    {
        int b = AudioServer.GetBusIndex(nazwa);
        if (b >= 0) return b;
        AudioServer.AddBus();
        b = AudioServer.BusCount - 1;
        AudioServer.SetBusName(b, nazwa);
        AudioServer.SetBusSend(b, "Master");
        // serie km i trafienia nakładają się: ogranicznik zamiast trzasków przesterowania
        if (nazwa == SzynaEfekty || nazwa == SzynaSamolot) AudioServer.AddBusEffect(b, new AudioEffectHardLimiter { CeilingDb = -1f });
        return b;
    }

    /// <summary>Ustawiane flagą --bez-drgan: drgania wyłączone niezależnie od menu.</summary>
    public static bool BezDrgan;

    /// <summary>Udział cząstek (0,35…1): każdy CpuParticles3D wchodzący do sceny dostaje Amount × udział.
    /// Działa od nowych efektów (już lecące zostają do końca życia); w ustawieniach Amount z kodu = 100 %.</summary>
    public static float UdzialCzastek { get; private set; } = 1f;
    static bool czastkiPodpiete;
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CpuParticles3D, object> przeskalowane = new();

    static void UstawCzastki(SceneTree drzewo, float udzial)
    {
        UdzialCzastek = udzial;
        if (czastkiPodpiete) return;
        czastkiPodpiete = true;
        drzewo.NodeAdded += n =>
        {
            if (n is not CpuParticles3D p || UdzialCzastek >= 0.999f || przeskalowane.TryGetValue(p, out _)) return;
            przeskalowane.Add(p, true);   // ten sam węzeł wraca do drzewa (np. przeniesienie do kotwicy) — nie skalować drugi raz
            p.Amount = Math.Max(1, (int)Math.Round(p.Amount * UdzialCzastek));
        };
    }

    public static void Zastosuj(Node wezel)
    {
        var d = D;
        // okno: tylko w normalnym uruchomieniu (zrzuty bez okna i serwer bez obrazu tego nie potrzebują)
        if (DisplayServer.GetName() != "headless")
        {
            var tryb = DisplayServer.WindowGetMode();
            if (d.PelnyEkran && tryb != DisplayServer.WindowMode.Fullscreen && tryb != DisplayServer.WindowMode.ExclusiveFullscreen)
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
            else if (!d.PelnyEkran)
            {
                if (tryb is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen)
                    DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
                var ekran = DisplayServer.ScreenGetUsableRect(DisplayServer.WindowGetCurrentScreen()).Size;
                var roz = new Vector2I(Math.Min(d.OknoSzer, Math.Max(640, ekran.X)), Math.Min(d.OknoWys, Math.Max(360, ekran.Y)));
                if (DisplayServer.WindowGetSize() != roz && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed)
                {
                    DisplayServer.WindowSetSize(roz);
                    var poz = DisplayServer.ScreenGetUsableRect(DisplayServer.WindowGetCurrentScreen()).Position + (ekran - roz) / 2;
                    DisplayServer.WindowSetPosition(poz);
                }
            }
            DisplayServer.WindowSetVsyncMode(d.Vsync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        }
        Engine.MaxFps = d.LimitFps;
        if (!BezDrgan) Drgania.Sila = d.SilaDrgan / 100f;   // flaga --bez-drgan (zrzuty) wygrywa z ustawieniem

        var vp = wezel.GetViewport();
        // FSR 2.2 działa też przy 100 % (wtedy jako wygładzanie czasowe); FSR 1.0 tylko przy mniejszej rozdzielczości renderu
        vp.Scaling3DMode = d.Skalowanie == 1 ? Viewport.Scaling3DModeEnum.Fsr2
            : d.SkalaRenderu < 0.999 ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
        vp.Scaling3DScale = (float)d.SkalaRenderu;
        vp.FsrSharpness = 0.3f;
        vp.Msaa3D = d.Wygladzanie switch { 2 => Viewport.Msaa.Msaa2X, 3 => Viewport.Msaa.Msaa4X, _ => Viewport.Msaa.Disabled };
        vp.ScreenSpaceAA = d.Wygladzanie >= 1 ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled;

        // cienie słońca: rozmiar mapy i zasięg (wnętrze kabiny korzysta z bliskiego zasięgu)
        int[] atlas = { 1024, 1024, 2048, 4096 };
        float[] zasieg = { 0, 60, 140, 220 };
        RenderingServer.DirectionalShadowAtlasSetSize(atlas[d.Cienie], true);
        RenderingServer.DirectionalSoftShadowFilterSetQuality(d.Cienie >= 3 ? RenderingServer.ShadowQuality.SoftLow : RenderingServer.ShadowQuality.Hard);

        var swiat = wezel.GetTree().Root.FindChild("Swiat", true, false) as Swiat;
        if (swiat != null)
        {
            swiat.Slonce.ShadowEnabled = d.Cienie > 0;
            swiat.Slonce.DirectionalShadowMaxDistance = zasieg[d.Cienie];
            swiat.Slonce.DirectionalShadowMode = d.Cienie >= 2 ? DirectionalLight3D.ShadowMode.Parallel2Splits : DirectionalLight3D.ShadowMode.Orthogonal;
            var env = swiat.Otoczenie.Environment;
            env.GlowEnabled = d.Poswiata;
            // SSAO: niskie = pół rozdzielczości, niska jakość (~0,5–1 ms na średniej karcie — ocena); wysokie = pełna rozdzielczość, średnia
            // jakość (~1,5–3 ms — ocena); zanika do 80 m (dalej tylko samolot z zewnątrz)
            env.SsaoEnabled = d.Ssao > 0;
            if (d.Ssao >= 2) RenderingServer.EnvironmentSetSsaoQuality(RenderingServer.EnvironmentSsaoQuality.Medium, false, 0.5f, 2, 30f, 80f);
            else RenderingServer.EnvironmentSetSsaoQuality(RenderingServer.EnvironmentSsaoQuality.Low, true, 0.5f, 2, 30f, 80f);
            // przy krótszym zasięgu gęstsza mgła, żeby koniec świata nie był widoczny jako krawędź (ok. 7 % przejrzystości na granicy)
            swiat.MglaUstawien = Math.Max(0.000045f, 2.7f / (d.ZasiegKm * 1000f));   // pogoda może zagęścić (SwiatPogoda.cs)
            env.FogDensity = swiat.MglaUstawien;
            swiat.UstawJakosc(d.Ocean, d.JakoscChmur, d.OceanFft, d.ZasiegKm * 1000f);
        }
        UstawCzastki(wezel.GetTree(), UstawieniaDane.UdzialCzastek[d.Czastki]);
        if (vp.GetCamera3D() is Camera3D kam) kam.Far = Math.Max(2000f, d.ZasiegKm * 1000f * 1.5f);

        AudioServer.SetBusVolumeDb(0, UstawieniaDane.Db(d.GlosOgolna));
        AudioServer.SetBusMute(0, d.GlosOgolna <= 0);
        foreach (var (n, g) in new[] { (SzynaSamolot, d.GlosSamolot), (SzynaEfekty, d.GlosEfekty), (SzynaRadio, d.GlosRadio), (SzynaMuzyka, d.GlosMuzyka) })
        {
            int b = Szyna(n);
            AudioServer.SetBusVolumeDb(b, UstawieniaDane.Db(g));
            AudioServer.SetBusMute(b, g <= 0);
        }
        Zmienione?.Invoke();
    }
}
