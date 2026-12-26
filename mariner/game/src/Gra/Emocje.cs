// Emocje załogi — część Godota (logika w Sim/EmocjeZalogi.cs, liczy host; nastrój i strach każdego idą w pozach, 1 bajt).
// Boty: postawa (pochylony, chowa głowę, rozgląda się, drży), dopisek przy podpisie i na kartce pod Tab.
// Gracz: tylko objawy — serce (RanyEkran), szybszy oddech i lekkie drżenie rąk; stery i celowanie z km bez zmian. Wyłącza je
// Ustawienia > Komfort i napisy. Kąty i progi zgadnięte.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    int nastrojTest = -1;   // --nastroj=0..6 (zrzuty): wszystkie boty w tym nastroju; 6 = zastygł

    /// <summary>Host, raz przy starcie: skąd emocje wiedzą, kto gdzie jest i ilu jest rannych.</summary>
    void EmocjePrzygotuj()
    {
        var e = boty.Emocje;
        e.Miejsce = st => siec.Boty.TryGetValue(KluczeFoteli.IndexOf(st), out var b) ? SrodekTulowia(b) : null;
        e.MiejsceGracza = id => siec.Gracze.TryGetValue(id, out var g) ? SrodekTulowia(g) : null;
        e.KtosObok = st =>
        {
            if (!siec.Boty.TryGetValue(KluczeFoteli.IndexOf(st), out var b)) return false;
            foreach (var g in siec.Gracze.Values) if (g.Sprawny && (SrodekTulowia(g) - SrodekTulowia(b)).Dl < 1.5) return true;
            return false;
        };
        e.StanLudzi = () =>
        {
            int r = 0, n = 0, z = 0;
            foreach (var g in siec.Gracze.Values) { if (g.Zdr.Zabity) z++; else if (g.Zdr.Nieprzytomny) n++; else if (g.Rana > 0) r++; }
            return (r, n, z);
        };
        boty.Gracze = () => siec.Gracze.Keys;
    }

    static W3 SrodekTulowia(InfoGracza g) { var t = Tulow(g); return new W3(t.X, t.Y, t.Z); }

    /// <summary>Host, po kroku botów: bajty do sieci i postaci.</summary>
    void EmocjeDoSieci()
    {
        foreach (var (f, b) in siec.Boty) b.Emocja = nastrojTest >= 0 ? (byte)(nastrojTest | 27 << 3) : boty.Emocje.Kto(KluczeFoteli[f]).Pakuj();
        foreach (var (id, g) in siec.Gracze) if (boty.Emocje.Gracze.TryGetValue(id, out var e)) g.Emocja = e.Pakuj();
    }

    /// <summary>Dopisek o nastroju bota; pusty, gdy spokojny.</summary>
    static string OpisNastroju(byte emocja) => Emocje.CzyZastygl(emocja) ? "zastygł"
        : Emocje.Rozpakuj(emocja).Nastroj is var n && n != Nastroj.Spokojny ? Emocje.Nazwy[(int)n] : "";

    // ---------------- postawa bota (po UstawAwatar, które co klatkę ustawia węzły od nowa) ----------------
    void PozaEmocji(Node3D a, InfoGracza g)
    {
        if (g.Id >= 0) return;
        var (nastroj, strach) = Emocje.Rozpakuj(g.Emocja);
        bool zastygl = Emocje.CzyZastygl(g.Emocja);
        if (!zastygl && nastroj is Nastroj.Spokojny) return;
        int f = (int)(-100 - g.Id);
        bool strzelec = BronBota.ContainsKey(KluczeFoteli[f]);
        float t = (float)czasGry + f * 1.7f;   // każdy w swoim rytmie
        float s = Mathf.Clamp(((float)strach - 0.2f) / 0.6f, 0, 1);
        float sklon = 0, glowaX = 0, glowaY = 0, drga = 0;
        if (zastygl) { sklon = 0.36f; glowaX = -0.60f; drga = 0.010f; }
        else if (nastroj == Nastroj.Przybity) { sklon = 0.10f; glowaX = -0.30f; }
        else if (nastroj == Nastroj.Zaciety) { sklon = 0.12f * s; glowaX = 0.08f; }
        else
        {   // kuli się i co kilka sekund ogląda się w bok, tym częściej, im bardziej się boi
            sklon = 0.24f * s; glowaX = -0.18f * s; drga = 0.006f * s;
            float w = Mathf.Sin(t * (0.5f + 0.7f * s)) + 0.6f * Mathf.Sin(t * 1.31f);
            glowaY = 0.75f * s * Mathf.SmoothStep(0.5f, 1.1f, Mathf.Abs(w)) * Mathf.Sign(w);
        }
        float dr = drga * (Mathf.Sin(t * 41) + 0.6f * Mathf.Sin(t * 57));
        // strzelec ma głowę przy celowniku, a pilot tułów ustawiony do wolantu: tym nie ruszamy
        if (!strzelec && g.Fotel is not (0 or 1) && a.GetNodeOrNull<Node3D>("Biodra") is Node3D bi) bi.RotateX(-sklon + dr);
        if (a.GetNodeOrNull<Node3D>("Biodra/Glowa") is not Node3D gl) return;
        if (strzelec) { if (zastygl) gl.Rotation += new Vector3(-0.35f + dr, 0, 0); return; }
        gl.Rotation = new Vector3(Mathf.Clamp(gl.Rotation.X + glowaX + dr, -0.9f, 1.4f), Mathf.Clamp(gl.Rotation.Y + glowaY, -1.3f, 1.3f), 0);
    }

    // ---------------- objawy u gracza ----------------
    double oddechStrachu;
    /// <summary>Strach gracza 0..1 do pokazania objawów; 0, gdy wyłączone, nieprzytomny albo patrzy z zewnątrz.</summary>
    double MojStrach() => !Ustawienia.D.ObjawyStresu || Zewnatrz || !Sprawny() || !siec.Gracze.TryGetValue(siec.MojeId, out var g) ? 0 : Emocje.Rozpakuj(g.Emocja).Strach;

    /// <summary>Drżenie rąk od strachu, rad (do DrzenieRany); przy km i sterach zero, żeby nie psuło celowania.</summary>
    float DrzenieStrachu()
    {
        if (MojFotel() is var f and >= 0 && (f <= 1 || BronBota.ContainsKey(KluczeFoteli[f]))) return 0;
        return 0.0018f * (float)Math.Clamp((MojStrach() - 0.45) / 0.4, 0, 1);
    }

    void OddechStrachu(double dt)
    {
        double s = MojStrach();
        oddechStrachu -= dt;
        if (s < 0.6 || oddechStrachu > 0) return;
        dzwiek.Efekt("oddech_przeciazenie", 0.10 + 0.25 * (s - 0.6) / 0.4);
        oddechStrachu = 13 - 7 * s;
    }
}
