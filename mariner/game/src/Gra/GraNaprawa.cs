// Naprawa krok po kroku i gaszenie (2026-12-26, user: „naprawa niech będzie ciekawsza”).
// J przy uszkodzonym odcinku (UszkodzeniaWnetrza): głowa pochyla się do niego, kursor staje się ręką; etapy liczy Sim/NaprawaReczna.cs.
// Wychodzi się J, prawym przyciskiem albo ruchem; zaczęta naprawa czeka tak, jak ją zostawiono. Skończoną potwierdza host (Siec.WyslijNaprawe).
// Gaśnica: kto ją zdjął, ma ją w ręku. Lewy przycisk puszcza CO₂ tam, gdzie patrzy; ogień maleje, gdy strumień trafia w palące się ognisko.
// Kliknięcie w ogień z pustymi rękami samo bierze gaśnicę, jeśli wisi w zasięgu ręki, a jeśli nie, pokazuje najbliższą.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    UszkodzeniaWnetrza uszk = null!; OgienWnetrza ogienW = null!; Przepalenia przepalenia = null!; NakladkaNaprawy nakladka = null!; readonly PancerzWizual pancerzW = new();
    readonly Dictionary<int, NaprawaReczna> naprawy = new();
    int otwNaprawa = -1, widokNaprawy = -1; float kamNaprawa; double naprawaOtwT, dzwNaprawaT;
    int WidokNaprawy => otwNaprawa;

    void ZbudujAwarieWnetrza()
    {
        uszk = new UszkodzeniaWnetrza(sys.Instalacje); wnetrze.AddChild(uszk);
        ogienW = new OgienWnetrza { Name = "OgienWnetrza" }; wnetrze.AddChild(ogienW);
        przepalenia = new Przepalenia(kokpit) { Trzask = () => { if (!KameraPoza) dzwiek.Efekt("zwarcie", 0.5); } }; wnetrze.AddChild(przepalenia);
        wnetrze.AddChild(pancerzW);
        nakladka = new NakladkaNaprawy { Name = "NakladkaNaprawy" }; hud.AddChild(nakladka);
        strumien = Strumien(); wnetrze.AddChild(strumien);
        gasnicaWReku = GasnicaWDloni(); wnetrze.AddChild(gasnicaWReku);
    }

    bool PaliwoPlynie(int inst) => sys.K.Poz(Kabina.I(sys.Instalacje[inst].Id == "PALIWO_L" ? "FE_PAL_SIL_L" : "FE_PAL_SIL_P")) != 0;

    /// <summary>Co klatkę u każdego, po ustawieniu samolotu: obraz awarii we wnętrzu i ręka przy naprawie.</summary>
    void AwarieWnetrzaKlatka(float[] t, float dt)
    {
        if (t.Length < Tel.Ile) return;
        var doModelu = wnetrze.GlobalTransform.AffineInverse();
        var oko = doModelu * kamera.GlobalPosition; var dol = (doModelu.Basis * Vector3.Down).Normalized();
        kokpit.OczyWModelu = oko;
        OdcinekWizual.Ekspozycja = Mathf.Max(0.6f, kokpit.Ekspozycja);
        NaprawaReka(dt);
        uszk.Krok(dt, oko, dol, t[Tel.Napiecie] > 16, PaliwoPlynie, otwNaprawa, otwNaprawa >= 0 ? naprawy[otwNaprawa] : null);
        ogienW.Krok(t, dt, kokpit.Ekspozycja);
        przepalenia.Krok(t, dt, oko, dol); pancerzW.Krok(strz);
        GasnicaKlatka(t, dt, doModelu, oko);
    }

    // ================================================================ naprawa
    void OtworzNaprawe(int nr)
    {
        var ins = sys.Instalacje[nr]; bool przerwana = ins.Stan == StanInstalacji.Przerwana;
        // zaczęta czeka; po nowym trafieniu, które dopiero przerwało nadpsuty odcinek, zaczyna się od początku
        if (!naprawy.TryGetValue(nr, out var n) || n.Gotowa || przerwana && !n.Przerwana) naprawy[nr] = new NaprawaReczna(ins.Rodzaj, przerwana, nr + 1);
        otwNaprawa = widokNaprawy = nr; naprawaOtwT = 0;
        dzwiek.Efekt("klik_zapadka_0", 0.5);
    }

    void ZamknijNaprawe() { otwNaprawa = -1; dzwiek.Naprawa(false); }

    static readonly string[] Ruchy = { "ster_gora", "ster_dol", "ster_lewo", "ster_prawo" };

    void NaprawaReka(float dt)
    {
        kamNaprawa = Mathf.MoveToward(kamNaprawa, otwNaprawa >= 0 ? 1 : 0, dt * 2.6f);
        nakladka.Pokaz(null, "", default);
        if (otwNaprawa < 0) return;
        naprawaOtwT += dt;
        var ins = sys.Instalacje[otwNaprawa];
        bool ruch = false; foreach (var r in Ruchy) ruch |= Input.IsActionJustPressed(r);
        if (ins.Stan == StanInstalacji.Sprawna || !MozeNaprawiac() || ruch && naprawaOtwT > 0.3 && !hud.Pisze || OdlegloscNaprawy(ins) > 2.0 || uszk.Odcinek(otwNaprawa) is not { } o && naprawaOtwT > 0.5) { ZamknijNaprawe(); return; }
        if (uszk.Odcinek(otwNaprawa) is not { } od) return;
        var n = naprawy[otwNaprawa];
        n.PodCisnieniem = ins.Rodzaj == CoNaprawiam.Rura && PaliwoPlynie(otwNaprawa);
        var kur = GetViewport().GetMousePosition(); bool lpm = Input.IsMouseButtonPressed(MouseButton.Left) && !hud.MenuWidoczne && !hud.Pisze && kamNaprawa > 0.8f;
        if (naprawaZrzut is { } nz) { kur = kamera.UnprojectPosition(od.GlobalTransform * new Vector3(nz.X, nz.Y, 0.05f)); lpm = false; }
        var w = od.GlobalTransform.AffineInverse(); var a = w * kamera.ProjectRayOrigin(kur); var k = (w.Basis * kamera.ProjectRayNormal(kur)).Normalized();
        if (Mathf.Abs(k.Z) > 1e-3f)
        {
            var p = a + k * ((0.05f - a.Z) / k.Z); double px = n.X, py = n.Y;
            var z = n.Krok(p.X, p.Y, lpm, dt);
            if (naprawaZrzut == null) dzwNaprawaT = lpm && n.Chwyt < 0 && Math.Abs(p.X - px) + Math.Abs(p.Y - py) > 0.001 || n.Skala != null && lpm ? 0.25 : dzwNaprawaT - dt;
            dzwiek.Naprawa(dzwNaprawaT > 0);
            switch (z)
            {
                case ZdarzenieNaprawy.Iskra: od.Iskra(new Vector3(p.X, p.Y, 0.055f), 40); dzwiek.Efekt("zwarcie", 0.7); break;
                case ZdarzenieNaprawy.Zgrzyt: dzwiek.Efekt("lina_napieta", 0.8); break;
                case ZdarzenieNaprawy.Klik: dzwiek.Efekt("klik_zapadka_1", 0.8); break;
                case ZdarzenieNaprawy.Dalej: dzwiek.Efekt("klik_dzwignia_0", 0.8); break;
                case ZdarzenieNaprawy.Gotowe:
                    dzwiek.Efekt("klik_dzwignia_0", 0.9);
                    if (siec.JestHostem || siec.Gracze.Count <= 1) sys.NaprawInstalacje(otwNaprawa, RecePracy(), sim, n.Jakosc);
                    else siec.WyslijNaprawe(otwNaprawa, SamolotWizual.Wek(RecePracy()), (float)n.Jakosc);
                    naprawy.Remove(otwNaprawa); ZamknijNaprawe(); return;
            }
        }
        if (!hud.Czysty || naprawaZrzut != null) nakladka.Pokaz(n, ins.Nazwa, kur);
    }

    bool MozeNaprawiac() => gra && MojFotel() < 0 && !KameraPoza && Sprawny() && postawa.S is PostawaZalogi.Stan.Stoi or PostawaZalogi.Stan.Trzyma && !hud.Apteczka.Otwarta;
    W3 RecePracy() => MojaPow() >= 0 ? postawa.Srodek - PostawaZalogi.Osie[MojaPow()] * 0.6 : new W3(ja.Poz.X, ja.Poz.Y + 1.2, ja.Poz.Z);
    double OdlegloscNaprawy(Instalacja ins) => ins.MiejscePracy() is W3 m ? (m - RecePracy()).Dl : 99;

    /// <summary>W kroku fizyki: podpowiedź przy uszkodzeniu i J.</summary>
    void NaprawaLokalna(float dt)
    {
        bool j = !hud.Pisze && !hud.MenuWidoczne && Input.IsActionJustPressed("napraw_inst");
        if (otwNaprawa >= 0)
        {
            hud.NaprawaOpis = "J albo prawy przycisk — odejdź (zaczęta naprawa poczeka)"; pomocOpis = "";
            if (j && naprawaOtwT > 0.2) { apteczkaJ = true; ZamknijNaprawe(); }
            return;
        }
        if (!NaZewnatrz && PierwszaPomoc(dt)) { hud.NaprawaOpis = pomocOpis; return; }   // Rany.cs: ranny przed instalacją
        int best = -1; double bd = 1.6;
        if (MozeNaprawiac())   // leżący, lecący i zabity nie naprawia
            for (int i = 0; i < sys.Instalacje.Length; i++)
            {
                var ins = sys.Instalacje[i];
                if (ins.Stan == StanInstalacji.Sprawna || ins.CzasNaprawy <= 0) continue;
                double d = OdlegloscNaprawy(ins);
                // z dwóch uszkodzeń obok siebie to, na które się patrzy
                if (d < 1.6 && ins.Odcinek() is var (p, _)) { var k = SamolotWizual.Wek(p) - OczyModel(); var w = new Basis(Vector3.Up, ja.Yaw) * new Basis(Vector3.Right, ja.Pitch) * Vector3.Forward; d = 0.8 * (1 - k.Normalized().Dot(w)); if (d < bd) { bd = d; best = i; } }
            }
        if (best >= 0)
        {
            var ins = sys.Instalacje[best];
            hud.NaprawaOpis = $"J — napraw: {ins.Nazwa} ({(ins.Stan == StanInstalacji.Przerwana ? "przerwana" : "uszkodzona")}) · {ins.JakNaprawic}{(naprawy.TryGetValue(best, out var n) && n.Etap > 0 ? $" · zaczęte {n.Etap}/{NaprawaReczna.Etapow}" : "")}";
            if (j && !apteczkaJ) OtworzNaprawe(best);
            return;
        }
        // nic do naprawy i nikt pilny: J otwiera niesioną apteczkę dla siebie
        if (!apteczkaJ && j && !NaZewnatrz) OtworzNaJ(siec.MojeId);
        hud.NaprawaOpis = pomocOpis;
    }

    /// <summary>Głowa pochylona do naprawianego odcinka; zostaje odrobina ruchu głowy od samolotu.</summary>
    void NaprawaKamera(ref W3 kamSw, ref Basis kamBaza, W3 poz, Kw q)
    {
        if (kamNaprawa <= 0 || uszk.Odcinek(widokNaprawy) is not { } o || KameraPoza) return;
        float w = Mathf.SmoothStep(0, 1, kamNaprawa) * 0.94f;
        var p = o.Position + o.Basis * new Vector3(0, -0.012f, 0.60f);
        var cel = poz + q.Obroc(new W3(p.X, p.Y, p.Z) - sim.SrodekMasyModelu);
        kamSw = kamSw + (cel - kamSw) * w;
        kamBaza = new Basis(kamBaza.GetRotationQuaternion().Slerp((new Basis(SamolotWizual.Kwat(q)) * o.Basis).GetRotationQuaternion(), w));
    }
    float FovNaprawy(float fov) => Mathf.Lerp(fov, 31, Mathf.SmoothStep(0, 1, kamNaprawa));

    /// <summary>Mysz przy naprawie: prawy przycisk kończy, reszta nie trafia w kabinę.</summary>
    bool NaprawaWejscie(InputEvent e)
    {
        if (otwNaprawa < 0 || e is not InputEventMouse) return false;
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }) ZamknijNaprawe();
        return true;
    }

    // ================================================================ gaśnica
    int mojaGasnica = -1, pokazGasnice = -1; double pokazGasniceT; bool gasze; double gaszeT;
    CpuParticles3D strumien = null!; Node3D gasnicaWReku = null!;
    static readonly int IOgien = Kabina.I("OGIEN");
    static readonly int[] IGasnica = { Kabina.I("GASNICA_1"), Kabina.I("GASNICA_2"), Kabina.I("GASNICA_3"), Kabina.I("GASNICA_4") };

    /// <summary>Z UstawElement: ten gracz zdjął albo odwiesił gaśnicę.</summary>
    void GasnicaRuszona(int idx, float v)
    {
        int k = Array.IndexOf(IGasnica, idx);
        if (k < 0) return;
        if (v > 0.5f) mojaGasnica = k; else if (mojaGasnica == k) mojaGasnica = -1;
    }

    /// <summary>Kliknięcie w ogień bez gaśnicy.</summary>
    void GasnicaOdruch()
    {
        if (ostatniaTel is not { } t || t.Length < Tel.Ile || mojaGasnica >= 0 && t[Tel.Gasnica0 + mojaGasnica] > 0.05f) return;
        int best = -1; float bd = 99; var oko = OczyModel();
        for (int i = 0; i < 4; i++)
        {
            if (sys.K.Wl(IGasnica[i]) || t[Tel.Gasnica0 + i] <= 0.05f) continue;
            float d = SamolotWizual.Wek(Systemy.PozycjeGasnic[i]).DistanceTo(oko);
            if (d < bd) { bd = d; best = i; }
        }
        if (best < 0) { meldunki.Add(("Nie ma już pełnej gaśnicy w uchwycie.", czasGry)); return; }
        if (bd < 2.4f)
        {
            if (mojaGasnica >= 0) UstawElement(IGasnica[mojaGasnica], 0);   // pusta wraca na miejsce
            UstawElement(IGasnica[best], 1);
            meldunki.Add(("Masz gaśnicę. Trzymaj lewy przycisk i celuj w podstawę płomieni.", czasGry));
        }
        else { pokazGasnice = IGasnica[best]; pokazGasniceT = czasGry + 12; meldunki.Add(($"Najpierw gaśnica: {Systemy.NazwyGasnic[best]}, {bd:F0} m stąd. Kliknij ją, żeby zdjąć.", czasGry)); }
    }

    void GasnicaKlatka(float[] t, float dt, Transform3D doModelu, Vector3 oko)
    {
        if (czasGry > pokazGasniceT) pokazGasnice = -1;
        if (mojaGasnica >= 0 && !sys.K.Wl(IGasnica[mojaGasnica])) mojaGasnica = -1;   // ktoś odwiesił albo naprawiono wszystko
        bool mam = mojaGasnica >= 0 && Sprawny() && !KameraPoza;
        var baza = doModelu.Basis * kamera.GlobalBasis; var kier = kursor ? (doModelu.Basis * kamera.ProjectRayNormal(GetViewport().GetMousePosition())).Normalized() : -baza.Z.Normalized();   // w fotelu celuje kursorem
        bool wolna = otwNaprawa < 0 && !hud.MenuWidoczne && !hud.Pisze && !hud.Apteczka.Otwarta && !hud.Rozkazy.Otwarte && (przeciagany == IOgien || przeciagany < 0 && (celEl < 0 || celEl == IOgien));
        bool psika = mam && t[Tel.Gasnica0 + mojaGasnica] > 0 && wolna && (Input.IsMouseButtonPressed(MouseButton.Left) || gasnicaTest);
        var cel = OgienWnetrza.Cel((int)t[Tel.PozarMiejsce], t[Tel.PozarKad]);
        bool trafia = false;
        if (psika && cel is { } c) { float d = (c - oko).Dot(kier); trafia = d is > 0.1f and < 2.9f && (c - oko - kier * d).Length() < 0.42f; }
        bool ma = psika && trafia;
        if (mam && (ma != gasze || ma && !sys.K.Wl(IOgien) && czasGry > gaszeT)) { gasze = ma; gaszeT = czasGry + 0.25; UstawElement(IOgien, ma ? 1 : 0); }   // ktoś inny (bot) mógł puścić ogień w trakcie
        if (!mam && gasze) { gasze = false; UstawElement(IOgien, 0); }

        gasnicaWReku.Visible = mam && kamNaprawa <= 0;
        if (mam) gasnicaWReku.Transform = new Transform3D(baza, oko + baza * new Vector3(0.23f, -0.27f + 0.004f * Mathf.Sin((float)czasGry * 2), -0.46f));
        // strumień: własny z dyszy, cudzy (bot, inny gracz) od strony przejścia
        bool cudzy = !psika && sys.K.Wl(IOgien) && cel != null && CzyjasGasnica(t);
        strumien.Emitting = psika || cudzy;
        if (psika) { var dysza = oko + baza * new Vector3(0.13f, -0.13f, -0.62f); Skieruj(dysza, (trafia ? cel!.Value : oko + kier * 2.2f) - dysza); }
        else if (cudzy)
        {
            var c2 = cel!.Value;
            var z = c2 + new Vector3(-Mathf.Sign(c2.X) * 0.5f, 0.9f, 0.7f); float bl = 3;   // z rąk tego, kto stoi najbliżej ognia
            foreach (var a in awatary.Values) { float d = a.Position.DistanceTo(c2); if (a.Visible && d < bl) { bl = d; var k = c2 - a.Position; k.Y = 0; z = a.Position + new Vector3(0, 1.0f, 0) + k.Normalized() * 0.4f; } }
            Skieruj(z, c2 - z);
         }
        void Skieruj(Vector3 z, Vector3 k) => strumien.Transform = new Transform3D(Basis.LookingAt(k.Normalized(), Mathf.Abs(k.Normalized().Y) > 0.95f ? Vector3.Back : Vector3.Up), z);
    }
    bool CzyjasGasnica(float[] t) { for (int i = 0; i < 4; i++) if (sys.K.Wl(IGasnica[i]) && t[Tel.Gasnica0 + i] > 0) return true; return false; }

    /// <summary>Obłok CO₂ ze śniegiem: biały stożek ok. 2 m, szybko się rozwiewa.</summary>
    static CpuParticles3D Strumien()
    {
        var p = new CpuParticles3D
        {
            Name = "StrumienCO2", Emitting = false, Amount = 90, Lifetime = 0.75f, LocalCoords = true,
            Mesh = new QuadMesh { Size = new Vector2(0.55f, 0.55f), Material = Czastki.MatDym(0, 0.12f, 0.5f) },
            Direction = Vector3.Forward, Spread = 7, InitialVelocityMin = 3.6f, InitialVelocityMax = 5.4f, DampingMin = 3, DampingMax = 5, Gravity = new Vector3(0, -0.4f, 0),
            ScaleAmountMin = 0.7f, ScaleAmountMax = 1.2f, ScaleAmountCurve = Czastki.Rosnie(0.05f),
            ColorRamp = Czastki.Grad((0, new Color(1, 1, 1, 0.75f)), (0.5f, new Color(0.95f, 0.97f, 1f, 0.5f)), (1, new Color(0.95f, 0.97f, 1f, 0))), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        Czastki.Obrot(p, 60);
        return p;
    }

    static Node3D GasnicaWDloni()
    {
        var n = new Node3D { Name = "GasnicaWReku", Visible = false };
        StandardMaterial3D M(Color c, float me, float s) => new() { AlbedoColor = c, Metallic = me, Roughness = s };
        var czerw = M(new Color(0.55f, 0.05f, 0.035f), 0.2f, 0.4f); var czarny = M(new Color(0.05f, 0.05f, 0.05f), 0.2f, 0.6f); var mos = M(new Color(0.70f, 0.55f, 0.26f), 0.85f, 0.35f);
        void W(float g, float d, float h, Material m, Vector3 p, Vector3 o) => n.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = g, BottomRadius = d, Height = h, RadialSegments = 20, Material = m }, Position = p, RotationDegrees = o, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        W(0.058f, 0.058f, 0.34f, czerw, new Vector3(0, -0.10f, 0), new Vector3(8, 0, -6)); W(0.020f, 0.055f, 0.05f, czerw, new Vector3(0.020f, 0.093f, 0.027f), new Vector3(8, 0, -6));
        W(0.017f, 0.017f, 0.07f, mos, new Vector3(0.026f, 0.14f, 0.034f), new Vector3(8, 0, -6)); W(0.011f, 0.011f, 0.13f, czarny, new Vector3(0.016f, 0.165f, 0.004f), new Vector3(82, 0, 0));
        W(0.012f, 0.012f, 0.16f, czarny, new Vector3(-0.020f, 0.150f, -0.030f), new Vector3(-80, 38, 0)); W(0.012f, 0.048f, 0.17f, czarny, new Vector3(-0.080f, 0.145f, -0.115f), new Vector3(98, 38, 0));
        return n;
    }

    // ================================================================ próby i zrzuty
    Vector2? naprawaZrzut; bool gasnicaTest;
    /// <summary>uszk=ID:życie;ID:życie…  naprawa=ID,etap[,ile[,x,y]]  pozar=miejsce,siła  gasnica=1 (GraUjeciaWalki.cs; też --uszk= na start).</summary>
    void AwarieUjecia(Dictionary<string, string> p, bool pierwszy)
    {
        if (p.TryGetValue("uszk", out var u) && pierwszy) { UszkodzDoProby(u); boty.MechanikPrzyPulpicie = true; }
        if (p.TryGetValue("pozar", out var po)) { var v = Liczby(po); if (sys.PozarMiejsce != (int)v[0]) { sys.PozarMiejsce = -1; sys.ZapalKadlub((int)v[0]); } sys.PozarKadluba = v[1]; }
        if (p.TryGetValue("zbiornik", out var zb) && pierwszy) sys.PrzebijZbiornik(int.Parse(zb), Systemy.DaneZbiornikow[int.Parse(zb)].Mn, RodzajBroni.Dzialko25);
        if (p.TryGetValue("pozar_sk", out var pk)) { var v = Liczby(pk); for (int i = 0; i < 2; i++) sys.PozarSkrzydla[i] = v[i]; }
        gasnicaTest = p.ContainsKey("gasnica"); if (gasnicaTest) { for (int i = 0; i < 4; i++) sys.Gasnice[i] = Systemy.PojemnoscGasnic[i] * 0.8; if (mojaGasnica < 0) UstawElement(IGasnica[1], 1); }
        OdcinekWizual.IskryCiagle = true;
        if (p.TryGetValue("naprawa", out var na))
        {
            var s = na.Split(','); int nr = sys.Instalacja(s[0]);
            if (otwNaprawa != nr) { naprawy.Remove(nr); OtworzNaprawe(nr); naprawy[nr].Przeskocz(int.Parse(s[1]), s.Length > 2 ? Lf(s[2]) : 0); kamNaprawa = 1; }
            naprawaZrzut = s.Length > 4 ? new Vector2(Lf(s[3]), Lf(s[4])) : new Vector2(0.12f, 0.08f);
        }
        else if (naprawaZrzut != null) { naprawaZrzut = null; ZamknijNaprawe(); kamNaprawa = 0; }
    }

    void UszkodzDoProby(string lista)
    {
        foreach (var x in lista.Split(';'))
        {
            var s = x.Split(':'); int nr = sys.Instalacja(s[0]); if (nr < 0) continue;
            var ins = sys.Instalacje[nr]; ins.Zycie = Lf(s[1]);
            ins.Miejsce = s.Length > 2 ? new W3(0, 2, Lf(s[2])) : (ins.Pudla[0].Min + ins.Pudla[0].Max) * 0.5;
        }
    }
}

