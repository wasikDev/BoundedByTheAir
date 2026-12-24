// Woda pod dziobem i na szybach, wspólne dla kotwicy, kołowania, rozbiegu i wodowania: dziób wbija się w falę (Sim/NurekDziobu) albo
// dno uderza o falę (Drgania.Dno), z tego jest klaśnięcie, chlust na szyby i jego dźwięk. Tylko obraz i dźwięk, z migawki, bez ruchu w sieci.
// ZGADNIĘTE: od jakiej prędkości bryzg sięga szyb, jego siła, opóźnienie i czas spływania.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    readonly NurekDziobu nurek = new();
    readonly Random losWody = new(29);
    readonly Vector4[] chlusty = new Vector4[3];   // wiek [s] (ujemny = woda jeszcze leci), siła 0..1, ziarno, strona −1..1
    int chlustNr; double odChlustu = 9, nastepnyChlust = 1;
    double? chlustProba;                           // ujęcia: pierwszy chlust stoi w tym wieku

    void WodaKlatka(float[] tel, W3 poz, Kw q, double czas, double dt)
    {
        for (int i = 0; i < chlusty.Length; i++) if (chlustProba == null || i > 0) chlusty[i].X += (float)dt;
        odChlustu += dt;
        bool naWodzie = tel[Tel.NaWodzie] > 0.5f;
        double kt = tel[Tel.PoWodzie];
        double kil = 0; foreach (var st in geo.Kadlub.Stacje) if (st.Z <= NurekDziobu.Stacja) kil = st.Kil;
        var d = poz + q.Obroc(new W3(0, kil, NurekDziobu.Stacja) - sim.SrodekMasyModelu);
        nurek.Krok(dt, naWodzie ? Ocean.Wysokosc(d.X, d.Z, czas) - d.Y : -1);
        if (nurek.Nowe > 0 && kt < 14) dzwiek.KlasniecieFali((float)Math.Clamp((nurek.Nowe - 0.3) / 1.2, 0, 1), !KameraPoza);

        // na szyby: wbity dziób od ok. 8 kt (w silnym wietrze bryzg niesie go do kabiny już na kotwicy), uderzenia dna do prędkości oderwania
        double sila = 0;
        if (nurek.Nowe > 0) sila = Math.Min(1, 0.55 * nurek.Nowe) * Jedn.Smooth(6, 22, Math.Max(kt, 0.55 * tel[Tel.Ias]));
        if (Drgania.Dno.Nowe is > 0.2 and var ud) sila = Math.Max(sila, Math.Min(1, 0.3 + 0.7 * ud) * (1 - 0.6 * Jedn.Smooth(45, 75, kt)));
        // garb oporu (ok. 20–40 kt): bryzg spod dziobu bije w kabinę raz po raz także na małej fali
        if (naWodzie && odChlustu > nastepnyChlust) { sila = Math.Max(sila, (0.35 + 0.35 * losWody.NextDouble()) * Jedn.Smooth(14, 22, kt) * (1 - Jedn.Smooth(36, 46, kt))); nastepnyChlust = 0.9 + losWody.NextDouble(); }
        if (sila > 0.15 && odChlustu > 0.45 && chlustProba == null) Chlust((float)sila, tel);

        // dźwięk w chwili, gdy woda dolatuje; słychać ją w kabinie pilotów i u bombardiera
        foreach (var c in chlusty)
            if (c.Y > 0 && c.X >= 0 && c.X < (float)dt && !KameraPoza && OczyModel().Z < 6.5f) dzwiek.ChlustNaSzyby(c.Y);
        SamolotWizual.UstawChlusty(chlusty);
    }

    void Chlust(float sila, float[] tel)
    {
        odChlustu = 0;
        if (rozbiegKt != null) GD.Print($"ROZBIEG chlust {sila:F2} przy {tel[Tel.PoWodzie]:F0} kt");
        float strona = Mathf.Clamp((float)losWody.NextDouble() * 1.6f - 0.8f + 2f * tel[Tel.Prze], -1, 1);
        chlusty[chlustNr++ % chlusty.Length] = new Vector4(-0.22f, sila, (float)losWody.NextDouble() * 50, strona);   // 0,22 s lotu od dziobu do szyb
    }
}
