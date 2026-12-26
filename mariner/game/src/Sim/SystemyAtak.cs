// Atak na okręt z misji: ocena bomb (gdzie spadły względem celu) i wynik ataku. Liczy host.
// Wybuchy i uszkodzenia okrętu liczy SystemyUzbrojenie.cs; tu tylko zliczanie i meldunki. Rozkaz i etap: Misja.KrokAtaku.
using System;

namespace Mariner.Sim;

public partial class Systemy
{
    public int TrafieniaBomb => trafieniaBomb;
    public int TrafieniaWOkret => trafieniaBomb + trafieniaTorped;
    public int TrafieniaTorped => trafieniaTorped;
    public int BliskieBomby { get; private set; }          // wybuch do 15 m od burty (uszkadza okręt)
    public int MeldunkiWyniku;                             // depesze o wyniku ataku potwierdzone przez bazę
    public int ZrzuconeBomby => BombNaPoczatek - Bomby;
    public int ZrzuconeTorpedy { get { int n = 0; foreach (var t in Torpedy) if (t.Stan != 1) n++; return n; } }
    public bool BombyLeca => spadajace.Count > 0;
    /// <summary>Nie ma już czym atakować: komory puste, torpedy zrzucone, nic nie leci ani nie biegnie.</summary>
    public bool KoniecUzbrojenia => Bomby == 0 && spadajace.Count == 0 && Array.TrueForAll(Torpedy, t => t.Stan is 0 or 4);

    double pudloOdl = -1, pudloWzdluz, pudloWBok;          // najbliższa bomba zrzutu, który jeszcze spada
    bool zrzutTrafil;

    void AtakOdNowa() { BliskieBomby = 0; MeldunkiWyniku = 0; pudloOdl = -1; zrzutTrafil = false; }

    /// <summary>Bomba wpadła do wody albo w okręt; odlBurty ≤ 0 = trafienie. Ocena idzie po ostatniej bombie zrzutu.</summary>
    void OcenBombe(W3 gdzie, double odlBurty, W3 v)
    {
        if (odlBurty <= 0) zrzutTrafil = true;
        else
        {
            if (odlBurty < 15) BliskieBomby++;
            if (odlBurty < 2000 && (pudloOdl < 0 || odlBurty < pudloOdl))
            {
                double vg = Math.Max(1, Math.Sqrt(v.X * v.X + v.Z * v.Z)), ux = v.X / vg, uz = v.Z / vg;
                double dx = gdzie.X - Misja.CelX, dz = gdzie.Z - Misja.CelZ;
                pudloOdl = odlBurty; pudloWzdluz = dx * ux + dz * uz; pudloWBok = dx * -uz + dz * ux;   // + = za celem, + = na prawo
            }
        }
        if (spadajace.Count > 0 || seriaZostalo > 0) return;
        if (!zrzutTrafil && pudloOdl > 0)
        {
            string kier = (Math.Abs(pudloWzdluz) > 25 ? pudloWzdluz > 0 ? "za daleko" : "za krótko" : "")
                        + (Math.Abs(pudloWBok) > 25 ? (Math.Abs(pudloWzdluz) > 25 ? ", " : "") + (pudloWBok > 0 ? "na prawo" : "na lewo") : "");
            Meldunki.Add($"Bombardier: pudło, najbliższa bomba {pudloOdl:F0} m od burty{(kier == "" ? "" : $" ({kier})")}.{(Bomby > 0 ? $" Zostało bomb: {Bomby}, nowe podejście." : "")}");
        }
        pudloOdl = -1; zrzutTrafil = false;
    }
}
