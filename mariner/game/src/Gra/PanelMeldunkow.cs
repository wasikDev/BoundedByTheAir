// Komunikaty na dole ekranu. Mojego stanowiska: na ciemnej karcie z bursztynowym paskiem i etykietą nadawcy, pełny rozmiar.
// Sprawy całej załogi (pożar, trafienia, woda): ta sama karta z czerwonym paskiem. Reszta: mały, przygaszony wiersz, krócej na ekranie.
// Kogo dotyczy komunikat, rozpoznaje Sim/Komunikaty.cs.
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class PanelMeldunkow : VBoxContainer
{
    public Font Czcionka = null!;
    public int Rozmiar = 19;
    const int MaksMoich = 3, MaksInnych = 2;
    public const double CzasMoich = 14, CzasInnych = 7;   // s na ekranie
    static readonly Color Bursztyn = new(1f, 0.78f, 0.30f), Czerwien = new(1f, 0.36f, 0.26f), Szary = new(0.88f, 0.91f, 0.88f, 0.90f);
    string klucz = "";

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 5);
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
        var nowy = $"{Rozmiar}|{string.Join("\n", moje)}|{string.Join("\n", inne)}";
        if (nowy == klucz) return;
        klucz = nowy;
        foreach (var c in GetChildren()) { RemoveChild(c); c.QueueFree(); }
        foreach (var (e, t) in inne) AddChild(Wiersz((e == "" ? "" : e.ToLowerInvariant() + " › ") + t, Mathf.Max(12, Rozmiar - 5)));
        foreach (var (e, t, al) in moje) AddChild(Karta(e, t, al ? Czerwien : Bursztyn));
        Size = new Vector2(Size.X, 0);
    }

    /// <summary>Komunikat innych: mały wiersz na lekkim tle, bez paska.</summary>
    Label Wiersz(string t, int rozm)
    {
        var l = Napis(t, rozm, Szary, true);
        var tlo = new StyleBoxFlat { BgColor = new Color(0.04f, 0.05f, 0.04f, 0.42f), ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 1, ContentMarginBottom = 2 };
        tlo.SetCornerRadiusAll(3);
        l.AddThemeStyleboxOverride("normal", tlo);
        l.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        l.CustomMinimumSize = new Vector2(Mathf.Min(Size.X, Czcionka.GetStringSize(t, HorizontalAlignment.Left, -1, rozm).X + 20), 0);
        return l;
    }

    Label Napis(string t, int rozm, Color kol, bool srodek)
    {
        var l = new Label { Text = t, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = srodek ? HorizontalAlignment.Center : HorizontalAlignment.Left };
        l.AddThemeFontOverride("font", Czcionka); l.AddThemeFontSizeOverride("font_size", rozm); l.AddThemeColorOverride("font_color", kol);
        l.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.75f)); l.AddThemeConstantOverride("outline_size", 4);
        return l;
    }

    PanelContainer Karta(string etykieta, string tekst, Color pasek)
    {
        var styl = new StyleBoxFlat { BgColor = new Color(0.04f, 0.05f, 0.04f, 0.74f), BorderColor = pasek, BorderWidthLeft = 6, ContentMarginLeft = 16, ContentMarginRight = 14, ContentMarginTop = 5, ContentMarginBottom = 6 };
        styl.SetCornerRadiusAll(3);
        var p = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };   // karta tylko tak szeroka jak tekst
        p.AddThemeStyleboxOverride("panel", styl);
        var w = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        w.AddThemeConstantOverride("separation", 14);
        if (etykieta != "")
        {
            var e = Napis(etykieta, Mathf.Max(12, Rozmiar - 4), pasek, false);
            e.AutowrapMode = TextServer.AutowrapMode.Off; e.SizeFlagsHorizontal = SizeFlags.Fill; e.SizeFlagsVertical = SizeFlags.ShrinkBegin;
            e.CustomMinimumSize = new Vector2(Rozmiar * 5.5f, 0);
            w.AddChild(e);
        }
        int roz = tekst.Length > 220 ? Mathf.Max(13, Rozmiar - 5) : Rozmiar;   // długi rozkaz mniejszym drukiem, żeby nie zasłaniał przyrządów
        var t = Napis(tekst, roz, new Color(1f, 0.97f, 0.88f), false);
        float wolne = Size.X - (etykieta == "" ? 40 : 54 + Mathf.Max(Rozmiar * 5.5f, Czcionka.GetStringSize(etykieta, HorizontalAlignment.Left, -1, Mathf.Max(12, Rozmiar - 4)).X));
        t.CustomMinimumSize = new Vector2(Mathf.Min(Mathf.Max(200, wolne), Czcionka.GetStringSize(tekst, HorizontalAlignment.Left, -1, roz).X + 4), 0);   // dłuższy się zawija
        w.AddChild(t);
        p.AddChild(w);
        return p;
    }
}
