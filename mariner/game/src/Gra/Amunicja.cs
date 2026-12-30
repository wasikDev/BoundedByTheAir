// Donoszenie amunicji (od 2026-12-22): stojak ze skrzynkami .50 w przedziale strzelców burtowych. Stojąc przy stojaku R bierze
// skrzynkę (w rękach jedna, chodzi się wolniej), przy km R oddaje ją strzelcowi (jego zapas +1), przy stojaku R odkłada.
// Stan jest wspólny: stojak i to, kto niesie, prowadzi host (Siec.WyslijListe); dostawę dostają wszyscy (Siec.ZdAmunicja),
// a stan km potwierdza jego właściciel (Siec.WyslijOgien). Boty nie donoszą, ale przyniesioną skrzynkę ładują same.
// Zgadnięte: liczba skrzynek, wymiary, miejsce stojaka i zwolnienie chodu (AN 01-35ED-1 nic o tym nie mówi).
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    static readonly Vector3 Stojak = new(0.95f, 1.05f, 13.28f);   // środek podstawy (układ modelu): prawa burta, z 12,8–13,75; dalej jest właz burtowy (od 13,80), za plecami miejsce na wręgi
    const float ZasiegStojaka = 1.1f, ZasiegKm = 1.2f;            // m, w poziomie
    const float ChodZeSkrzynka = 0.6f;                            // pełna skrzynka 300 szt. waży ok. 40 kg
    const int PolWez = 100, PolOdloz = 101;                       // argument PolAmunicja; 0–4 = oddaj do km (Strzelanie.Bronie)
    static readonly Vector3 WymSkrzynki = new(0.16f, 0.28f, 0.44f);
    static readonly string[] NazwyKm = { "km lewy", "km prawy", "wieżyczka dziobowa", "wieżyczka grzbietowa", "wieżyczka ogonowa" };

    readonly Node3D[] skrzynkiStojaka = new Node3D[Siec.PelnyStojak];
    Node3D? skrzynkaWRekach;
    readonly int[] zapasPoprz = { Km.Zapas, Km.Zapas, Km.Zapas, Km.Zapas, Km.Zapas };

    bool NioseSkrzynke() => siec.Gracze.TryGetValue(siec.MojeId, out var g) && g.Niesie;

    static bool PrzyStojaku(Vector3 p, float zas) => Mathf.Abs(p.Y - Stojak.Y) < 0.6f && new Vector2(p.X - Stojak.X, p.Z - Stojak.Z).Length() < zas;

    /// <summary>Odległość w poziomie od stojącego do stanowiska km b; nieskończoność = przez podłogę albo brak stanowiska.</summary>
    float OdlKm(Vector3 p, int b)
    {
        for (int i = 0; i < Fotele.Count; i++)
            if (BronFotela(i) == b && (!wn.Jest || wn.FotelDostepny(p.Y, Fotele[i].X, Fotele[i].Y, Fotele[i].Z)))
                return new Vector2(p.X - Fotele[i].X, p.Z - Fotele[i].Z).Length();
        return float.PositiveInfinity;
    }

    /// <summary>Km w zasięgu stojącego (też gdy ktoś przy nim siedzi), −1 = żaden. Najbliższy, który przyjmie skrzynkę:
    /// stanowiska burtowe są tuż przy wejściu do wieżyczki grzbietowej i pełny km nie może zasłaniać sąsiedniego.</summary>
    int KmObok(Vector3 p, float zas)
    {
        int best = -1; float bd = float.PositiveInfinity;
        for (int b = 0; b < Strzelanie.Bronie.Length; b++)
        {
            float d = OdlKm(p, b);
            if (d >= zas || KmNr(b) is not { } km) continue;
            if (!km.PrzyjmieSkrzynke) d += 100;
            if (d < bd) { bd = d; best = b; }
        }
        return best;
    }

    Km? KmNr(int b) => b >= 0 && b < Strzelanie.Bronie.Length && strz.St.TryGetValue(Strzelanie.Bronie[b], out var s) ? s.Km : null;

    /// <summary>Każdy u siebie, w kroku fizyki: klawisz R na stojąco i podpowiedź.</summary>
    void AmunicjaLokalna()
    {
        hud.AmunicjaOpis = "";
        if (MojFotel() >= 0 || Zewnatrz || !MojeZdrowie().Sprawny || postawa.S != PostawaZalogi.Stan.Stoi) return;
        bool r = !hud.Pisze && !hud.MenuWidoczne && Input.IsActionJustPressed("km_obsluga");
        bool stojak = PrzyStojaku(ja.Poz, ZasiegStojaka);
        if (!NioseSkrzynke())
        {
            if (!stojak) return;
            hud.AmunicjaOpis = siec.StojakAmunicji > 0 ? $"R — weź skrzynkę amunicji (w stojaku {siec.StojakAmunicji})" : "Stojak amunicji pusty";
            if (r && siec.StojakAmunicji > 0 && MojePorcje() == 0) siec.WyslijPolecenie(Siec.PolAmunicja, PolWez);
            return;
        }
        int b = KmObok(ja.Poz, ZasiegKm);
        if (KmNr(b) is { } km)
        {
            hud.AmunicjaOpis = km.PrzyjmieSkrzynke ? $"R — oddaj skrzynkę: {NazwyKm[b]} (zapas {km.Skrzynki})" : $"Niesiesz skrzynkę — {NazwyKm[b]} ma pełny zapas";
            if (r && km.PrzyjmieSkrzynke) siec.WyslijPolecenie(Siec.PolAmunicja, b);
        }
        else if (stojak)
        {
            hud.AmunicjaOpis = "R — odłóż skrzynkę do stojaka";
            if (r) siec.WyslijPolecenie(Siec.PolAmunicja, PolOdloz);
        }
        else hud.AmunicjaOpis = "Niesiesz skrzynkę amunicji — zanieś ją do km albo odłóż do stojaka";
    }

    /// <summary>F ze skrzynką w rękach: przy km najpierw ją oddaje, gdzie indziej nie da się usiąść.</summary>
    bool MozeSiascZeSkrzynka(int fotel)
    {
        if (!NioseSkrzynke()) return true;
        int b = BronFotela(fotel);
        if (KmNr(b) is { PrzyjmieSkrzynke: true }) { siec.WyslijPolecenie(Siec.PolAmunicja, b); return true; }
        meldunki.Add(("Masz w rękach skrzynkę amunicji — najpierw oddaj ją do km albo odłóż do stojaka.", czasGry));
        return false;
    }

    /// <summary>Host: gracz bierze, odkłada albo oddaje skrzynkę. Zasięg z zapasem na opóźnienie pozycji.</summary>
    void PolecenieAmunicji(long kto, int arg)
    {
        if (!siec.Gracze.TryGetValue(kto, out var g) || !g.Zdr.Sprawny || g.Fotel >= 0) return;
        if (arg == PolWez)
        {
            if (g.Niesie || g.Porcji > 0 || siec.StojakAmunicji <= 0 || !PrzyStojaku(g.Poz, ZasiegStojaka + 0.5f)) return;
            siec.StojakAmunicji--; g.Niesie = true;
        }
        else if (!g.Niesie) return;
        else if (arg == PolOdloz)
        {
            if (!PrzyStojaku(g.Poz, ZasiegStojaka + 0.5f)) return;
            siec.StojakAmunicji++; g.Niesie = false;
        }
        else
        {
            if (KmNr(arg) is not { PrzyjmieSkrzynke: true } || OdlKm(g.Poz, arg) > ZasiegKm + 0.5f) return;
            g.Niesie = false;
            siec.WyslijZdarzenie(Siec.ZdAmunicja, arg);
            siec.WyslijMeldunek($"{g.Nazwa} przyniósł amunicję: {NazwyKm[arg]}.");
        }
        siec.WyslijListe();
    }

    /// <summary>Wszyscy: do km doszła skrzynka. Właściciel km (albo host, gdy przy km nie ma nikogo) rozsyła pewny stan.</summary>
    void DostawaAmunicji(int b)
    {
        if (KmNr(b) is not { } km) return;
        var s = strz.St[Strzelanie.Bronie[b]];
        km.Skrzynki++;
        if (s.Moja || siec.JestHostem && !StrzelaZdalny(b)) siec.WyslijOgien(b, s.Spust, km.Pakuj());
    }

    /// <summary>Host: skrzynka zabitego, nieprzytomnego albo siedzącego wraca do stojaka; meldunek, gdy któryś km zużył cały zapas.</summary>
    void AmunicjaHost()
    {
        bool zmiana = false;
        foreach (var g in siec.Gracze.Values)
            if (g.Niesie && (!g.Zdr.Sprawny || g.Fotel >= 0)) { g.Niesie = false; siec.StojakAmunicji++; zmiana = true; }
        if (zmiana) siec.WyslijListe();
        for (int b = 0; b < zapasPoprz.Length; b++)
        {
            if (KmNr(b) is not { } km) continue;
            if (km.Skrzynki == 0 && zapasPoprz[b] > 0) siec.WyslijMeldunek($"{NazwyKm[b]}: koniec zapasu amunicji — trzeba donieść skrzynkę ze stojaka.");
            zapasPoprz[b] = km.Skrzynki;
        }
    }

    /// <summary>Nowy lot (ZdReset, u każdego): pełne km i stojak.</summary>
    void ResetAmunicji()
    {
        foreach (var s in strz.St.Values) s.Km.Uzupelnij();
        siec.StojakAmunicji = Siec.PelnyStojak;
        foreach (var g in siec.Gracze.Values) g.Niesie = false;
        if (siec.JestHostem) siec.WyslijListe();
    }

    // ---------------- wygląd ----------------
    static Node3D ZrobSkrzynke()
    {
        StandardMaterial3D M(float r, float g, float b, float ro, float me = 0) => new() { AlbedoColor = new Color(r, g, b), Roughness = ro, Metallic = me };
        var oliw = M(0.20f, 0.21f, 0.12f, 0.75f); var ciemny = M(0.15f, 0.16f, 0.09f, 0.8f); var stal = M(0.32f, 0.32f, 0.30f, 0.5f, 0.6f);
        var n = new Node3D();
        void K(Vector3 w, StandardMaterial3D m, Vector3 p) => n.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = w, Material = m }, Position = p });
        var s = WymSkrzynki;
        K(new Vector3(s.X - 0.008f, s.Y - 0.03f, s.Z - 0.008f), oliw, new Vector3(0, (s.Y - 0.03f) / 2, 0));
        K(new Vector3(s.X, 0.028f, s.Z), oliw, new Vector3(0, s.Y - 0.018f, 0));                              // wieko
        foreach (float y in new[] { 0.012f, 0.125f }) K(new Vector3(s.X, 0.014f, s.Z), ciemny, new Vector3(0, y, 0));   // przetłoczenia
        foreach (float zn in new[] { -1f, 1f })
        {
            K(new Vector3(0.035f, 0.06f, 0.008f), stal, new Vector3(0, s.Y - 0.05f, zn * (s.Z / 2 + 0.002f)));   // zatrzaski
            K(new Vector3(0.012f, 0.022f, 0.012f), stal, new Vector3(0, s.Y + 0.006f, zn * 0.06f));
        }
        K(new Vector3(0.018f, 0.010f, 0.13f), stal, new Vector3(0, s.Y + 0.019f, 0));                         // uchwyt
        foreach (float zn in new[] { -1f, 1f })
            n.AddChild(new Label3D { Text = "300 CARTRIDGES\nCAL. .50  AN-M2\nLINKED", FontSize = 40, PixelSize = 0.0007f, OutlineSize = 0, Shaded = true,
                Modulate = new Color(0.78f, 0.68f, 0.25f), Position = new Vector3(zn * (s.X / 2 + 0.001f), 0.19f, 0), Rotation = new Vector3(0, zn * Mathf.Pi / 2, 0) });
        return n;
    }

    void ZbudujStojak()
    {
        var rama = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.40f, 0.27f), Roughness = 0.7f };
        var pas = new StandardMaterial3D { AlbedoColor = new Color(0.45f, 0.40f, 0.28f), Roughness = 0.95f };
        var st = new Node3D { Name = "StojakAmunicji", Position = Stojak };
        void K(Vector3 w, StandardMaterial3D m, Vector3 p) => st.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = w, Material = m }, Position = p });
        float dl = WymSkrzynki.Z * 2 + 0.07f, pietro = WymSkrzynki.Y + 0.05f;
        for (int i = 0; i < Siec.PelnyStojak / 2; i++)
        {
            float y = i * pietro;
            K(new Vector3(0.19f, 0.015f, dl), rama, new Vector3(0, y + 0.0075f, 0));
            K(new Vector3(0.006f, 0.035f, dl), pas, new Vector3(-0.095f, y + 0.15f, 0));   // pas przytrzymujący od strony przejścia
            for (int k = 0; k < 2; k++)
            {
                var s = ZrobSkrzynke();
                s.Position = new Vector3(0, y + 0.015f, (k == 0 ? -1 : 1) * (WymSkrzynki.Z / 2 + 0.012f));
                st.AddChild(s); skrzynkiStojaka[i * 2 + k] = s;
            }
        }
        float h = Siec.PelnyStojak / 2 * pietro;
        foreach (float x in new[] { -0.09f, 0.09f }) foreach (float z in new[] { -dl / 2, dl / 2 })
            K(new Vector3(0.022f, h, 0.022f), rama, new Vector3(x, h / 2, z));
        wnetrze.AddChild(st);
    }

    /// <summary>Co klatkę: ile skrzynek widać w stojaku, skrzynka przed oczami i w rękach postaci.</summary>
    void AmunicjaWidok()
    {
        if (skrzynkiStojaka[0] == null) ZbudujStojak();
        for (int i = 0; i < skrzynkiStojaka.Length; i++) skrzynkiStojaka[i].Visible = i < siec.StojakAmunicji;
        bool wRekach = NioseSkrzynke() && MojFotel() < 0 && !Zewnatrz;
        if (wRekach && skrzynkaWRekach == null)
        {
            skrzynkaWRekach = ZrobSkrzynke();
            skrzynkaWRekach.Position = new Vector3(0, -0.56f, -0.55f); skrzynkaWRekach.Rotation = new Vector3(0, Mathf.Pi / 2, 0);
            kamera.AddChild(skrzynkaWRekach);
        }
        if (skrzynkaWRekach != null) skrzynkaWRekach.Visible = wRekach;
        foreach (var (id, a) in awatary) if (siec.Gracze.TryGetValue(id, out var g)) SkrzynkaAwatara(a, g.Niesie && g.Fotel < 0);
        if (mojAwatar != null) SkrzynkaAwatara(mojAwatar, NioseSkrzynke() && MojFotel() < 0);
        if (awatarTest != null) SkrzynkaAwatara(awatarTest, skrzynkaTest);
    }

    static void SkrzynkaAwatara(Node3D a, bool niesie)
    {
        if (a.GetNodeOrNull<Node3D>("Biodra") is not { } bi) return;
        var s = bi.GetNodeOrNull<Node3D>("Skrzynka");
        if (niesie && s == null)
        {
            s = ZrobSkrzynke(); s.Name = "Skrzynka"; s.Position = new Vector3(0, 0.02f, -0.34f); s.Rotation = new Vector3(0, Mathf.Pi / 2, 0);
            bi.AddChild(s);
        }
        if (s != null) s.Visible = niesie;
        if (niesie) foreach (var r in new[] { "RekaL", "RekaP" }) if (bi.GetNodeOrNull<Node3D>(r) is { } w) w.Rotation = new Vector3(0.75f, 0, 0);
    }
}
