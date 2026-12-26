// Próba rzucenia załogantem (zrzuty): --rzut=gx,gz,czas razem z --poz=, --patrz= i --zrzut=katalog/x.png (najlepiej z --fixed-fps 20).
// Po --czekaj= s szarpie samolotem (gx w prawo, gz do tyłu, w g) i zapisuje na zmianę klatkę z oczu gracza (oczy_…)
// i z boku z miejsca --rzut_obok=x,h,s, na postać liczoną tak jak u innych graczy (obok_…).
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    float[]? rzutProba; Vector3 rzutObok = new(0, 2.6f, 15.4f);
    double rzutT = -1; int rzutKlatka = -1; bool rzutRysuj;
    static readonly double[] ChwileRzutu = { 0, 0.2, 0.35, 0.5, 0.7, 1.0, 1.5, 1.9, 2.3 };   // s od szarpnięcia; po dwie klatki
    bool RzutZBoku => rzutKlatka >= 0 && rzutKlatka % 2 == 1;

    void FlagaRzutu(string a)
    {
        if (a.StartsWith("--rzut=")) { var p = a[7..].Split(','); rzutProba = new[] { Lf(p[0]), Lf(p[1]), Lf(p[2]) }; }
        else if (a.StartsWith("--rzut_obok=")) { var p = a[12..].Split(','); rzutObok = new Vector3(Lf(p[0]), Lf(p[1]), Lf(p[2])); }
    }

    /// <summary>Dodatkowe odczuwane g w tej klatce próby, m/s².</summary>
    W3 SzarpniecieProby() => rzutProba is { } r && rzutT >= 0 && rzutT < r[2] ? new W3(r[0] * Jedn.G, 0, r[1] * Jedn.G) : W3.Zero;

    void KrokProbyRzutu(double dt)
    {
        if (rzutProba == null) return;
        // rysuje tylko zapisywane klatki: bez karty graficznej każda trwa sekundy
        if (czasGry < czekaj) { RenderingServer.RenderLoopEnabled = false; return; }
        if (rzutKlatka >= 0 && rzutRysuj)
        {   // obraz poprzedniej klatki
            string plik = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(zrzut) ?? ".", $"{(RzutZBoku ? "obok" : "oczy")}_{rzutT:F2}.jpg");
            GetViewport().GetTexture().GetImage().SaveJpg(plik, 0.85f);
            GD.Print($"RZUT {rzutT:F2} {postawa.S} poz {ja.Poz} oczy {OczyModel()} obniżenie {postawa.ObnizenieOczu:F2}");
        }
        rzutT = rzutT < 0 ? 0 : rzutT + dt; rzutKlatka++;
        if (rzutT > ChwileRzutu[^1] + 0.2) { RenderingServer.RenderLoopEnabled = true; GetTree().Quit(); return; }
        rzutRysuj = Array.Exists(ChwileRzutu, c => rzutT >= c - 1e-6 && rzutT < c + 2 * dt - 1e-6);
        RenderingServer.RenderLoopEnabled = rzutRysuj;
        if (awatarTest == null) { awatarTest = ZrobAwatar("test"); wnetrze.AddChild(awatarTest); }
        awatarTest.Visible = RzutZBoku;
        if (!RagdollAwatara(awatarTest, (byte)postawa.S, ja.Poz, V3(postawa.Srodek), ja.Yaw))
        {
            UstawAwatar(awatarTest, -1, ja.Poz, ja.Yaw, 0, true, Mathf.Max(0.9f, OczyAwatara(ja.Poz) - (float)postawa.ObnizenieOczu));
            WstajeAwatar(awatarTest, -1);
        }
    }

    /// <summary>Kamera z boku patrzy na rzucanego; null = zwykły widok z oczu.</summary>
    (Vector3 Oko, Basis Patrz)? KameraObokRzutu()
    {
        if (!RzutZBoku) return null;
        var cel = postawa.S is PostawaZalogi.Stan.Stoi or PostawaZalogi.Stan.Upadl ? ja.Poz + new Vector3(0, 0.7f, 0) : V3(postawa.Srodek);
        return (rzutObok, Basis.LookingAt(cel - rzutObok, Vector3.Up));
    }
}
