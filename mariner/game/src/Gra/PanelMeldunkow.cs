// Komunikaty po lewej stronie na dole. Mojego stanowiska: kartka z maszyny do pisania z nadawcą, pełny rozmiar.
// Sprawy całej załogi (pożar, trafienia, woda): ta sama kartka z czerwoną kreską. Reszta: wąski pasek papieru, krócej na ekranie.
// Kogo dotyczy komunikat, rozpoznaje Sim/Komunikaty.cs.
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class PanelMeldunkow : VBoxContainer
{
    Font zwykly = null!, gruby = null!;
    public int Rozmiar = 19;
    const int MaksMoich = 3, MaksInnych = 2;
    public const double CzasMoich = 14, CzasInnych = 7;   // s na ekranie
    static readonly Color Tusz = new(0.17f, 0.13f, 0.08f), Braz = new(0.42f, 0.33f, 0.18f), Czerwien = new(0.62f, 0.13f, 0.08f);
    string klucz = "";

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 7);
        zwykly = IkonyAlarmow.Maszyna(false); gruby = IkonyAlarmow.Maszyna(true);
    }

    /// <summary>stanowisko = klucz fotela; na stojąco ostatnie zajmowane („” = jeszcze żadne).</summary>
    public void Pokaz(List<Komunikat> lista, string stanowisko, double teraz)
    {
        var moje = new List<(string E, string T, bool Al)>(); var inne = new List<(string E, string T)>();
        for (int i = lista.Count - 1; i >= 0; i--)
        {
            var m = lista[i];
            var (e, dla, alarm) = Komunikaty.Rozpoznaj(m.Tekst);
            bool moj = !m.Zaloga || alarm || Komunikaty.Dotyczy(dla, stanowisko);
            double wiek = teraz - m.Czas;
            if (moj && moje.Count < MaksMoich && wiek < CzasMoich) moje.Insert(0, (e, Komunikaty.BezNadawcy(m.Tekst, e), m.Zaloga && alarm));
            else if (!moj && inne.Count < MaksInnych && wiek < CzasInnych) inne.Insert(0, (e, Komunikaty.BezNadawcy(m.Tekst, e)));
        }
        var nowy = $"{Rozmiar}|{Size.X}|{string.Join("\n", moje)}|{string.Join("\n", inne)}";
        if (nowy == klucz) return;
        klucz = nowy;
        foreach (var c in GetChildren()) { RemoveChild(c); c.QueueFree(); }
        foreach (var (e, t) in inne) AddChild(Wiersz((e == "" ? "" : e.ToLowerInvariant() + ": ") + t, Mathf.Max(12, Rozmiar - 5)));
        foreach (var (e, t, al) in moje) AddChild(Kartka(e, t, al));
        Size = new Vector2(Size.X, 0);
    }

    /// <summary>Komunikat innych: wąski, półprzezroczysty pasek papieru.</summary>
    Label Wiersz(string t, int rozm)
    {
        var l = Napis(t, zwykly, rozm, Tusz);
        var tlo = new StyleBoxFlat { BgColor = new Color(0.80f, 0.74f, 0.59f, 0.72f), ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 2, ContentMarginBottom = 1 };
        l.AddThemeStyleboxOverride("normal", tlo);
        l.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        l.CustomMinimumSize = new Vector2(Mathf.Min(Size.X, zwykly.GetStringSize(t, HorizontalAlignment.Left, -1, rozm).X + 24), 0);
        return l;
    }

    static Label Napis(string t, Font f, int rozm, Color kol)
    {
        var l = new Label { Text = t, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        l.AddThemeFontOverride("font", f); l.AddThemeFontSizeOverride("font_size", rozm); l.AddThemeColorOverride("font_color", kol);
        l.AddThemeConstantOverride("line_spacing", 0);
        return l;
    }

    PanelContainer Kartka(string etykieta, string tekst, bool alarm)
    {
        var styl = new StyleBoxTexture { Texture = GD.Load<Texture2D>("res://assets/hud/kartka.png"), ContentMarginLeft = 16, ContentMarginRight = 14, ContentMarginTop = 7, ContentMarginBottom = 6 };
        styl.SetTextureMarginAll(14);
        styl.SetExpandMarginAll(8);   // cień kartki wychodzi poza jej prostokąt
        var p = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        p.AddThemeStyleboxOverride("panel", styl);
        var w = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        w.AddThemeConstantOverride("separation", 0);
        if (alarm) w.AddChild(new ColorRect { Color = Czerwien, CustomMinimumSize = new Vector2(0, 2), MouseFilter = MouseFilterEnum.Ignore });
        if (etykieta != "") w.AddChild(Napis(etykieta, gruby, Mathf.Max(11, Rozmiar - 6), alarm ? Czerwien : Braz));
        int roz = tekst.Length > 220 ? Mathf.Max(13, Rozmiar - 5) : Rozmiar;   // długi rozkaz mniejszym drukiem, żeby nie zasłaniał przyrządów
        var t = Napis(tekst, zwykly, roz, Tusz);
        t.CustomMinimumSize = new Vector2(Mathf.Max(200, Size.X - 30), 0);
        w.AddChild(t);
        p.AddChild(w);
        return p;
    }
}
