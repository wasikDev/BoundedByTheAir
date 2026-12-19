// Celownik bombowy bombardiera (2026-12-19): B przy stanowisku bombardiera (fotel „bombardier” w dziobie) przełącza widok
// przez celownik — okular pod dziobem, patrzy w dół i do przodu, ustabilizowany do horyzontu i kursu.
// Mysz przesuwa linię celowania, LPM zaznacza cel na wodzie (host: Systemy.UstawCelownik), PPM kasuje, kółko powiększa.
// Z zaznaczonym celem celownik sam go śledzi (linia celowania na cel), resztę liczy host (Sim/SystemyPulpit.cs).
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    PulpitEkran pulpitEkran = null!;
    bool celownikWidok;
    float celAz, celDep = 0.6f, celFov = 14f;
    W3 celKamSw, celPoz; Vector3 celKier;
    static readonly W3 OkularCelownika = new(0, 0.33, 1.75);   // pod stępką, przy oknie bombardiera (stacja kadłuba z 1,75 m: stępka 0,37 m)

    void CelownikPrzelacz()
    {
        bool moze = MojKlucz() == "bombardier" && !Zewnatrz;
        if (!moze) { celownikWidok = false; return; }
        if (Input.IsActionJustPressed("namiar_dz") && !hud.MenuWidoczne && !hud.Pisze && !mapa.Visible) celownikWidok = !celownikWidok;
    }

    void CelownikKamera(ref W3 kamSw, ref Basis kamBaza, W3 poz, Kw q, float[] tel)
    {
        if (!celownikWidok) return;
        kamSw = poz + q.Obroc(OkularCelownika - sim.SrodekMasyModelu);
        var przod = new Basis(SamolotWizual.Kwat(q)) * Vector3.Forward;
        przod.Y = 0;
        przod = przod.LengthSquared() < 1e-4f ? Vector3.Forward : przod.Normalized();
        Vector3 kier;
        bool maCel = tel.Length >= Tel.Ile && ((int)tel[Tel.Celownik] & Tel.CelMa) != 0;
        if (maCel)
        {
            var d = new Vector3((float)(tel[Tel.CelownikX] - kamSw.X), (float)(0 - kamSw.Y), (float)(tel[Tel.CelownikZ] - kamSw.Z));
            kier = d.Normalized();
        }
        else kier = (przod.Rotated(Vector3.Up, celAz) * Mathf.Cos(celDep) + Vector3.Down * Mathf.Sin(celDep)).Normalized();
        var gora = Mathf.Abs(kier.Y) > 0.98f ? przod : Vector3.Up;
        kamBaza = Basis.LookingAt(kier, gora);
        celKamSw = kamSw; celKier = kier; celPoz = poz;
    }

    /// <summary>Mysz w widoku celownika; true = zdarzenie obsłużone.</summary>
    bool CelownikWejscie(InputEvent e)
    {
        if (!celownikWidok) return false;
        if (e is InputEventMouseMotion mm && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            float czul = 0.0025f * celFov / 40f * (float)Ustawienia.D.CzuloscMyszy;
            celAz = Mathf.Clamp(celAz - mm.Relative.X * czul, -0.7f, 0.7f);
            celDep = Mathf.Clamp(celDep + mm.Relative.Y * czul * (Ustawienia.D.OdwrocY ? -1 : 1), 0.05f, 1.45f);
            return true;
        }
        if (e is InputEventMouseButton kb && kb.Pressed)
        {
            switch (kb.ButtonIndex)
            {
                case MouseButton.Left:
                    if (celKier.Y < -0.01f)
                    {
                        double t = -celKamSw.Y / celKier.Y;
                        double x = celKamSw.X + celKier.X * t, z = celKamSw.Z + celKier.Z * t;
                        siec.WyslijPolecenie(Siec.PolCelownik, Systemy.KodujCel(x - celPoz.X, z - celPoz.Z));
                    }
                    return true;
                case MouseButton.Right: siec.WyslijPolecenie(Siec.PolCelownik, -1); return true;
                case MouseButton.WheelUp: celFov = Mathf.Max(4f, celFov * 0.85f); return true;
                case MouseButton.WheelDown: celFov = Mathf.Min(40f, celFov / 0.85f); return true;
            }
        }
        return false;
    }
}
