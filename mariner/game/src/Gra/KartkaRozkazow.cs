// Kartka pytań i rozkazów dla załogi pod Tab (do 2026-12-25 kołowe menu; przy ok. 60 pozycjach koło było nieczytelne).
// Trzy kolumny: stanowisko, pytania, rozkazy. Najechanie na stanowisko pokazuje jego pozycje. Dwa sposoby:
// trzymasz klawisz i puszczasz go nad pozycją, albo stukasz klawisz (kartka zostaje) i klikasz. Puszczenie obok, prawy przycisk albo drugie stuknięcie = zamknij.
// Wybór idzie do hosta (Siec.PolBot); wykonanie: Sim/BotyZalogi.Rozkaz.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class KartkaRozkazow : Control
{
    public bool Otwarte { get; private set; }
    /// <summary>Kto jest na stanowisku roli: „bot”, nick albo „pusto” (Gra/Boty.cs).</summary>
    public Func<int, string>? Obsada;
    public Vector2? Wymus;    // zrzuty: kursor na stałe (układ kartki)

    int rola = BotyRozkazy.RNawigator, wybor = -1, naRoli = -1;   // ostatnia rola zostaje do następnego otwarcia
    int klik = -1; bool zamknij;
    int[] pytania = Array.Empty<int>(), rozkazy = Array.Empty<int>();
    double czasRoli, odswiez;
    int pomin;                // klatki bez czytania kursora po przestawieniu na środek
    Font gruby = null!, zwykly = null!;
    StyleBoxTexture papier = null!;

    // układ kartki przy ekranie 900 px wysokości; większy ekran powiększa całość
    const float Szer = 980, Wys = 492, Brzeg = 22, Gora = 50, Naglowek = 28, Wiersz = 34, KolRol = 208, KolPoz = 348, Odstep = 16;
    const double ZwlokaRoli = 0.09;   // s: przejazd kursorem po skosie nad inną rolą jej nie przełącza
    static readonly Color Tusz = new(0.17f, 0.13f, 0.08f), Braz = new(0.42f, 0.33f, 0.18f), Zaznaczenie = new(0.80f, 0.62f, 0.25f, 0.55f), Linia = new(0.42f, 0.33f, 0.18f, 0.5f);

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);   // sam SetAnchorsPreset zostawia rozmiar 0 i kliknięcia omijają kartkę
        Visible = false;
        gruby = IkonyAlarmow.Maszyna(true); zwykly = IkonyAlarmow.Maszyna(false);
        papier = new StyleBoxTexture { Texture = GD.Load<Texture2D>("res://assets/hud/kartka.png") };
        papier.SetTextureMarginAll(14); papier.SetExpandMarginAll(8);
    }

    float Skala { get { var v = GetViewportRect().Size; return Mathf.Min(Mathf.Clamp(v.Y / 900, 0.7f, 2f), v.X / (Szer + 40)); } }
    Vector2 Rog => (GetViewportRect().Size - new Vector2(Szer, Wys) * Skala) / 2;

    public void Otworz(int naRole = -1)
    {
        Input.MouseMode = Input.MouseModeEnum.Visible;
        if (naRole >= 0) rola = naRole;
        UstawRole(rola);
        // kursor staje na bieżącej roli: w prawo są od razu jej pozycje
        Input.WarpMouse(Rog + (ProstokatRoli(rola).GetCenter() + new Vector2(60, 0)) * Skala);
        Otwarte = true; Visible = true; pomin = 2; klik = -1; zamknij = false; naRoli = -1;
        MouseFilter = MouseFilterEnum.Stop;   // klik w kartkę nie trafia w przełącznik pod nią
    }

    void UstawRole(int r)
    {
        rola = r; wybor = -1; czasRoli = 0;
        var l = BotyRozkazy.DlaRoli(r);
        pytania = Array.FindAll(l, i => BotyRozkazy.Wszystkie[i].Pytanie);
        pytania = [.. pytania, .. Array.FindAll(l, i => BotyRozkazy.Pyta(i) && !BotyRozkazy.Wszystkie[i].Pytanie)];   // raport ogólny na końcu
        rozkazy = Array.FindAll(l, i => !BotyRozkazy.Pyta(i));
        QueueRedraw();
    }

    /// <summary>Numer rozkazu pod kursorem (−1 = żaden).</summary>
    public int Wybor => wybor;
    /// <summary>Kliknięcie na kartce od ostatniego sprawdzenia: numer rozkazu albo −1; koniec = zamknąć bez wyboru.</summary>
    public int Klik(out bool koniec) { int k = klik; klik = -1; koniec = zamknij; zamknij = false; return k; }

    public void Zamknij()
    {
        Otwarte = false; Visible = false; wybor = -1; Wymus = null;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    static Rect2 ProstokatRoli(int i) => new(Brzeg, Gora + Naglowek + i * (Wiersz + 10), KolRol, Wiersz + 10);
    static Rect2 ProstokatPozycji(int kol, int i) => new(Brzeg + KolRol + Odstep + kol * (KolPoz + Odstep), Gora + Naglowek + i * Wiersz, KolPoz, Wiersz);

    static int PodKursorem(int ile, Func<int, Rect2> pr, Vector2 p) { for (int i = 0; i < ile; i++) if (pr(i).HasPoint(p)) return i; return -1; }

    int Pozycja(Vector2 p)
    {
        int i = PodKursorem(pytania.Length, k => ProstokatPozycji(0, k), p);
        if (i >= 0) return pytania[i];
        i = PodKursorem(rozkazy.Length, k => ProstokatPozycji(1, k), p);
        return i >= 0 ? rozkazy[i] : -1;
    }

    Vector2 Kursor => Wymus ?? (GetViewport().GetMousePosition() - Rog) / Skala;

    public override void _Process(double delta)
    {
        if (!Otwarte) return;
        if ((odswiez -= delta) <= 0) { odswiez = 0.5; QueueRedraw(); }   // obsada stanowisk może się zmienić
        if (pomin > 0) { pomin--; return; }
        var p = Kursor;
        int r = PodKursorem(BotyRozkazy.Role.Length, ProstokatRoli, p);
        czasRoli = r == naRoli ? czasRoli + delta : 0; naRoli = r;
        if (r >= 0 && r != rola && czasRoli > ZwlokaRoli) UstawRole(r);
        int w = Pozycja(p);
        if (w != wybor) { wybor = w; QueueRedraw(); }
    }

    public override void _GuiInput(InputEvent e)
    {
        if (!Otwarte || e is not InputEventMouseButton b) return;
        AcceptEvent();
        if (!b.Pressed) return;
        if (b.ButtonIndex == MouseButton.Right) { zamknij = true; return; }
        if (b.ButtonIndex != MouseButton.Left) return;
        var p = Kursor;
        int r = PodKursorem(BotyRozkazy.Role.Length, ProstokatRoli, p);
        if (r >= 0) UstawRole(r);
        else if (Pozycja(p) is >= 0 and var w) klik = w;
        else if (!new Rect2(0, 0, Szer, Wys).HasPoint(p)) zamknij = true;
    }

    void Napis(Font f, Vector2 p, string t, int rozm, Color k, float szer = -1, HorizontalAlignment wyr = HorizontalAlignment.Left)
    {   // za długi napis dostaje mniejszy druk zamiast obcięcia
        while (szer > 0 && rozm > 9 && f.GetStringSize(t, HorizontalAlignment.Left, -1, rozm).X > szer) rozm--;
        DrawString(f, p, t, wyr, szer, rozm, k);
    }

    public override void _Draw()
    {
        if (!Otwarte) return;
        DrawSetTransform(Rog, 0, Vector2.One * Skala);
        DrawStyleBox(papier, new Rect2(0, 0, Szer, Wys));
        Napis(gruby, new Vector2(Brzeg, 34), $"DO {BotyRozkazy.RoleDo[rola].ToUpper()}", 21, Tusz);
        Napis(zwykly, new Vector2(Szer - Brzeg - 560, 33), "puść Tab nad pozycją albo kliknij · prawy przycisk zamyka", 14, Braz, 560, HorizontalAlignment.Right);
        DrawLine(new Vector2(Brzeg, 45), new Vector2(Szer - Brzeg, 45), Linia, 1.5f);

        Napis(gruby, new Vector2(Brzeg + 8, Gora + 19), "STANOWISKO", 13, Braz);
        for (int i = 0; i < BotyRozkazy.Role.Length; i++)
        {
            var r = ProstokatRoli(i);
            if (i == rola) DrawRect(r, Zaznaczenie);
            Napis(gruby, r.Position + new Vector2(8, 20), BotyRozkazy.Role[i], 17, Tusz, KolRol - 14);
            Napis(zwykly, r.Position + new Vector2(8, 36), Obsada?.Invoke(i) ?? "", 13, Braz, KolRol - 14);
        }
        Kolumna(0, "ZAPYTAJ", pytania); Kolumna(1, "ROZKAŻ", rozkazy);

        float y = Wys - 44;
        DrawLine(new Vector2(Brzeg, y), new Vector2(Szer - Brzeg, y), Linia, 1.5f);
        Napis(zwykly, new Vector2(Brzeg, y + 25), wybor >= 0 ? BotyRozkazy.Wszystkie[wybor].Opis : "Najedź na stanowisko, potem na pytanie albo rozkaz.", 16, Tusz, Szer - 2 * Brzeg);
        DrawSetTransform(Vector2.Zero);
    }

    void Kolumna(int kol, string tytul, int[] pozycje)
    {
        var p0 = ProstokatPozycji(kol, 0).Position;
        DrawLine(p0 + new Vector2(-Odstep / 2, -Naglowek + 4), new Vector2(p0.X - Odstep / 2, Wys - 50), Linia, 1.5f);
        Napis(gruby, p0 + new Vector2(8, -9), tytul, 13, Braz);
        for (int i = 0; i < pozycje.Length; i++)
        {
            var r = ProstokatPozycji(kol, i);
            if (pozycje[i] == wybor) DrawRect(r, Zaznaczenie);
            Napis(gruby, r.Position + new Vector2(8, 23), BotyRozkazy.Wszystkie[pozycje[i]].Nazwa, 18, Tusz, KolPoz - 16);
        }
    }
}
