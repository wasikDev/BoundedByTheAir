// Próba chodzenia bez człowieka: --proba_chodu wstaje z fotela, idzie, zatrzymuje się i siada prawdziwymi klawiszami, wypisuje
// największy skok oczu i obrotu kamery w jednej klatce każdego etapu. Uruchamiać: --headless --fixed-fps 60 … -- --solo --start=powietrze --fotel --proba_chodu
using System;
using Godot;

namespace Mariner.Gra;

public partial class Gra
{
    static readonly bool probaChodu = Array.IndexOf(OS.GetCmdlineUserArgs(), "--proba_chodu") >= 0;
    static readonly (double Do, string Co, string[] Klawisze)[] EtapyChodu =
    {
        (4, "siedzi", Array.Empty<string>()), (5, "wstaje", new[] { "usiadz" }), (6, "do tyłu obok fotela", new[] { "ster_gora" }),
        (7.5, "w prawo na oś", new[] { "ster_prawo" }), (11.5, "do tyłu po pokładzie", new[] { "ster_gora" }), (12.5, "stoi", Array.Empty<string>()),
        (15, "do przodu", new[] { "ster_dol" }), (16, "siada", new[] { "usiadz" }), (17.5, "siedzi znowu", Array.Empty<string>()),
    };
    int chodEtap; bool chodStart; float chodSkok, chodObrot; Vector3 chodOczy, chodPoz0; Quaternion chodPatrz;

    /// <summary>Przed RuchGracza: mierzy oczy z poprzedniej klatki, a wciśnięcia działają jeszcze w tej (IsActionJustPressed).</summary>
    void KrokProbyChodu()
    {
        if (!probaChodu || chodEtap >= EtapyChodu.Length || czasGry < 3) return;
        var o = oczyKlatki;
        var p = Quaternion.FromEuler(new Vector3(ja.Pitch, ja.Yaw, 0)) * PatrzSiadania();
        if (chodPatrz != default) { chodSkok = Math.Max(chodSkok, o.DistanceTo(chodOczy)); chodObrot = Math.Max(chodObrot, Mathf.RadToDeg(p.Normalized().AngleTo(chodPatrz.Normalized()))); }
        else chodPoz0 = ja.Poz;
        chodOczy = o; chodPatrz = p;
        var (koniec, co, klawisze) = EtapyChodu[chodEtap];
        if (!chodStart) { chodStart = true; foreach (var k in klawisze) Input.ActionPress(k); }
        if (czasGry < koniec) return;
        foreach (var k in klawisze) Input.ActionRelease(k);
        GD.Print($"CHOD {co}: fotel {MojFotel()}, stopy {ja.Poz}, droga {ja.Poz.DistanceTo(chodPoz0):F2} m, skok oczu na klatkę {chodSkok * 100:F1} cm, obrót {chodObrot:F1}°, chód ×{bujanie.Mnoznik:F2}, niepokój {bujanie.Niepokoj:F2}, bujanie oczu {BujanieOczu().Length() * 100:F1} cm");
        chodEtap++; chodStart = false; chodSkok = chodObrot = 0; chodPoz0 = ja.Poz;
        if (chodEtap == EtapyChodu.Length) GetTree().Quit();
    }
}
