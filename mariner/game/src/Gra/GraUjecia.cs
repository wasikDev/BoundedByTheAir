// Zrzuty wielu stanowisk w jednym uruchomieniu (przeglądy wyglądu): --ujecia=plik.txt razem z --solo i --zrzut=katalog/x.png.
// Wiersz: nazwa stanowisko yaw pitch fov [dx dy dz] [ID:wartość,…]; kąty w radianach względem kierunku fotela, przesunięcie oczu w metrach
// w układzie modelu, elementy kabiny jak w --kabina=. Stanowisko „-” = bez zmiany fotela, „@x,h,s” = oczy w punkcie modelu. Wiersze z # pomijane.
using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    readonly List<string[]> ujecia = new();
    int ujecieNr = -1, ujecieKlatki;
    double ujecieCzas;
    const int UjecieKlatek = 5;      // tyle klatek po zmianie widoku: wskazówki, cienie, wygładzanie krawędzi
    const double UjecieSekund = 0.6; // i co najmniej tyle czasu gry: adaptacja oka

    void WczytajUjecia(string plik)
    {
        foreach (var w in System.IO.File.ReadAllLines(plik))
            if (w.Trim() is { Length: > 0 } t && t[0] != '#') ujecia.Add(t.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    static float Lf(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    /// <summary>Kolejne ujęcia; false = lista skończona albo jej nie ma.</summary>
    bool KrokUjec(double delta)
    {
        if (ujecia.Count == 0 || zrzut == "" || czasGry < czekaj) return ujecia.Count > 0;
        ujecieKlatki++; ujecieCzas += delta;
        if (ujecieNr >= 0 && (ujecieKlatki < UjecieKlatek || ujecieCzas < UjecieSekund)) return true;
        if (ujecieNr >= 0)
        {
            string plik = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(zrzut) ?? ".", ujecia[ujecieNr][0] + ".png");
            GetViewport().GetTexture().GetImage().SavePng(plik);
            GD.Print($"UJECIE {plik} fotel={MojFotel()}");
        }
        if (++ujecieNr >= ujecia.Count) return false;
        var u = ujecia[ujecieNr];
        ujecieKlatki = 0; ujecieCzas = 0;
        int f = KluczeFoteli.IndexOf(u[1]);
        ujecieOczy = null;
        if (u[1][0] == '@')   // dowolne miejsce: oczy w punkcie modelu x,h,s, kąty względem dziobu
        {
            var o = u[1][1..].Split(',');
            ujecieOczy = new Vector3(Lf(o[0]), Lf(o[1]), Lf(o[2]));
            if (MojFotel() >= 0) siec.ProsbaOFotel(-1);
            ja.Poz = ujecieOczy.Value - new Vector3(0, Oczy, 0);
        }
        else if (f >= 0 && f != MojFotel()) siec.ProsbaOFotel(f);
        if (f < 0 && ujecieOczy == null) f = MojFotel();
        ja.Yaw = (f >= 0 ? KierFoteli[f] : 0) + Lf(u[2]); ja.Pitch = Lf(u[3]);
        fovZrzutu = Lf(u[4]);
        ujeciePrzes = u.Length > 7 ? new Vector3(Lf(u[5]), Lf(u[6]), Lf(u[7])) : Vector3.Zero;
        if (u.Length > 8)
            foreach (var kv in u[8].Split(','))
                if (kv.StartsWith("MAPA:")) mapa.Otworz(kv[5] == '1');   // arkusz nawigatora
                else if (kv.StartsWith("KURS:")) boty.KursOdNawigatora(Nawigowanie.Pakuj(Lf(kv[5..]), 43, 18, Nawigowanie.Cel.Sektor), sim, sys);
                else if (kv.Split(':') is { Length: 2 } p && Kabina.Jest(p[0])) UstawElement(Kabina.I(p[0]), Lf(p[1]));
        return true;
    }

    Vector3 ujeciePrzes;
    Vector3? ujecieOczy;
}
