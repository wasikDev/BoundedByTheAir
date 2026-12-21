// Licznik wydajności w prawym dolnym rogu (Ustawienia → Grafika → Licznik wydajności):
// 1 = klatki/s; 2 = szczegółowy: czas klatki, 1 % najgorszych z ostatnich 5 s, GPU/CPU rysowania, wywołania, trójkąty, pamięć karty.
// Pokazuje też postęp i wynik testu wydajności (GraPomiar.cs).
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Mariner.Ustawienia;

namespace Mariner.Gra;

public partial class LicznikWydajnosci : CanvasLayer
{
    Label l = null!;
    readonly Queue<float> okno = new();   // czasy klatek z ostatnich 5 s [ms]
    float sumaOkna;
    double odsw;
    float gpuSr, cpuSr;
    ulong poprzUs;
    /// <summary>Czysty ekran (klawisz N) chowa licznik, ale nie stan testu.</summary>
    public Func<bool>? Ukryj;
    /// <summary>Tekst testu wydajności (postęp albo wynik); pusty = brak.</summary>
    public string Test = "";

    public override void _Ready()
    {
        Layer = 90;
        l = new Label { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
        l.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight);
        l.GrowHorizontal = Control.GrowDirection.Begin; l.GrowVertical = Control.GrowDirection.Begin;
        l.OffsetRight = -10; l.OffsetBottom = -6;
        l.AddThemeFontSizeOverride("font_size", 14);
        l.AddThemeColorOverride("font_color", new Color(0.92f, 0.95f, 0.85f));
        l.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.85f));
        l.AddThemeConstantOverride("outline_size", 4);
        AddChild(l);
    }

    public override void _Process(double delta)
    {
        int tryb = Ustawienia.D.LicznikFps;
        bool ukryty = Ukryj?.Invoke() ?? false;
        var vr = GetViewport().GetViewportRid();
        if (tryb >= 2) RenderingServer.ViewportSetMeasureRenderTime(vr, true);

        ulong teraz = Time.GetTicksUsec();   // zegar ścienny: delta jest przycinana przy wolnych klatkach
        float ms = poprzUs > 0 ? (teraz - poprzUs) / 1000f : (float)(delta * 1000);
        poprzUs = teraz;
        okno.Enqueue(ms); sumaOkna += ms;
        while (sumaOkna > 5000 && okno.Count > 1) sumaOkna -= okno.Dequeue();
        if (tryb >= 2)
        {
            gpuSr += (float)(RenderingServer.ViewportGetMeasuredRenderTimeGpu(vr) - gpuSr) * 0.1f;
            cpuSr += (float)(RenderingServer.ViewportGetMeasuredRenderTimeCpu(vr) - cpuSr) * 0.1f;
        }

        odsw -= delta;
        if (odsw > 0) return;
        odsw = 0.25;   // tekst 4× na sekundę (czytelny, bez migotania)
        string t = "";
        double srMs = okno.Count > 0 ? sumaOkna / okno.Count : 0;
        if (tryb == 1 && !ukryty) t = $"{Engine.GetFramesPerSecond():F0} kl./s";
        else if (tryb >= 2 && !ukryty)
        {
            var lista = okno.ToList();
            double low1 = Statystyka.NajgorszeFps(lista, 1);
            t = $"{Engine.GetFramesPerSecond():F0} kl./s  ({srMs:F1} ms)\n"
              + $"1% low (5 s): {low1:F0} kl./s\n"
              + $"GPU {gpuSr:F1} ms · CPU {cpuSr:F1} ms\n"
              + $"wywołań {PomiarWydajnosci.Info(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} · "
              + $"trójkątów {PomiarWydajnosci.Info(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1000} tys.\n"
              + $"pamięć karty {PomiarWydajnosci.Info(RenderingServer.RenderingInfo.VideoMemUsed) / (1024 * 1024)} MB";
        }
        if (Test != "") t = Test + (t != "" ? "\n\n" + t : "");
        l.Text = t;
        l.Visible = t != "";
    }
}
