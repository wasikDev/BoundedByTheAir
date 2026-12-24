// Drążek myszą w fotelu pilota: ` albo 8 włącza i wyłącza, mysz wychyla drążek, PPM stawia go na środku.
// Po chwili bez ruchu myszy drążek sam wraca na środek (Ustawienia: po ilu sekundach, 0 = nie wraca).
// Alt (trzymany) = rozglądanie i klikanie celownikiem na środku ekranu; drążek zostaje wtedy tam, gdzie był.
// Lornetka (B) zabiera mysz tak samo jak Alt.
// Kółko dalej przybliża. Działa też w kamerze zewnętrznej (Alt = obrót kamery). Położenie: Sim/DrazekMyszy.cs.
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    bool drazekWl;
    Vector2? drazekTest;   // zrzuty: --drazek=x,y włącza drążek myszą w tym położeniu
    WskaznikDrazka? wskaznikDrazka;
    ulong drazekOd;        // ms: zaraz po przechwyceniu kursora system potrafi zgłosić jeden duży skok myszy

    bool DrazekMyszy => drazekWl && MojFotel() is 0 or 1;
    /// <summary>Mysz rusza teraz drążkiem (bez Altu); klikanie i celowanie w przełączniki jest wtedy wyłączone.</summary>
    bool DrazekTrzyma => DrazekMyszy && !Input.IsKeyPressed(Key.Alt) && !lornetka;

    void DrazekKrok(double delta)
    {
        bool pilot = MojFotel() is 0 or 1;
        if (drazekTest is { } dt && pilot) { drazekWl = true; Wejscie.Drazek.Ustaw(dt.X, dt.Y); }
        else if (pilot && Sprawny() && !hud.MenuWidoczne && !hud.Pisze && Input.IsActionJustPressed("drazek_mysz"))
        {
            drazekWl = !drazekWl;
            Wejscie.Drazek.Srodek();
            if (drazekWl) meldunki.Add(("Drążek myszą: PPM środek, Alt rozglądanie, 8 wyłącz.", czasGry));   // wyłączenie widać: znika wskaźnik
        }
        if (!pilot) drazekWl = false;                       // wstał: po powrocie na fotel znów zwykły kursor
        if (!drazekWl || !Sprawny()) Wejscie.Drazek.Srodek();
        if (drazekTest == null) Wejscie.Drazek.Krok(delta, Ustawienia.D.PowrotDrazka, Input.IsKeyPressed(Key.Alt) || lornetka);
        if (Input.MouseMode != Input.MouseModeEnum.Captured) drazekOd = Time.GetTicksMsec() + 60;

        if (wskaznikDrazka == null) { wskaznikDrazka = new WskaznikDrazka { Name = "WskaznikDrazka" }; hud.AddChild(wskaznikDrazka); hud.MoveChild(wskaznikDrazka, 0); }
        wskaznikDrazka.Visible = DrazekMyszy && !hud.Czysty && !hud.MenuWidoczne;
        if (wskaznikDrazka.Visible) wskaznikDrazka.Pokaz(Wejscie.Drazek, mojeStery, !DrazekTrzyma);
    }

    /// <summary>Mysz w trybie drążka; true = zdarzenie obsłużone.</summary>
    bool DrazekWejscie(InputEvent e)
    {
        if (!DrazekTrzyma || przeciagany >= 0 || Input.MouseMode != Input.MouseModeEnum.Captured) return false;
        if (e is InputEventMouseMotion mm)
        {
            if (Sprawny() && Time.GetTicksMsec() >= drazekOd) Wejscie.Drazek.Rusz(mm.Relative.X, mm.Relative.Y, Ustawienia.D.CzuloscDrazka, Ustawienia.D.OdwrocDrazek);
            return true;
        }
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } b)
        {
            if (b.ButtonIndex == MouseButton.Right) Wejscie.Drazek.Srodek();
            return true;
        }
        return false;   // kółko, środkowy i puszczenie przycisków idą zwykłą drogą
    }
}

/// <summary>Mały wskaźnik na dole ekranu: kropka = ręka na myszy, kółko = drążek, który za nią dochodzi.</summary>
public partial class WskaznikDrazka : Control
{
    const float Bok = 92;
    Vector2 reka, ster;
    bool wolna;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AnchorLeft = AnchorRight = 0.5f; AnchorTop = AnchorBottom = 1;
        OffsetLeft = -Bok / 2; OffsetRight = Bok / 2; OffsetTop = -92 - Bok; OffsetBottom = -92;   // między meldunkami (−190) a podpowiedzią (−80)
    }

    public void Pokaz(DrazekMyszy d, Sterowanie s, bool altem)
    {
        reka = new Vector2((float)d.Przechylenie, (float)d.Pochylenie);
        ster = new Vector2((float)s.Przechylenie, (float)s.Pochylenie);
        wolna = altem;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var c = Size / 2;
        float r = Bok / 2 - 7;
        var linia = new Color(0.92f, 1f, 0.88f, wolna ? 0.25f : 0.5f);
        var jasny = linia with { A = wolna ? 0.45f : 0.95f };
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.05f, 0.06f, 0.05f, 0.35f));
        DrawRect(new Rect2(Vector2.Zero, Size), linia, false, 1);
        DrawLine(c - new Vector2(r, 0), c + new Vector2(r, 0), linia, 1);
        DrawLine(c - new Vector2(0, r), c + new Vector2(0, r), linia, 1);
        DrawArc(c + ster * r, 6, 0, Mathf.Tau, 24, jasny, 1.5f, true);
        DrawCircle(c + reka * r, 3, jasny);
    }
}
