// Baza na Darrit w obrazie: model BAZA.glb (tools/models/baza), materiały, mapa i tablica z zadaniem, lampy, ludzie, motorówka na fali.
// Węzeł dziecko Wyspy, początek w Sim/BazaLadowa.Poczatek. Ludzie i lampy działają tylko, gdy kamera jest blisko.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class BazaWizual : Node3D
{
    const string Kat = "res://assets/baza/";
    const float ZasiegLudzi = 160, ZasiegRysowania = 9000, ZasiegWnetrza = 90, ZasiegLudziWnetrz = 40, ZasiegPokoju = 70;
    MeshInstance3D? lodz;
    OmniLight3D? lampaLodzi;
    /// <summary>Motorówka w rejsie (układ bazy); null = stoi przy pomoście.</summary>
    public Transform3D? LodzPoza;
    /// <summary>Po misji: tekst na tablicy zamiast danych na lot (OmowienieOficera.Tablica).</summary>
    public string? PoLocie;
    /// <summary>Węzeł motorówki gracza (dźwięk silnika, kopie łodzi innych graczy).</summary>
    public MeshInstance3D? Lodz => lodz;
    /// <summary>Niszczyciele i PBM-y w lagunie.</summary>
    public readonly FlotaWizual Flota = new() { Name = "Flota" };
    MapaOdprawy mapa = null!; TablicaOdprawy tablica = null!; SubViewport vpMapa = null!, vpTablica = null!;
    readonly List<OmniLight3D> lampyBaraku = new(), lampyMola = new();
    ShaderMaterial? klosz; StandardMaterial3D matLampa = null!;
    readonly List<(Node3D A, Vector3 Poz, float Yaw, bool Siedzi, float Faza, float H, bool WSrodku)> ludzie = new();
    Node3D oficer = null!;
    string stanTablicy = ""; int kopiaZa = -1;   // klatek do przepisania rysunków na tekstury z mipmapami (bez nich litery migoczą z daleka)
    StandardMaterial3D matMapa = null!, matTablica = null!;
    /// <summary>Tworzy postać (Gra.ZrobAwatar); ustawia Gra przed dodaniem do drzewa.</summary>
    public static Func<string, string, Node3D>? ZrobCzlowieka;

    public override void _Ready()
    {
        if (!BazaLadowa.Jest || !ResourceLoader.Exists(Kat + "BAZA.glb")) return;
        var m = GD.Load<PackedScene>(Kat + "BAZA.glb").Instantiate<Node3D>();
        AddChild(m); AddChild(Flota);
        matLampa = new StandardMaterial3D { AlbedoColor = new Color(1, 0.86f, 0.66f), EmissionEnabled = true, Emission = new Color(1, 0.72f, 0.42f), EmissionEnergyMultiplier = 2 };
        vpMapa = new SubViewport { Size = new Vector2I(1536, 1034), Disable3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
        vpMapa.AddChild(mapa = new MapaOdprawy { Size = new Vector2(1536, 1034) }); AddChild(vpMapa);
        vpTablica = new SubViewport { Size = new Vector2I(1100, 817), Disable3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
        vpTablica.AddChild(tablica = new TablicaOdprawy { Size = new Vector2(1100, 817) }); AddChild(vpTablica);
        var maty = new Dictionary<string, Material> { ["lampa"] = matLampa,
            ["szklo"] = new StandardMaterial3D { AlbedoColor = new Color(0.03f, 0.04f, 0.045f), Roughness = 0.12f, MetallicSpecular = 0.7f },
            ["plakat"] = Plaski(GD.Load<Texture2D>(Kat + "plakaty.png")), ["druk"] = Plaski(GD.Load<Texture2D>(Kat + "druki.png")), ["druk2"] = Plaski(GD.Load<Texture2D>(Kat + "druki2.png")),
            ["szyba"] = new StandardMaterial3D { AlbedoColor = new Color(0.75f, 0.82f, 0.80f, 0.10f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.08f, MetallicSpecular = 0.6f, CullMode = BaseMaterial3D.CullModeEnum.Disabled },
            ["MAPA"] = matMapa = Plaski(vpMapa.GetTexture()), ["TABLICA"] = matTablica = Plaski(vpTablica.GetTexture()) };
        foreach (var (n, roz) in EkranBazy.Rozmiary)
        {
            var vp = new SubViewport { Size = roz, Disable3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled }; var e = new EkranBazy { Ktory = n, Size = roz }; vp.AddChild(e); AddChild(vp);
            var mat = Plaski(vp.GetTexture()); maty[n] = mat; ekrany.Add(new Ekran { E = e, Vp = vp, Mat = mat });
        }
        foreach (var n in m.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mi = (MeshInstance3D)n; string nazwa = mi.Name;
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
            {
                string mt = mi.Mesh.SurfaceGetMaterial(i)?.ResourceName ?? "farba";
                if (!maty.TryGetValue(mt, out var mat)) maty[mt] = mat = Material(mt);
                mi.SetSurfaceOverrideMaterial(i, mat);
            }
            bool wnetrze = nazwa is "MAPA" or "TABLICA" || EkranBazy.Rozmiary.ContainsKey(nazwa), pokoj = nazwa.StartsWith("WN_");
            foreach (var e in ekrany) if (e.E.Ktory == nazwa) e.Gdzie = mi.Transform * mi.GetAabb().GetCenter();
            mi.VisibilityRangeEnd = pokoj ? ZasiegPokoju : wnetrze ? ZasiegWnetrza : nazwa is "DROBIAZGI" or "NAMIOTY" or "LODZ" ? 3000 : ZasiegRysowania;
            if (wnetrze || nazwa == "NAWIERZCHNIA") mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            if (nazwa == "LODZ") lodz = mi;
        }
        foreach (var (x, y, z, e) in new[] { (-4.3f, 2.05f, 0f, 1f), (-0.6f, 2.05f, 0f, 1f), (3.1f, 2.05f, 0f, 1f), (6.6f, 2.25f, 0f, 0.55f) })
            lampyBaraku.Add(Lampa(new Vector3(84 + x, 2.75f + y, 40 + z), 7, e));
        foreach (var l in BazaWnetrza.Lampy) { var o = Lampa(new Vector3((float)l[0], (float)l[1], (float)l[2]), 6.5f, (float)l[3]); o.DistanceFadeBegin = 45; o.DistanceFadeLength = 20; lampyBaraku.Add(o); }
        foreach (float x in new[] { 40f, 14, -12, -38, -64, -83 }) lampyMola.Add(Lampa(new Vector3(x, 5.95f, 58.8f), 17, 1));
        lampyMola.Add(Lampa(new Vector3(66, 6.05f, 58.1f), 17, 1)); lampyMola.Add(Lampa(new Vector3(76.0f, 5.05f, 40), 9, 0.45f));   // słup przy wejściu na molo, lampa nad drzwiami baraku
        if (DisplayServer.GetName() == "headless") return;
        // oficer przy mapie, czterej lotnicy na ławkach, sternik w motorówce (rozmieszczenie zgadnięte)
        oficer = Czlowiek("oficer", "oficer", V(BazaLadowa.Oficer), Mathf.Pi / 2, false);
        foreach (var (x, z, kto, rola) in BazaLadowa.Odprawieni) Czlowiek(kto, rola, new Vector3((float)x, 2.75f, (float)z), -Mathf.Pi / 2, true);
        foreach (var (kto, rola, x, y, z, yaw, siedzi, hs) in BazaWnetrza.Ludzie) Czlowiek(kto, rola, new Vector3((float)x, (float)y, (float)z), (float)yaw, siedzi, (float)hs, true);
        // przy łaziku dwóch lotników rozmawia, na molo marynarz pilnuje skrzyń, przy biurze stoi jeszcze jeden
        Czlowiek("Baker", "lotnik", new Vector3(68.35f, 2.5f, 43.7f), Mathf.Pi * 0.80f, false); Czlowiek("Reed", "oficer", new Vector3(69.0f, 2.5f, 44.75f), -Mathf.Pi * 0.12f, false);
        Czlowiek("Walsh", "sternik", new Vector3(-28.7f, 2.6f, 59.6f), -Mathf.Pi * 0.45f, false); Czlowiek("Doyle", "sternik", new Vector3(48.9f, 2.5f, 33.2f), -Mathf.Pi * 0.7f, false);
        if (lodz != null)
        {
            DoszczelnijLodz(lodz);   // i przysłonięta lampka przy kompasie: po ciemku widać łódź, nie wodę (zgadnięte)
            lodz.AddChild(lampaLodzi = new OmniLight3D { Position = new Vector3(-1.25f, 1.05f, 0.35f), OmniRange = 3.2f, OmniAttenuation = 1.4f, LightColor = new Color(1, 0.70f, 0.42f), LightSpecular = 0.2f });
        }
        if (lodz != null) { var s = Czlowiek("Hayes", "sternik", new Vector3(-0.45f, 0.14f, 0.55f), Mathf.Pi / 2, false); s.Reparent(lodz, false); }
    }

    class Ekran { public EkranBazy E = null!; public SubViewport Vp = null!; public StandardMaterial3D Mat = null!; public Vector3 Gdzie; public string Stan = "?"; public int Kopia = -1; }
    readonly List<Ekran> ekrany = new(); Vector3 kamT;
    /// <summary>Świeże dane dla tablic we wnętrzach (Gra.DaneTablic); rysują się tylko te, które widać z bliska i które się zmieniły.</summary>
    public void Tablice(DaneBazy d)
    {
        foreach (var e in ekrany)
        {
            e.E.D = d; if (e.Gdzie.DistanceTo(kamT) > 30 || e.Kopia > 0) continue;
            e.E.Przygotuj(); string st = e.E.Stan(); if (st == e.Stan) continue;
            e.Stan = st; e.E.QueueRedraw(); e.Vp.RenderTargetUpdateMode = SubViewport.UpdateMode.Once; e.Kopia = 3;
        }
    }

    static Vector3 V(W3 w) => new((float)w.X, (float)w.Y, (float)w.Z);

    OmniLight3D Lampa(Vector3 p, float zasieg, float sila)
    {
        var l = new OmniLight3D { Position = p, OmniRange = zasieg, OmniAttenuation = 1.3f, LightColor = new Color(1, 0.78f, 0.52f), ShadowEnabled = false, LightSpecular = 0.2f, DistanceFadeEnabled = true, DistanceFadeBegin = 250, DistanceFadeLength = 60 };
        l.SetMeta("sila", sila); AddChild(l); return l;
    }

    Node3D Czlowiek(string nazwa, string rola, Vector3 p, float yaw, bool siedzi, float h = 0.46f, bool wSrodku = false)
    {
        var a = ZrobCzlowieka!(nazwa, rola);
        a.Position = p; a.Rotation = new Vector3(0, yaw, 0); AddChild(a);
        ludzie.Add((a, p, yaw, siedzi, nazwa.Length * 1.7f + p.X, h, wSrodku)); return a;
    }

    public static ShaderMaterial Material(string n)
    {
        var s = new ShaderMaterial { Shader = GD.Load<Shader>("res://shadery/baza.gdshader") };
        s.SetShaderParameter("kolor", GD.Load<Texture2D>($"{Kat}{n}_kolor.jpg")); s.SetShaderParameter("normalna", GD.Load<Texture2D>($"{Kat}{n}_normal.png"));
        s.SetShaderParameter("szorstkosc", n switch { "metal" => 0.5f, "blacha" => 0.6f, "farba" => 0.8f, _ => 0.92f });
        s.SetShaderParameter("metal", n == "blacha" ? 0.15f : 0f);
        s.SetShaderParameter("przeswit", n == "plotno" ? 0.25f : 0f);
        return s;
    }

    static void ZMipmapami(StandardMaterial3D m, SubViewport v)
    {
        var im = v.GetTexture().GetImage(); if (im == null || im.IsEmpty()) return;
        im.GenerateMipmaps(); m.AlbedoTexture = ImageTexture.CreateFromImage(im);
    }

    static StandardMaterial3D Plaski(Texture2D t) => new()
    { AlbedoTexture = t, AlbedoColor = new Color(0.86f, 0.86f, 0.86f), Roughness = 0.95f, MetallicSpecular = 0.2f, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic };

    /// <summary>Co klatkę. kam = kamera w układzie bazy, zegar = godzina lokalna [s], adaptacja = Swiat.Adaptacja, wskazuje = zdanie odprawy.</summary>
    public void Aktualizuj(W3 kam, float[]? tel, double czasFal, double zegar, float adaptacja, ZdanieOdprawy? mowi, double czas)
    {
        if (lodz == null) return;
        double odl = Math.Sqrt((kam.X - 30) * (kam.X - 30) + (kam.Z - 40) * (kam.Z - 40)) + Math.Max(0, kam.Y - 20);
        kamT = V(kam);
        foreach (var e in ekrany) if (e.Kopia > 0 && --e.Kopia == 0 && DisplayServer.GetName() != "headless") ZMipmapami(e.Mat, e.Vp);
        bool blisko = odl < 3200, ciemno = zegar >= 0 && Pogoda.Ciemno(zegar);
        if (odl < 20000) Flota.Aktualizuj(czasFal, czas, (float)GetProcessDeltaTime());
        // motorówka: średnia fali z trzech miejsc
        if (LodzPoza is { } lp) lodz.Transform = lp;
        else if (blisko)
        {
            var p = BazaLadowa.Swiat(BazaLadowa.Lodz);
            double h0 = Ocean.Wysokosc(p.X - 3, p.Z, czasFal), h1 = Ocean.Wysokosc(p.X + 3, p.Z, czasFal), h2 = Ocean.Wysokosc(p.X, p.Z + 1.2, czasFal), h3 = Ocean.Wysokosc(p.X, p.Z - 1.2, czasFal);
            lodz.Position = V(BazaLadowa.Lodz) + new Vector3(0.05f * Mathf.Sin((float)czas * 0.37f), (float)(h0 + h1) / 2, 0.05f * Mathf.Sin((float)czas * 0.53f));
            lodz.Rotation = new Vector3((float)Math.Atan((h3 - h2) / 2.4) * 0.6f + 0.012f * Mathf.Sin((float)czas * 1.3f), 0, (float)Math.Atan((h1 - h0) / 6));
        }
        // lampy: w baraku zawsze, na molo po ciemku; przy podbitej nocą ekspozycji słabiej (jak lampy kabiny)
        float t1 = 1f / Mathf.Max(1f, adaptacja);
        foreach (var l in lampyBaraku) { l.Visible = odl < 300; l.LightEnergy = 1.5f * (float)l.GetMeta("sila") * t1; }
        if (lampaLodzi != null) { lampaLodzi.Visible = blisko && ciemno; lampaLodzi.LightEnergy = 0.35f * t1; }
        foreach (var l in lampyMola) { l.Visible = odl < 1500 && ciemno; l.LightEnergy = 6f * (float)l.GetMeta("sila") * t1; }
        matLampa.EmissionEnergyMultiplier = 5f * t1;
        // zadanie na mapie i tablicy
        if (odl < 400 && tel is { } t && t.Length >= Tel.Ile)
        {
            var dane = (Nam: t[Tel.SektorNam], Km: t[Tel.SektorOdl], Iff: (int)t[Tel.Atak] / 16);
            var wsk = mowi?.Wskazuje ?? WskazanieOdprawy.Nic;
            string st = $"{dane.Nam:0};{dane.Km:0};{dane.Iff};{(int)Pogoda.Cel};{Pogoda.WiatrZ:0};{Pogoda.WiatrKt:0};{wsk};{PoLocie}";
            if (st != stanTablicy)
            {
                stanTablicy = st; mapa.Nam = dane.Nam; mapa.Km = dane.Km; mapa.Wskazuje = wsk;
                tablica.Tytul = PoLocie != null ? "PO LOCIE" : "LOT DZISIAJ";
                tablica.Tekst = PoLocie ?? Odprawa.Tablica(dane.Nam, dane.Km, dane.Iff, Pogoda.Cel, Pogoda.WiatrZ, Pogoda.WiatrKt);
                mapa.QueueRedraw(); tablica.QueueRedraw();
                vpMapa.RenderTargetUpdateMode = vpTablica.RenderTargetUpdateMode = SubViewport.UpdateMode.Once; kopiaZa = 3;
            }
            else if (kopiaZa > 0 && --kopiaZa == 0 && DisplayServer.GetName() != "headless") { ZMipmapami(matMapa, vpMapa); ZMipmapami(matTablica, vpTablica); }
        }
        bool widac = odl < ZasiegLudzi, wLodzi = kam.X - lodz.Position.X is > -400 and < 400 && kam.Z - lodz.Position.Z is > -400 and < 400;
        foreach (var (a, p, yaw, siedzi, faza, hs, wSrodku) in ludzie)
        {
            bool w = widac || wLodzi && a.GetParent() == lodz; if (wSrodku) w &= V(kam).DistanceTo(p) < ZasiegLudziWnetrz; a.Visible = w; if (!w) continue;
            float f = (float)czas + faza;
            if (siedzi) Usadz(a, p, f, mowi != null && !wSrodku, hs);
            else if (a == oficer) Mow(a, f, mowi);
            else if (a.GetParent() == lodz) Sternik(a, f);
            else Swobodnie(a, f);
        }
    }

    static void Obroc(Node3D a, string n, float x, float y = 0, float z = 0) { if (a.GetNodeOrNull<Node3D>(n) is { } w) w.Rotation = new Vector3(x, y, z); }

    public static void Usadz(Node3D a, Vector3 p, float f, bool slucha, float siedzisko = 0.46f, (float Yaw, float Pitch)? wzrok = null)
    {   // dłonie na udach, od czasu do czasu ruch głowy
        const float HBiodra = 0.95f; float Siedz = siedzisko + 0.09f;
        a.Position = p + new Vector3(0, Siedz - HBiodra, 0);
        foreach (var l in new[] { "L", "P" })
        {
            float zn = l == "L" ? -1 : 1;
            Obroc(a, "Udo" + l, Mathf.Pi / 2 - 0.05f, zn * -0.12f); Obroc(a, $"Udo{l}/Lydka", -Mathf.Pi / 2 + 0.12f); Obroc(a, $"Udo{l}/Lydka/Stopa", 0);
            Obroc(a, "Biodra/Reka" + l, 0.30f, 0, zn * 0.05f); Obroc(a, $"Biodra/Reka{l}/Przedramie", 0.85f);
        }
        Obroc(a, "Biodra", -0.13f + 0.012f * Mathf.Sin(f * 1.5f));
        if (wzrok is { } wz) { Obroc(a, "Biodra/Glowa", 0.10f + 0.7f * wz.Pitch, wz.Yaw); return; }
        float rozgl = slucha ? 0.12f : 0.55f;
        Obroc(a, "Biodra/Glowa", 0.10f + 0.05f * Mathf.Sin(f * 0.31f), rozgl * Mathf.Sin(f * 0.23f) * Mathf.Sin(f * 0.11f + 1));
    }

    /// <summary>Druga taka sama łódź ze sternikiem (rejs innego gracza).</summary>
    public Node3D? KopiaLodzi()
    {
        if (lodz == null) return null;
        var k = new MeshInstance3D { Mesh = lodz.Mesh, VisibilityRangeEnd = lodz.VisibilityRangeEnd };
        for (int i = 0; i < lodz.Mesh.GetSurfaceCount(); i++) k.SetSurfaceOverrideMaterial(i, lodz.GetSurfaceOverrideMaterial(i));
        if (DisplayServer.GetName() != "headless")
        {
            var a = ZrobCzlowieka!("Hayes", "sternik"); a.Name = "Sternik"; a.Position = new Vector3(-0.45f, 0.14f, 0.55f); a.Rotation = new Vector3(0, Mathf.Pi / 2, 0); k.AddChild(a);
        }
        DoszczelnijLodz(k); AddChild(k); return k;
    }

    /// <summary>W modelu między przednią grodzią kokpitu a pokładem i przy rufie widać było przez podłogę wodę: deska i płyta zamykają szpary.</summary>
    static void DoszczelnijLodz(Node3D l)
    {
        void P(Vector3 sr, Vector3 r, Material mat) => l.AddChild(new MeshInstance3D { Position = sr, Mesh = new BoxMesh { Size = r, Material = mat }, VisibilityRangeEnd = 300 });
        P(new Vector3(1.36f, 0.115f, 0), new Vector3(6.2f, 0.03f, 2.1f), Material("drewno"));
        P(new Vector3(-1.58f, 0.655f, 0), new Vector3(0.03f, 1.03f, 2.2f), new StandardMaterial3D { AlbedoColor = new Color(0.40f, 0.42f, 0.41f), Roughness = 0.85f });
    }

    /// <summary>Dłonie na sterze; w rejsie patrzy przed siebie, przy pomoście zerka na wsiadających.</summary>
    public void Sternik(Node3D a, float f) { Stoj(a, f); if (LodzPoza != null) Obroc(a, "Biodra/Glowa", 0, 0.35f * Mathf.Sin(f * 0.21f) * Mathf.Sin(f * 0.13f)); }

    static void Stoj(Node3D a, float f)
    {
        foreach (var l in new[] { "L", "P" }) { Obroc(a, "Biodra/Reka" + l, 0.50f); Obroc(a, $"Biodra/Reka{l}/Przedramie", 0.75f); }   // dłonie na sterze
        Obroc(a, "Biodra", -0.05f, 0, 0.02f * Mathf.Sin(f * 0.9f)); Obroc(a, "Biodra/Glowa", 0, -0.9f + 0.5f * Mathf.Sin(f * 0.27f));   // zerka na pomost
    }

    static void Swobodnie(Node3D a, float f)
    {   // stoi, przenosi ciężar z nogi na nogę, rozgląda się; jedna ręka na biodrze, drugą czasem coś pokazuje
        float c = Mathf.Sin(f * 0.17f), g = Mathf.Max(0, Mathf.Sin(f * 0.41f));
        Obroc(a, "Biodra", 0.01f * Mathf.Sin(f * 1.4f), 0.10f * c, 0.03f * c);
        Obroc(a, "Biodra/RekaL", -0.25f, 0, -0.55f); Obroc(a, "Biodra/RekaL/Przedramie", 1.5f, 0, 0.9f);
        Obroc(a, "Biodra/RekaP", 0.10f + 0.45f * g, 0, 0.08f); Obroc(a, "Biodra/RekaP/Przedramie", 0.20f + 0.9f * g + 0.12f * g * Mathf.Sin(f * 2.7f));
        Obroc(a, "Biodra/Glowa", 0.03f * Mathf.Sin(f * 0.9f), 0.5f * Mathf.Sin(f * 0.29f) * Mathf.Sin(f * 0.13f + 2));
    }

    float wskazT;
    void Mow(Node3D a, float f, ZdanieOdprawy? mowi)
    {   // stoi bokiem do mapy; gdy pokazuje na mapę, podnosi lewą rękę i zerka w jej stronę
        bool mapaTeraz = mowi != null && mowi.Wskazuje is not (WskazanieOdprawy.Nic or WskazanieOdprawy.Tablica);
        wskazT = Mathf.MoveToward(wskazT, mapaTeraz ? 1 : 0, (float)GetProcessDeltaTime() / 0.6f); float w = Mathf.SmoothStep(0, 1, wskazT), g = mowi != null ? 1 : 0;
        a.Rotation = new Vector3(0, Mathf.Pi / 2 + 0.45f * w, 0);
        Obroc(a, "Biodra", 0.01f * Mathf.Sin(f * 1.4f), 0.05f * Mathf.Sin(f * 0.6f) * g);
        Obroc(a, "Biodra/RekaL", Mathf.Lerp(0.08f, 0.35f, w), 0, 0); Obroc(a, "Biodra/RekaL/Przedramie", Mathf.Lerp(0.15f, 0.2f, w));
        Obroc(a, "Biodra/RekaP", Mathf.Lerp(0.25f + 0.18f * g * Mathf.Sin(f * 1.9f), 0.4f, w), 0, Mathf.Lerp(0, 1.45f, w)); Obroc(a, "Biodra/RekaP/Przedramie", Mathf.Lerp(0.9f + 0.25f * g * Mathf.Sin(f * 2.3f), 0.15f, w));
        Obroc(a, "Biodra/Glowa", 0.04f * Mathf.Sin(f * 2.1f) * g, Mathf.Lerp(0.25f * Mathf.Sin(f * 0.5f), -0.5f + 0.3f * Mathf.Sin(f * 0.8f), w));
    }
}

/// <summary>Mapa ścienna w baraku odpraw: atole w promieniu ok. 150 km od bazy, sektor z rozkazu, kurs i szpilki.</summary>
public partial class MapaOdprawy : Control
{
    public float Nam, Km; public WskazanieOdprawy Wskazuje;
    float Skala => 1034f / (Km < 85 ? 200000f : Km < 125 ? 280000f : 2.35f * Km * 1000);   // px na metr: arkusz dobrany tak, by sektor się mieścił
    static readonly Color Papier = new(0.80f, 0.77f, 0.66f), Morze = new(0.66f, 0.72f, 0.68f), Lad = new(0.62f, 0.52f, 0.32f), Rafa = new(0.72f, 0.74f, 0.58f), Tusz = new(0.14f, 0.15f, 0.17f), Czerw = new(0.68f, 0.10f, 0.08f), Nieb = new(0.12f, 0.24f, 0.50f);
    Font font = null!;
    public override void _Ready() => font = new SystemFont { FontNames = new[] { "Courier New", "Courier Prime", "Nimbus Mono PS", "Liberation Mono", "DejaVu Sans Mono", "monospace" }, FontWeight = 700 };
    Vector2 E(double x, double z) => Size / 2 + new Vector2((float)x, (float)z) * Skala;
    void T(Vector2 p, string t, int r, Color k) => DrawString(font, p, t, HorizontalAlignment.Left, -1, r, k);
    void TS(Vector2 p, string t, int r, Color k) { float w = font.GetStringSize(t, HorizontalAlignment.Left, -1, r).X; T(p - new Vector2(w / 2, 0), t, r, k); }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Papier);
        var ram = new Rect2(26, 26, Size.X - 52, Size.Y - 52); DrawRect(ram, Morze);
        // siatka co 0,5° szerokości (55,6 km)
        for (int i = -4; i <= 4; i++)
        {
            var a = E(i * 55560, 0); if (a.X > 26 && a.X < Size.X - 26) DrawLine(new Vector2(a.X, 26), new Vector2(a.X, Size.Y - 26), new Color(Tusz, 0.28f), 1.5f);
            var b = E(0, i * 55560); if (b.Y > 26 && b.Y < Size.Y - 26) DrawLine(new Vector2(26, b.Y), new Vector2(Size.X - 26, b.Y), new Color(Tusz, 0.28f), 1.5f);
        }
        // zgięcia arkusza
        foreach (float u in new[] { 0.25f, 0.5f, 0.75f }) DrawLine(new Vector2(Size.X * u, 0), new Vector2(Size.X * u, Size.Y), new Color(1, 1, 1, 0.10f), 5);
        DrawLine(new Vector2(0, Size.Y / 2 + 9), new Vector2(Size.X, Size.Y / 2 + 9), new Color(0, 0, 0, 0.06f), 5);
        double px = Size.X / 2 / Skala, pz = Size.Y / 2 / Skala;
        foreach (var rodz in new[] { RodzajTerenu.Laguna, RodzajTerenu.Rafa, RodzajTerenu.Lad })
            foreach (var p in Atole.Poligony)
            {
                if (p.Rodzaj != rodz || p.MaxX < -px || p.MinX > px || p.MaxZ < -pz || p.MinZ > pz) continue;
                var o = p.Pierscienie[0]; var pkt = new List<Vector2>();
                for (int i = 0; i < o.Length; i += 2) { var e = E(o[i], o[i + 1]); if (pkt.Count == 0 || pkt[^1].DistanceTo(e) > 1.2f) pkt.Add(e); }
                if (pkt.Count < 2) continue;
                pkt.Add(pkt[0]);
                DrawPolyline(pkt.ToArray(), rodz == RodzajTerenu.Lad ? new Color(0.35f, 0.24f, 0.10f) : rodz == RodzajTerenu.Rafa ? new Color(0.42f, 0.44f, 0.28f) : new Color(0.45f, 0.55f, 0.52f), rodz == RodzajTerenu.Lad ? 7f : 3f);
            }
        foreach (var a in Atole.Lista)
        {
            var e = E(a.X, a.Z); if (!ram.Grow(-40).HasPoint(e)) continue;
            float r = (float)a.Promien * Skala + 8; bool jap = a.Stan == StanAtolu.Japonia;
            if (jap) DrawArc(e, r, 0, Mathf.Tau, 48, Czerw, 3, true);
            TS(e + new Vector2(0, r + 34), a.Nazwa, 34, jap ? Czerw : a.Stan == StanAtolu.Usa ? Nieb : Tusz);
        }
        var b0 = E(0, 0); float nam = Mathf.DegToRad(Nam); var k = new Vector2(Mathf.Sin(nam), -Mathf.Cos(nam)); var s = b0 + k * Km * 1000 * Skala;
        bool wk = Wskazuje == WskazanieOdprawy.Kurs, wse = Wskazuje is WskazanieOdprawy.Sektor or WskazanieOdprawy.Atol;
        DrawLine(b0, s, Czerw, wk ? 9 : 5, true);      // czerwona nić od szpilki do szpilki
        float rs = 15000 * Skala; DrawArc(s, rs, 0, Mathf.Tau, 64, Czerw, wse ? 9 : 5, true); for (int i = -3; i <= 3; i++) { float dx = rs * i / 4f, h = Mathf.Sqrt(rs * rs - dx * dx); DrawLine(s + new Vector2(dx - h * 0.35f, h * 0.9f), s + new Vector2(dx + h * 0.35f, -h * 0.9f), new Color(Czerw, 0.45f), 2, true); }
        foreach (var (p, kol) in new[] { (b0, Nieb), (s, Czerw) }) { DrawCircle(p + new Vector2(3, 5), 12, new Color(0, 0, 0, 0.35f)); DrawCircle(p, 12, kol); DrawCircle(p + new Vector2(-4, -4), 4, new Color(1, 1, 1, 0.55f)); }
        T(b0 + new Vector2(18, -16), "BAZA", 38, Nieb);
        var pt = s + new Vector2(k.X < 0 ? -rs - 300 : rs + 24, k.Y < 0 ? 40 : -30); pt = pt.Clamp(new Vector2(40, 130), new Vector2(Size.X - 330, Size.Y - 100));
        DrawRect(new Rect2(pt - new Vector2(10, 32), new Vector2(290, 104)), Papier); DrawRect(new Rect2(pt - new Vector2(10, 32), new Vector2(290, 104)), Czerw, false, 3);
        T(pt + new Vector2(0, 8), $"SEKTOR {Nam:000}°", 40, Czerw); T(pt + new Vector2(0, 56), $"{Km / 1.852f:F0} Mm", 40, Czerw);
        // tytuł, podziałka, róża
        DrawRect(new Rect2(44, 44, 560, 100), Papier); DrawRect(new Rect2(44, 44, 560, 100), Tusz, false, 2); T(new Vector2(62, 90), "MARSHALL ISLANDS", 46, Tusz); T(new Vector2(62, 128), "PATROL SECTORS  VP-202", 32, Tusz);
        float mm50 = 50 * 1852 * Skala; var q = new Vector2(60, Size.Y - 62); DrawLine(q, q + new Vector2(mm50, 0), Tusz, 4); for (int i = 0; i <= 5; i++) DrawLine(q + new Vector2(mm50 * i / 5, 0), q + new Vector2(mm50 * i / 5, -12), Tusz, 3); T(q + new Vector2(0, -20), "0", 28, Tusz); T(q + new Vector2(mm50 - 12, -20), "50 NAUT. MILES", 28, Tusz);
        var n = new Vector2(Size.X - 90, 140); DrawLine(n + new Vector2(0, 46), n + new Vector2(0, -52), Tusz, 4); DrawColoredPolygon(new[] { n + new Vector2(-12, -34), n + new Vector2(12, -34), n + new Vector2(0, -66) }, Tusz); TS(n + new Vector2(0, -72), "N", 32, Tusz);
    }
}

/// <summary>Tablica kredowa z danymi na lot.</summary>
public partial class TablicaOdprawy : Control
{
    public string Tekst = "", Tytul = "LOT DZISIAJ"; Font font = null!;
    public override void _Ready() => font = new SystemFont { FontNames = new[] { "Courier New", "Courier Prime", "Nimbus Mono PS", "Liberation Mono", "DejaVu Sans Mono", "monospace" }, FontWeight = 700 };
    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.075f, 0.09f, 0.08f));
        var los = new RandomNumberGenerator { Seed = 7 };
        for (int i = 0; i < 60; i++) { var p = new Vector2(los.RandfRange(0, Size.X), los.RandfRange(0, Size.Y)); DrawLine(p, p + new Vector2(los.RandfRange(80, 260), los.RandfRange(-30, 30)), new Color(0.75f, 0.78f, 0.74f, 0.022f), los.RandfRange(20, 60)); }   // starta kreda
        var kr = new Color(0.86f, 0.87f, 0.82f);
        DrawString(font, new Vector2(60, 110), Tytul, HorizontalAlignment.Left, -1, 72, kr); DrawLine(new Vector2(56, 134), new Vector2(560, 130), kr, 5, true);
        float y = 225;
        foreach (var l in Tekst.Split('\n')) { DrawString(font, new Vector2(60, y), l, HorizontalAlignment.Left, -1, 50, l.StartsWith("SEKTOR") ? new Color(0.92f, 0.83f, 0.45f) : kr); y += 82; }
    }
}