/// <summary>Kartka z poleceniem i skala napięcia przy naprawie krok po kroku.</summary>
public partial class NakladkaNaprawy : Control
{
    NaprawaReczna? n; string nazwa = ""; Vector2 kur;
    Font gruby = null!, zwykly = null!; StyleBoxTexture papier = null!;
    static readonly Color Tusz = new(0.17f, 0.13f, 0.08f), Braz = new(0.42f, 0.33f, 0.18f), Czerwony = new(0.60f, 0.10f, 0.07f), Zielony = new(0.20f, 0.42f, 0.16f);

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        gruby = IkonyAlarmow.Maszyna(true); zwykly = IkonyAlarmow.Maszyna(false);
        papier = new StyleBoxTexture { Texture = GD.Load<Texture2D>("res://assets/hud/kartka.png") };
        papier.SetTextureMarginAll(14); papier.SetExpandMarginAll(8);
    }

    public void Pokaz(NaprawaReczna? stan, string co, Vector2 kursor) { if (stan == null && n == null) return; n = stan; nazwa = co; kur = kursor; QueueRedraw(); }

    public override void _Draw()
    {
        if (n == null) return;
        var ek = GetViewportRect().Size; float s = Mathf.Clamp(ek.Y / 900, 0.6f, 2f);
        const float szer = 760, wys = 104;
        var rog = new Vector2((ek.X - szer * s) / 2, 26 * s);
        DrawSetTransform(rog, 0, Vector2.One * s);
        DrawStyleBox(papier, new Rect2(0, 0, szer, wys));
        DrawString(gruby, new Vector2(18, 30), nazwa.ToUpper(), HorizontalAlignment.Left, szer - 160, 19, Tusz);
        for (int i = 0; i < NaprawaReczna.Etapow; i++)
        {   // trzy pola etapów, zrobione odhaczone
            var r = new Rect2(szer - 118 + i * 34, 12, 26, 24);
            DrawRect(r, i == n.Etap ? Tusz : Braz, false, i == n.Etap ? 2.5f : 1.2f);
            DrawString(gruby, r.Position + new Vector2(0, 18), (i + 1).ToString(), HorizontalAlignment.Center, r.Size.X, 16, i < n.Etap ? Braz : Tusz);
            if (i < n.Etap) DrawPolyline(new[] { r.Position + new Vector2(3, 12), r.Position + new Vector2(10, 21), r.Position + new Vector2(25, -3) }, Zielony, 3, true);
        }
        bool zle = n.PodCisnieniem && n.Etap == 0 || n.Rodzaj == CoNaprawiam.Linka && n.Etap == 1 && n.Napiecie > NaprawaReczna.NapiecieDo;
        DrawMultilineString(zwykly, new Vector2(18, 58), n.Polecenie + ".", HorizontalAlignment.Left, szer - 36, 17, 2, zle ? Czerwony : Tusz);
        DrawSetTransform(Vector2.Zero);
        if (n.Skala is { } sk) Zegar(new Vector2(ek.X / 2, ek.Y - 40 * s), s, sk);
        // kursor = ręka: kółko, pełniejsze, gdy coś trzyma
        DrawArc(kur, 9 * s, 0, Mathf.Tau, 28, new Color(0.05f, 0.04f, 0.03f, 0.7f), 4.5f * s, true); DrawArc(kur, 9 * s, 0, Mathf.Tau, 28, n.Chwyt >= 0 ? new Color(1f, 0.80f, 0.35f) : new Color(0.96f, 0.93f, 0.82f, 0.9f), 2.2f * s, true);
    }

    /// <summary>Półkolista tarcza jak w napinaczu: zielone pole, za nim czerwone, wskazówka.</summary>
    void Zegar(Vector2 o, float s, (double V, double Od, double Do, double Max) sk)
    {
        float K(double v) => Mathf.Pi + Mathf.Pi * (float)Math.Clamp(v / sk.Max, 0, 1);
        float r = 120 * s; var tlo = new Vector2[34];
        for (int i = 0; i <= 32; i++) { float a = Mathf.Pi + Mathf.Pi * i / 32; tlo[i] = o + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 1.14f; }
        tlo[33] = o + new Vector2(0, 14 * s);
        DrawColoredPolygon(tlo, new Color(0.055f, 0.055f, 0.05f, 0.92f));
        DrawArc(o, r, K(0), K(sk.Od), 40, new Color(0.80f, 0.77f, 0.66f), 7 * s, true); DrawArc(o, r, K(sk.Od), K(sk.Do), 16, new Color(0.30f, 0.75f, 0.28f), 13 * s, true); DrawArc(o, r, K(sk.Do), K(sk.Max), 16, new Color(0.80f, 0.16f, 0.10f), 7 * s, true);
        for (int i = 0; i <= 7; i++) { float a = K(sk.Max * i / 7); var k = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); DrawLine(o + k * r * 0.84f, o + k * r * 0.93f, new Color(0.9f, 0.87f, 0.75f), 2 * s, true); }
        var w = new Vector2(Mathf.Cos(K(sk.V)), Mathf.Sin(K(sk.V)));
        DrawLine(o, o + w * r * 0.95f, new Color(0.97f, 0.94f, 0.82f), 4 * s, true); DrawCircle(o, 8 * s, new Color(0.75f, 0.70f, 0.55f));
    }
}
