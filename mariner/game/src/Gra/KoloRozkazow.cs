// Kołowe menu rozkazów dla botów: trzymasz klawisz (domyślnie ł / Semicolon), kursor wychyla się od środka ku wybranemu
// kawałkowi koła, puszczasz = rozkaz idzie do hosta (Siec.PolBot). Mała wychyłka (w martwej strefie) = anuluj.
// Sam rozkaz wykonuje host (Sim/BotyZalogi.Rozkaz); koło niczego nie wie o stanie botów, poza tym, co mówi meldunek zwrotny.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class KoloRozkazow : Control
{
    public bool Otwarte { get; private set; }
    public int Wybor { get; private set; } = -1;
    Vector2 srodek;
    Font druk = null!;
    const float Promien = 190, Martwa = 46;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        Visible = false;
        druk = IkonyAlarmow.Maszyna(true);
    }

    public void Otworz()
    {
        srodek = GetViewportRect().Size / 2;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Input.WarpMouse(srodek);
        Otwarte = true; Wybor = -1; Visible = true; QueueRedraw();
    }

    /// <summary>Zamyka koło i zwraca wybrany rozkaz (−1 = anulowano).</summary>
    public int Zamknij()
    {
        int w = Wybor;
        Otwarte = false; Visible = false; Wybor = -1;
        return w;
    }

    public static int Wybierz(Vector2 odSrodka, int ile)
    {
        if (odSrodka.Length() < Martwa) return -1;
        float kat = Mathf.Atan2(odSrodka.X, -odSrodka.Y);   // 0 = góra, w prawo dodatni
        float krok = Mathf.Tau / ile;
        return (int)Mathf.PosMod(Mathf.Round(kat / krok), ile);
    }

    public override void _Process(double delta)
    {
        if (!Otwarte) return;
        int w = Wybierz(GetViewport().GetMousePosition() - srodek, BotyRozkazy.Lista.Length);
        if (w != Wybor) { Wybor = w; QueueRedraw(); }
    }

    public override void _Draw()
    {
        if (!Otwarte) return;
        var L = BotyRozkazy.Lista;
        float krok = Mathf.Tau / L.Length;
        DrawCircle(srodek, Promien + 70, new Color(0.10f, 0.08f, 0.05f, 0.35f));
        for (int i = 0; i < L.Length; i++)
        {
            float kat = i * krok;
            var dir = new Vector2(Mathf.Sin(kat), -Mathf.Cos(kat));
            var p = srodek + dir * Promien;
            bool sel = i == Wybor;
            var wymiar = new Vector2(190, 46);
            var r = new Rect2(p - wymiar / 2, wymiar);
            DrawRect(r, sel ? new Color(0.93f, 0.84f, 0.55f, 0.97f) : new Color(0.84f, 0.79f, 0.66f, 0.88f));
            DrawRect(r, new Color(0.17f, 0.13f, 0.08f), false, 2);
            var tx = L[i].Nazwa;
            var sz = druk.GetStringSize(tx, HorizontalAlignment.Left, -1, 15);
            DrawString(druk, p + new Vector2(-sz.X / 2, 5), tx, HorizontalAlignment.Left, -1, 15, new Color(0.17f, 0.13f, 0.08f));
        }
        DrawArc(srodek, Martwa, 0, Mathf.Tau, 40, new Color(0.84f, 0.79f, 0.66f, 0.8f), 2);
        string opis = Wybor >= 0 ? L[Wybor].Opis : "ROZKAZY DLA BOTÓW — wychyl ku wybranemu i puść";
        var s2 = druk.GetStringSize(opis, HorizontalAlignment.Left, -1, 14);
        DrawString(druk, srodek + new Vector2(-s2.X / 2, Promien + 90), opis, HorizontalAlignment.Left, -1, 14, new Color(0.96f, 0.92f, 0.78f));
    }
}
