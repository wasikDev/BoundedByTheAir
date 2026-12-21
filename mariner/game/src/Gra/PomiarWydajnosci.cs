// Test wydajności w silniku: prośba z menu ustawień, dane o komputerze i karcie do raportu, zapis raportu do pliku.
// Przebieg testu (lot, kamera, odcinki): src/Gra/GraPomiar.cs. Liczenie statystyk: src/Ustawienia/PomiarStatystyka.cs.
// Raporty: user://wydajnosc/test_RRRRMMDD_GGMMSS.txt + jeden wiersz na test w user://wydajnosc/testy.csv
// (Windows: %APPDATA%\Godot\app_userdata\Mariner PBM-3D\wydajnosc\).
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Ustawienia;

namespace Mariner.Gra;

public static class PomiarWydajnosci
{
    public const string Katalog = "user://wydajnosc";

    /// <summary>Test można uruchomić tylko przed lotem (z menu głównego). Ustawia Gra.</summary>
    public static bool Dostepny;
    /// <summary>Menu ustawień prosi o test; obsługuje Gra.</summary>
    public static event Action? Prosba;
    public static void Popros() => Prosba?.Invoke();

    public static long Info(RenderingServer.RenderingInfo i) => (long)RenderingServer.GetRenderingInfo(i);

    static string Mb(long bajty) => bajty > 0 ? $"{bajty / (1024.0 * 1024.0):F0} MB" : "?";

    /// <summary>Wiersze nagłówka raportu: gra, system, procesor, karta, sterownik, okno, rozdzielczość renderu.</summary>
    public static List<(string, string)> Naglowek(Viewport vp, string scena)
    {
        var w = new List<(string, string)>();
        void D(string k, string v) => w.Add((k, v));
        var wer = Engine.GetVersionInfo();
        string wersjaGry = (string)ProjectSettings.GetSetting("application/config/version", "");
        D("Data", Time.GetDatetimeStringFromSystem(false, true));
        D("Gra", (wersjaGry != "" ? wersjaGry + ", " : "") + "Godot " + (string)wer["string"]);
        D("System", $"{OS.GetName()} {OS.GetVersion()}");
        D("Procesor", $"{OS.GetProcessorName()} ({OS.GetProcessorCount()} wątków)");
        var pam = OS.GetMemoryInfo();
        D("Pamięć RAM", pam.ContainsKey("physical") ? Mb((long)pam["physical"]) : "?");
        D("Karta graficzna", $"{RenderingServer.GetVideoAdapterName()} ({RenderingServer.GetVideoAdapterVendor()}, {RenderingServer.GetVideoAdapterType()})");
        var ster = OS.GetVideoAdapterDriverInfo();
        D("Sterownik", ster.Length > 0 ? string.Join(" ", ster) : "?");
        D("Grafika API", $"{RenderingServer.GetCurrentRenderingDriverName()} {RenderingServer.GetVideoAdapterApiVersion()}, {ProjectSettings.GetSetting("rendering/renderer/rendering_method", "?")}");
        var okno = DisplayServer.GetName() == "headless" ? new Vector2I((int)vp.GetVisibleRect().Size.X, (int)vp.GetVisibleRect().Size.Y) : DisplayServer.WindowGetSize();
        var d = Ustawienia.D;
        D("Okno", $"{okno.X} × {okno.Y}{(d.PelnyEkran ? ", pełny ekran" : "")}, ekran {(DisplayServer.ScreenGetRefreshRate() is float hz && hz > 0 ? $"{hz:F0} Hz" : "? Hz")}");
        D("Render 3D", $"{(int)(okno.X * d.SkalaRenderu)} × {(int)(okno.Y * d.SkalaRenderu)} ({d.SkalaRenderu * 100:F0} %, {vp.Scaling3DMode})");
        D("Preset", UstawieniaDane.NazwyPresetow[(int)d.Preset]);
        D("Scena", scena);
        D("Pamięć karty (gra)", $"{Mb(Info(RenderingServer.RenderingInfo.VideoMemUsed))} (tekstury {Mb(Info(RenderingServer.RenderingInfo.TextureMemUsed))}, bufory {Mb(Info(RenderingServer.RenderingInfo.BufferMemUsed))})");
        D("Na czas testu", "V-Sync i limit klatek wyłączone (mierzymy możliwości karty)");
        return w;
    }

    /// <summary>Zapisuje raport i dopisuje wiersz CSV; zwraca pełną ścieżkę raportu (albo "" przy błędzie).</summary>
    public static string Zapisz(string raport, string wierszCsv)
    {
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(Katalog));
        var t = Time.GetDatetimeDictFromSystem();
        string plik = $"{Katalog}/test_{(int)t["year"]:0000}{(int)t["month"]:00}{(int)t["day"]:00}_{(int)t["hour"]:00}{(int)t["minute"]:00}{(int)t["second"]:00}.txt";
        using (var f = FileAccess.Open(plik, FileAccess.ModeFlags.Write))
        {
            if (f == null) { GD.PushWarning($"Test wydajności: nie mogę zapisać {plik}: {FileAccess.GetOpenError()}"); return ""; }
            f.StoreString(raport);
        }
        string csv = Katalog + "/testy.csv";
        bool nowy = !FileAccess.FileExists(csv);
        using (var f = nowy ? FileAccess.Open(csv, FileAccess.ModeFlags.Write) : FileAccess.Open(csv, FileAccess.ModeFlags.ReadWrite))
        {
            if (f != null)
            {
                if (nowy) f.StoreString(Statystyka.NaglowekCsv + "\n"); else f.SeekEnd();
                f.StoreString(wierszCsv + "\n");
            }
        }
        return ProjectSettings.GlobalizePath(plik);
    }
}
