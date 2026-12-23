// Kołowe menu rozkazów dla botów, dwa poziomy: ROLA (strzelcy, radio, mechanik, nawigator, radar, 2. pilot, cała załoga),
// potem ROZKAZ tej roli. Trzymasz klawisz (kropka albo Num +): wychylasz kursor ku roli i dalej (poza pierścień) —
// koło zmienia się na rozkazy tej roli, kursor wraca na środek; wychylasz ku rozkazowi i puszczasz klawisz = rozkaz do hosta
// (Siec.PolBot). Puszczenie w środku (martwa strefa) = anuluj. Wykonanie: Sim/BotyZalogi.Rozkaz; koło nie zna stanu botów.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class KoloRozkazow : Control
{
    public bool Otwarte { get; private set; }
    public int Wybor { get; private set; } = -1;
    int rola = -1;            // −1 = poziom ról
    int[] rozkazy = Array.Empty<int>();
    public int? Wymus;        // zrzuty: wybór na stałe (--kolo=ROLA[,N])
    Vector2 srodek;
    int pomin;                // klatki bez czytania kursora po przestawieniu na środek
    Font druk = null!;
    const float Promien = 205, Martwa = 46, Przejscie = 150;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        Visible = false;
        druk = IkonyAlarmow.Maszyna(true);
    }

    public void Otworz(int naRoli = -1)
    {
        srodek = GetViewportRect().Size / 2;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Input.WarpMouse(srodek);
        Otwarte = true; Wybor = -1; Visible = true; pomin = 2;
        UstawRole(naRoli, false);
    }

    void UstawRole(int r, bool warp)
    {
        rola = r; rozkazy = r >= 0 ? BotyRozkazy.DlaRoli(r) : Array.Empty<int>(); Wybor = -1;
        if (warp) { Input.WarpMouse(srodek); pomin = 2; }
        QueueRedraw();
    }

    /// <summary>Zamyka koło i zwraca numer rozkazu z BotyRozkazy.Wszystkie (−1 = anulowano albo nie wybrano rozkazu).</summary>
    public int Zamknij()
    {
        int wynik = rola >= 0 && Wybor >= 0 && Wybor < rozkazy.Length ? rozkazy[Wybor] : -1;
        Otwarte = false; Visible = false; Wybor = -1; rola = -1; Wymus = null;
        return wynik;
    }

    public static int Wybierz(Vector2 odSrodka, int ile)
    {
        if (odSrodka.Length() < Martwa || ile <= 0) return -1;
        float kat = Mathf.Atan2(odSrodka.X, -odSrodka.Y);   // 0 = góra, w prawo dodatni
        float krok = Mathf.Tau / ile;
        return (int)Mathf.PosMod(Mathf.Round(kat / krok), ile);
    }

    int Ile => rola < 0 ? BotyRozkazy.Role.Length : rozkazy.Length;

    public override void _Process(double delta)
    {
        if (!Otwarte) return;
        if (Wymus is int wm) { if (Wybor != wm) { Wybor = wm; QueueRedraw(); } return; }
        if (pomin > 0) { pomin--; return; }
        var od = GetViewport().GetMousePosition() - srodek;
        int w = Wybierz(od, Ile);
        if (rola < 0 && w >= 0 && od.Length() > Przejscie) { UstawRole(w, true); return; }   // dalej niż pierścień = wejście w rolę
        if (w != Wybor) { Wybor = w; QueueRedraw(); }
    }

    public override void _Draw()
    {
        if (!Otwarte) return;
        int ile = Ile;
        float krok = Mathf.Tau / Math.Max(ile, 1);
        DrawCircle(srodek, Promien + 75, new Color(0.10f, 0.08f, 0.05f, 0.35f));
        for (int i = 0; i < ile; i++)
        {
            var dir = new Vector2(Mathf.Sin(i * krok), -Mathf.Cos(i * krok));
            var p = srodek + dir * Promien;
            bool sel = i == Wybor;
            var wymiar = new Vector2(rola < 0 ? 160 : 200, 46);
            var r = new Rect2(p - wymiar / 2, wymiar);
            DrawRect(r, sel ? new Color(0.93f, 0.84f, 0.55f, 0.97f) : new Color(0.84f, 0.79f, 0.66f, 0.88f));
            DrawRect(r, new Color(0.17f, 0.13f, 0.08f), false, 2);
            var tx = rola < 0 ? BotyRozkazy.Role[i] : BotyRozkazy.Wszystkie[rozkazy[i]].Nazwa;
            var sz = druk.GetStringSize(tx, HorizontalAlignment.Left, -1, 15);
            DrawString(druk, p + new Vector2(-sz.X / 2, 5), tx, HorizontalAlignment.Left, -1, 15, new Color(0.17f, 0.13f, 0.08f));
        }
        DrawArc(srodek, Martwa, 0, Mathf.Tau, 40, new Color(0.84f, 0.79f, 0.66f, 0.8f), 2);
        string tytul = rola < 0 ? "ROZKAZY DLA BOTÓW" : BotyRozkazy.Role[rola].ToUpper();
        var st = druk.GetStringSize(tytul, HorizontalAlignment.Left, -1, 14);
        DrawString(druk, srodek + new Vector2(-st.X / 2, 5), tytul, HorizontalAlignment.Left, -1, 14, new Color(0.96f, 0.92f, 0.78f));
        string opis = rola < 0 ? (Wybor >= 0 ? "wychyl dalej: rozkazy roli „" + BotyRozkazy.Role[Wybor] + "”" : "wychyl ku roli i dalej; puść w środku = anuluj")
                              : (Wybor >= 0 ? BotyRozkazy.Wszystkie[rozkazy[Wybor]].Opis : "wychyl ku rozkazowi i puść klawisz");
        var s2 = druk.GetStringSize(opis, HorizontalAlignment.Left, -1, 14);
        DrawString(druk, srodek + new Vector2(-s2.X / 2, Promien + 92), opis, HorizontalAlignment.Left, -1, 14, new Color(0.96f, 0.92f, 0.78f));
    }
}
