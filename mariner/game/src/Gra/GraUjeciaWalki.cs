// Ujęcia efektów walki do porównań „przed/po” (narzędzie, nie rozgrywka): jedno uruchomienie robi całą listę zrzutów.
// Flaga --ujecia_walki=plik.txt (razem z --solo --start=powietrze i silnikowym --fixed-fps 30). Wiersz pliku:
//   czas nazwa klucz=wartość …     czas = najwcześniejsza sekunda gry; zapis do katalogu pliku jako nazwa.png
//   kamera=oczy|zewn|wrog  orbita=yaw,pitch,odl  cel=x,y,z (punkt modelu)  stanowisko=turret_dorsal  patrz=yaw,pitch (od osi fotela)
//   fov=40  pora=22 (godzina)  ogien=0|1  klatki=2 (tyle kolejnych klatek)
//   zero=x,y,z[,odchylenie°]  pierwszy Zero leci w szyku w tym miejscu (m od naszego środka masy: + w prawo, w górę, do tyłu)
//   zero_fl=8  jego flagi (1 dymi, 2 pali się, 4 spada, 8 strzela, 16 paliwo)  wpadl=1  Zero wpada do wody 150 m przed nami
// Między ujęciami scena 3D nie jest rysowana (na karcie programowej klatka trwa sekundy), symulacja i cząstki liczą się dalej.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    sealed record Ujecie(double Czas, string Nazwa, Dictionary<string, string> P);
    readonly Queue<Ujecie> ujeciaW = new();
    string ujeciaKatalog = ""; int ujecieKlatkaW;
    const int UjecieRozgrzewka = 10;   // klatki 3D przed zapisem (ekspozycja, chmury i SSAO zbierają się z kilku klatek)

    void WczytajUjeciaWalki()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (!a.StartsWith("--ujecia_walki=")) continue;
            ujeciaKatalog = Path.GetDirectoryName(Path.GetFullPath(a["--ujecia_walki=".Length..]))!;
            foreach (var l in File.ReadAllLines(a["--ujecia_walki=".Length..]))
            {
                var p = l.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 2 || p[0].StartsWith('#')) continue;
                ujeciaW.Enqueue(new(double.Parse(p[0], CultureInfo.InvariantCulture), p[1], p[2..].Select(x => x.Split('=', 2)).ToDictionary(x => x[0], x => x[1])));
            }
        }
    }

    static float[] Liczby(string s) => s.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();

    void KrokUjecWalki()
    {
        if (ujeciaKatalog == "") return;
        if (ujeciaW.Count == 0) { GD.Print("UJECIA KONIEC"); ujeciaKatalog = ""; GetTree().Quit(); return; }
        var u = ujeciaW.Peek();
        if (ujecieKlatkaW == 0)
        {
            GetViewport().Disable3D = true;
            if (u.P.TryGetValue("ogien", out var og)) ogienTest = og == "1";
            if (u.P.TryGetValue("stanowisko", out var st) && siec.Gracze.ContainsKey(siec.MojeId)) { int f = KluczeFoteli.IndexOf(st); if (f >= 0 && MojFotel() != f) siec.ProsbaOFotel(f); }
            if (czasGry < u.Czas) return;
            string kam = u.P.GetValueOrDefault("kamera", "oczy");
            kameraZewn = kam != "oczy"; kameraWrog = kam == "wrog"; orbitaCel = null;
            if (u.P.TryGetValue("orbita", out var o)) { var v = Liczby(o); (orbitaYaw, orbitaPitch, orbitaOdl) = (v[0], v[1], v[2]); }
            if (u.P.TryGetValue("cel", out var c)) { var v = Liczby(c); orbitaCel = new W3(v[0], v[1], v[2]); }
            if (u.P.TryGetValue("pora", out var g)) sys.Zegar = double.Parse(g, CultureInfo.InvariantCulture) * 3600;
            fovZrzutu = u.P.TryGetValue("fov", out var fo) ? Liczby(fo)[0] : 0;
            GetViewport().Disable3D = false;
        }
        if (u.P.TryGetValue("patrz", out var pa)) { var v = Liczby(pa); ja.Yaw = v[0] + (MojFotel() is int mf && mf >= 0 ? KierFoteli[mf] : 0); ja.Pitch = v[1]; }
        int ile = u.P.TryGetValue("klatki", out var k) ? int.Parse(k) : 1, nr = ++ujecieKlatkaW - UjecieRozgrzewka;
        if (nr < 1) return;
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(ujeciaKatalog, u.Nazwa + (ile > 1 ? $"_{nr}" : "") + ".png"));
        if (nr < ile) return;
        GD.Print($"UJECIE {u.Nazwa} t={czasGry:F1} smug={strz.Smug} pociskow={strz.Pociskow}");
        ujeciaW.Dequeue(); ujecieKlatkaW = 0;
    }

    bool ujecieWpadl;
    /// <summary>Podstawia pierwszego Zero w telemetrii do rysowania (tylko obraz, symulacja bez zmian).</summary>
    float[] TelUjeciaWalki(float[] t, W3 poz, Kw q)
    {
        if (ujeciaW.Count == 0 || t.Length < Tel.Ile) return t;
        var u = ujeciaW.Peek();
        if (u.P.ContainsKey("wpadl") && !ujecieWpadl) { ujecieWpadl = true; var w = poz + q.Obroc(new W3(0, 0, -150)); walka.Wpadl(new W3(w.X, Ocean.Wysokosc(w.X, w.Z, 0), w.Z), poczatek); }
        if (!u.P.TryGetValue("zero", out var z)) return t;
        var v = Liczby(z);
        t = (float[])t.Clone();
        var p = poz + q.Obroc(new W3(v[0], v[1], v[2]));
        var kw = SamolotWizual.Kwat(q) * new Quaternion(Vector3.Up, Mathf.DegToRad(v.Length > 3 ? v[3] : 0));
        int b = Tel.Wr0;
        t[b + Tel.WrEtap] = (float)EtapWroga.Atak; t[b + Tel.WrX] = (float)p.X; t[b + Tel.WrY] = (float)p.Y; t[b + Tel.WrZ] = (float)p.Z;
        t[b + Tel.WrQW] = kw.W; t[b + Tel.WrQX] = kw.X; t[b + Tel.WrQY] = kw.Y; t[b + Tel.WrQZ] = kw.Z;
        t[b + Tel.WrFlagi] = u.P.TryGetValue("zero_fl", out var f) ? int.Parse(f) : 0;
        return t;
    }
}
