// Apteczki w samolocie (od 2026-12-26): trzy zestawy na wieszakach. R bierze najbliższy (też od nieprzytomnego) i odwiesza, niesiony wisi na biodrze
// i nie przeszkadza w chodzeniu ani siedzeniu. J z apteczką otwiera ją (KartkaApteczki.cs) przy rannym obok albo dla siebie.
// Bez apteczki każdy ma jeden opatrunek osobisty (Rany.PierwszaPomoc). Stan zestawów prowadzi host i rozsyła w liście graczy (Siec.WyslijListe).
// Zgadnięte: miejsca wieszaków poza pierwszym (Z1 poz. 129: prawa strona pokładu lotniczego przy mechaniku) i ich liczba.
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    // środek dołu torby (układ modelu), obrót wokół pionu (przód torby = +Z przed obrotem), podłoga pod nią, gdzie to jest
    static readonly (Vector3 P, float Obrot, float Podloga, string Gdzie)[] Wieszaki =
    {
        (new(1.03f, 3.17f, 6.28f), -Mathf.Pi / 2, 2.25f, "pokład lotniczy, prawa burta przy mechaniku"),
        (new(-1.09f, 2.35f, 13.00f), Mathf.Pi / 2, 1.05f, "przedział strzelców, lewa burta"),
        (new(0.75f, 1.60f, 2.90f), 0, 0.75f, "kuchnia, przednia gródź"),
    };
    const float ZasiegWieszaka = 1.1f;
    const int PolOdwies = 100;      // argument PolApteczka; 0–2 = weź ten zestaw
    static PackedScene? modelApteczki;
    readonly Node3D?[] apteczkaNaWieszaku = new Node3D?[Apteczka.Zestawow];

    Apteczka? MojaApteczka() => ApteczkaGracza(siec.MojeId);
    Apteczka? ApteczkaGracza(long id) { foreach (var a in siec.Apteczki) if (a.Kto == id) return a; return null; }

    static bool PrzyWieszaku(Vector3 p, int w, float zas) => Mathf.Abs(p.Y - Wieszaki[w].Podloga) < 0.6f && new Vector2(p.X - Wieszaki[w].P.X, p.Z - Wieszaki[w].P.Z).Length() < zas;

    /// <summary>Zestaw do wzięcia w zasięgu: na wieszaku albo przy nieprzytomnym; −1 = żaden.</summary>
    int ApteczkaObok(Vector3 p, float zas)
    {
        for (int i = 0; i < siec.Apteczki.Length; i++)
        {
            var a = siec.Apteczki[i];
            if (a.Kto == 0 ? PrzyWieszaku(p, a.Wieszak, zas) : siec.Gracze.TryGetValue(a.Kto, out var g) && !g.Sprawny && new Vector2(g.Poz.X - p.X, g.Poz.Z - p.Z).Length() < zas && Mathf.Abs(Tulow(g).Y - p.Y) < 2) return i;
        }
        return -1;
    }

    int WolnyWieszak(Vector3 p, float zas)
    {
        for (int w = 0; w < Wieszaki.Length; w++) if (PrzyWieszaku(p, w, zas) && !siec.WieszakZajety(w)) return w;
        return -1;
    }

    /// <summary>Podpowiedź, dokąd iść po opatrunki, gdy nie ma się nic przy sobie.</summary>
    string GdzieApteczka()
    {
        Apteczka? best = null; float bd = float.MaxValue;
        foreach (var a in siec.Apteczki)
            if (a.Kto == 0 && Wieszaki[a.Wieszak].P.DistanceTo(MojFotel() is >= 0 and var f ? Fotele[f] : ja.Poz) is var d && d < bd) { bd = d; best = a; }
        if (best != null) return $"apteczka: {Wieszaki[best.Wieszak].Gdzie}";
        foreach (var a in siec.Apteczki) if (siec.Gracze.TryGetValue(a.Kto, out var g)) return $"apteczkę ma {g.Nazwa}";
        return "";
    }

    /// <summary>Każdy u siebie, w kroku fizyki, po AmunicjaLokalna: R na stojąco przy apteczce.</summary>
    void ApteczkaLokalna()
    {
        if (hud.AmunicjaOpis != "" || MojFotel() >= 0 || Zewnatrz || !Sprawny() || postawa.S != PostawaZalogi.Stan.Stoi) return;
        bool r = !hud.Pisze && !hud.MenuWidoczne && Input.IsActionJustPressed("km_obsluga");
        if (MojaApteczka() == null)
        {
            int i = ApteczkaObok(ja.Poz, ZasiegWieszaka);
            if (i < 0) return;
            hud.AmunicjaOpis = siec.Gracze.TryGetValue(siec.Apteczki[i].Kto, out var g) ? $"R — weź apteczkę od: {g.Nazwa}" : "R — weź apteczkę";
            if (r) siec.WyslijPolecenie(Siec.PolApteczka, i);
        }
        else if (WolnyWieszak(ja.Poz, ZasiegWieszaka) >= 0)
        {
            hud.AmunicjaOpis = "J — otwórz apteczkę   ·   R — odwieś ją";
            if (r) siec.WyslijPolecenie(Siec.PolApteczka, PolOdwies);
        }
    }

    /// <summary>Host: bierze albo odwiesza. Zasięg z zapasem na opóźnienie pozycji.</summary>
    void PolecenieApteczki(long kto, int arg)
    {
        if (!siec.Gracze.TryGetValue(kto, out var g) || !g.Sprawny || g.Fotel >= 0) return;
        var moja = ApteczkaGracza(kto);
        if (arg == PolOdwies)
        {
            int w = WolnyWieszak(g.Poz, ZasiegWieszaka + 0.5f);
            if (moja == null || w < 0) return;
            moja.Kto = 0; moja.Wieszak = w;
        }
        else
        {
            if (moja != null || arg < 0 || arg >= siec.Apteczki.Length || ApteczkaObok(g.Poz, ZasiegWieszaka + 0.5f) < 0) return;
            var a = siec.Apteczki[arg];
            bool wolna = a.Kto == 0 ? PrzyWieszaku(g.Poz, a.Wieszak, ZasiegWieszaka + 0.5f) : siec.Gracze.TryGetValue(a.Kto, out var d) && !d.Sprawny;
            if (!wolna) return;
            a.Kto = kto;
        }
        siec.WyslijListe();
    }

    /// <summary>Host: gracz kto użył środka z niesionej apteczki na graczu kogo.</summary>
    void LekHost(long kto, long kogo, int co, int czesc)
    {
        if (co < 0 || co >= Apteczka.Rodzaje || !siec.Gracze.TryGetValue(kto, out var a) || !siec.Gracze.TryGetValue(kogo, out var b) || !a.Sprawny || ApteczkaGracza(kto) is not { } z) return;
        if (kto != kogo && !Dosiega(a, b)) return;
        if (z.Uzyj((SrodekMed)co, b.Zdr, czesc) is not { } opis) return;
        siec.WyslijMeldunek(kto == kogo ? $"{a.Nazwa} — opatruje się: {opis}." : $"{a.Nazwa} pomaga: {b.Nazwa} — {opis}.");
        siec.WyslijListe();
    }

    /// <summary>Nowy lot (u każdego) i F8 (host): pełne zestawy; w nowym locie wiszą na miejscach.</summary>
    void ResetApteczek(bool naWieszaki)
    {
        for (int i = 0; i < siec.Apteczki.Length; i++) { siec.Apteczki[i].Uzupelnij(); if (naWieszaki) { siec.Apteczki[i].Kto = 0; siec.Apteczki[i].Wieszak = i; } }
        if (siec.JestHostem) siec.WyslijListe();
    }

    // ---------------- oparzenia ----------------
    readonly Dictionary<long, double> przyOgniu = new();
    const double CzasOparzenia = 6;            // s (C) stania w ogniu do oparzenia dłoni; duży ogień szybciej
    /// <summary>Host: kto stoi w ogniu w kadłubie, parzy ręce. True = lista do rozesłania.</summary>
    bool OparzeniaHost(double dt)
    {
        if (sys.PozarMiejsce < 0) { przyOgniu.Clear(); return false; }
        var p = Systemy.PozycjePozaru[sys.PozarMiejsce]; bool zmiana = false;
        foreach (var g in siec.Gracze.Values)
        {
            var t = Tulow(g);
            if (g.Zdr.Zabity || g.Fotel < 0 && PozaSamolotem.KodSwiata(g.Postawa) || Mathf.Abs(t.Y - (float)p[1]) > 1.3f || new Vector2(t.X - (float)p[0], t.Z - (float)p[2]).Length() > 0.8f) { przyOgniu.Remove(g.Id); continue; }
            double s = przyOgniu.GetValueOrDefault(g.Id) + dt * (0.6 + sys.PozarKadluba);
            przyOgniu[g.Id] = s;
            if (s < CzasOparzenia) continue;
            przyOgniu[g.Id] = 0;
            var c = g.Zdr.Rana[(int)CzescCiala.RekaL] <= g.Zdr.Rana[(int)CzescCiala.RekaP] ? CzescCiala.RekaL : CzescCiala.RekaP;
            if (g.Zdr.Oparzona[(int)c] && g.Zdr.Rana[(int)c] >= 2) continue;
            g.Zdr.Oparz(c, g.Zdr.Oparzona[(int)c] ? 2 : 1); zmiana = true;
            siec.WyslijMeldunek($"{g.Nazwa} — oparzony: {ZdrowieZalogi.Nazwy[(int)c]}! Odsuń się od ognia.");
        }
        return zmiana;
    }

    // ---------------- otwarta apteczka ----------------
    string apteczkaZrzut = ""; bool apteczkaTest;   // --apteczka[=x,y]: zrzuty, otwarta na stałe przy pierwszym rannym (kursor w układzie kartki)
    readonly List<KartkaApteczki.Pacjent> obok = new();

    /// <summary>Ja i ludzie w zasięgu rąk, najciężej ranni najpierw.</summary>
    List<KartkaApteczki.Pacjent> PacjenciObok()
    {
        obok.Clear();
        foreach (var g in siec.Gracze.Values)
            if (g.Id == siec.MojeId || MojFotel() < 0 && !g.Zdr.Zabity && WZasiegu(g)) obok.Add(new(g.Id, g.Nazwa, g.Zdr));
        static double Waga(ZdrowieZalogi z) => z.Zabity ? -1 : (z.Krwawiacy ? 4 : 0) + (z.Nieprzytomny ? 2 : 0) + z.Stopien;
        obok.Sort((a, b) => Waga(b.Z).CompareTo(Waga(a.Z)));
        return obok;
    }

    bool WolnoApteczke() => gra && !hud.MenuWidoczne && !hud.Pisze && !mapa.Visible && !kartka.Visible && !hud.Rozkazy.Otwarte && Sprawny() && !Zewnatrz && postawa.S != PostawaZalogi.Stan.Leci && MojaApteczka() != null;

    void OtworzApteczke(long kogo)
    {
        if (hud.Apteczka.Otwarta || !WolnoApteczke()) return;
        hud.Apteczka.Otworz(kogo, siec.MojeId);
        dzwiek.Efekt("apteczka_zamek", 0.7);
    }

    void KartkaApteczkiKrok(double dt)
    {
        var k = hud.Apteczka;
        if (apteczkaTest && gra && czasGry > 1.5 && !k.Otwarta && siec.Gracze.ContainsKey(siec.MojeId))
        {
            siec.Apteczki[0].Kto = siec.MojeId;
            k.Otworz(PacjenciObok()[0].Id, siec.MojeId);
            if (apteczkaZrzut != "") { var p = apteczkaZrzut.Split(','); k.Wymus = new Vector2(Lf(p[0]), Lf(p[1])); }
        }
        if (!k.Otwarta) return;
        bool zamyka = apteczkaKlatka != Engine.GetProcessFrames() && Input.IsActionJustPressed("napraw_inst") && !apteczkaTest;
        if (!zamyka && WolnoApteczke() && k.Aktualizuj(MojaApteczka()!, PacjenciObok(), dt)) return;
        k.Zamknij();
        apteczkaJ = true;       // to samo J nie otwiera jej od razu z powrotem
        kursor = false;
        if (gra && !hud.MenuWidoczne) Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    // ---------------- wygląd ----------------
    static Node3D ZrobApteczke()
    {
        modelApteczki ??= GD.Load<PackedScene>("res://assets/apteczka/APTECZKA_ZAMKNIETA.glb");
        return modelApteczki.Instantiate<Node3D>();
    }

    void ZbudujWieszaki()
    {
        var blacha = new StandardMaterial3D { AlbedoColor = new Color(0.34f, 0.38f, 0.26f), Roughness = 0.65f };
        var nit = new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.52f, 0.30f), Roughness = 0.35f, Metallic = 0.8f };
        for (int i = 0; i < Wieszaki.Length; i++)
        {
            var w = new Node3D { Name = $"Wieszak{i}", Position = Wieszaki[i].P, Rotation = new Vector3(0, Wieszaki[i].Obrot, 0) };
            w.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.30f, 0.23f, 0.004f), Material = blacha }, Position = new Vector3(0, 0.105f, -0.052f) });
            foreach (float x in new[] { -0.12f, 0.12f }) foreach (float y in new[] { 0.02f, 0.18f })
                w.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.006f, BottomRadius = 0.006f, Height = 0.008f, RadialSegments = 12, Rings = 1, Material = nit }, Position = new Vector3(x, y, -0.047f), Rotation = new Vector3(Mathf.Pi / 2, 0, 0) });
            w.AddChild(new Label3D { Text = "FIRST AID KIT", FontSize = 48, PixelSize = 0.0006f, OutlineSize = 0, Shaded = true, Modulate = new Color(0.85f, 0.82f, 0.68f), Position = new Vector3(0, 0.105f, -0.049f) });
            wnetrze.AddChild(w);
            var a = ZrobApteczke(); w.AddChild(a); apteczkaNaWieszaku[i] = a;
        }
    }

    /// <summary>Co klatkę: które wieszaki są zajęte i kto niesie torbę na biodrze.</summary>
    void ApteczkaWidok()
    {
        if (apteczkaNaWieszaku[0] == null) ZbudujWieszaki();
        for (int w = 0; w < Wieszaki.Length; w++) apteczkaNaWieszaku[w]!.Visible = siec.WieszakZajety(w);
        KocWidok();
        foreach (var (id, a) in awatary) ApteczkaAwatara(a, ApteczkaGracza(id) != null);
        if (mojAwatar != null) ApteczkaAwatara(mojAwatar, MojaApteczka() != null);
    }

    static void ApteczkaAwatara(Node3D a, bool niesie)
    {
        if (a.GetNodeOrNull<Node3D>("Biodra") is not { } bi) return;
        var s = bi.GetNodeOrNull<Node3D>("Apteczka");
        if (niesie && s == null)
        {
            s = ZrobApteczke(); s.Name = "Apteczka"; s.Position = new Vector3(-0.235f, -0.10f, 0.03f); s.Rotation = new Vector3(0, -Mathf.Pi / 2, 0);
            bi.AddChild(s);
        }
        if (s != null) s.Visible = niesie;
    }
}
