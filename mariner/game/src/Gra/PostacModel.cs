// Wygląd członka załogi (od 2026-12-22): siatki ze szkieletem z assets/postacie/ZALOGA.glb (tools/models/zaloga) w miejsce kapsuł.
// Ruch zostaje na węzłach awatara (Biodra, Glowa, Reka*/Przedramie/Dlon, Udo*/Lydka/Stopa): ustawiają je UstawAwatar, KrokiAwatara,
// ragdoll, pływanie i rany, a ten węzeł co klatkę tylko odczytuje ich położenie i układa kości. Węzły nie mają własnych siatek.
// Różnice wymiarów (bark modelu jest ok. 10 cm niżej niż węzeł Reka*) wyrównuje zgięcie łokcia: dłoń trafia tam, gdzie dłoń z węzłów.
// Ocenione na oko: dobór strojów do stanowisk, ułożenie rąk siedzących, zgięcie palców.
using System;
using System.Collections.Generic;
using Godot;

namespace Mariner.Gra;

public partial class PostacModel : Node3D
{
    const string Plik = "res://assets/postacie/ZALOGA.glb";
    const float Skala = 0.98f;               // model 1,75 m z podeszwą: po zmniejszeniu biodra i oczy jak w węzłach (0,95 i 1,62 m)
    const float WidacDo = 70, DrobneDo = 30;  // [m] dalej (widok z zewnątrz) postaci w kabinie nie rysujemy
    static PackedScene? scena;

    static readonly string[] Drobne = { "buty", "pas", "pas_koszula", "sluchawki", "sluchawki_czapka", "kolnierz_kombinezon", "kolnierz_koszula", "kolnierz_khaki" };
    static string[] Stroj(string rola) => rola switch
    {
        "pilot" or "copilot" => new[] { "czapka_khaki", "wlosy", "sluchawki_czapka", "kamizelka_koszula", "koszula_khaki", "kolnierz_khaki", "spodnie_khaki", "pas_koszula", "buty" },
        "navigator" => new[] { "wlosy", "sluchawki", "kamizelka_koszula", "koszula_khaki", "kolnierz_khaki", "spodnie_khaki", "pas_koszula", "buty" },
        "engineer" => new[] { "czapka", "wlosy", "sluchawki_czapka", "koszula", "kolnierz_koszula", "spodnie", "pas_koszula", "buty" },
        "radio" or "radar" => new[] { "wlosy", "sluchawki", "kamizelka_koszula", "koszula", "kolnierz_koszula", "spodnie", "pas_koszula", "buty" },
        // ludzie w bazie (BazaWizual.cs): bez kamizelek i słuchawek
        "oficer" => new[] { "czapka_khaki", "wlosy", "koszula_khaki", "kolnierz_khaki", "spodnie_khaki", "pas_koszula", "buty" },
        "lotnik" => new[] { "wlosy", "kombinezon", "kolnierz_kombinezon", "pas", "buty" },
        "sternik" => new[] { "czapka", "wlosy", "koszula", "kolnierz_koszula", "spodnie", "pas_koszula", "buty" },
        "" => new[] { "czapka", "wlosy", "kamizelka", "kombinezon", "kolnierz_kombinezon", "pas", "buty" },
        _ => new[] { "helm", "kamizelka", "kombinezon", "kolnierz_kombinezon", "pas", "buty" },   // strzelcy i bombardier
    };

    Skeleton3D sk = null!;
    // kości: pięć środkowych, potem po 12 na stronę (lewa, prawa)
    enum K { Miednica, Brzuch, Klatka, Szyja, Glowa, Obojczyk, Ramie, Przedramie, Dlon, Palce1, Palce2, Kciuk1, Kciuk2, Udo, Lydka, Stopa, PalceStopy }
    const int NaStrone = 12, Ile = 29;
    static int I(K k, int str = 0) => (int)k + str * NaStrone;
    readonly int[] kosc = new int[Ile];
    readonly Basis[] spocz = new Basis[Ile], odwr = new Basis[Ile];   // obrót kości w postawie spoczynkowej (układ modelu)
    readonly Vector3[] staw = new Vector3[Ile];           // początek kości w postawie spoczynkowej
    readonly Transform3D[] poza = new Transform3D[Ile];   // ułożenie kości w tej klatce (układ modelu)
    // węzły ruchu awatara, które model śledzi; lewa, prawa
    Node3D? awatar, biodra, glowa, latarka;
    readonly Node3D?[] reka = new Node3D?[2], przedramie = new Node3D?[2], udo = new Node3D?[2], lydka = new Node3D?[2], stopa = new Node3D?[2];
    readonly List<Node3D> sledzone = new(); Transform3D[] poprz = Array.Empty<Transform3D>(); int poprzStan = -1;
    readonly Dictionary<string, MeshInstance3D> siatki = new();
    readonly Dictionary<string, Node3D> kotwice = new();
    string twarz = "A"; string? rola;
    /// <summary>Położenie wolantu w tej klatce, −1..1 (ustawia Gra): dłonie siedzących pilotów idą za nim.</summary>
    public static float WolantPoch, WolantPrze;
    /// <summary>Węzły wolantów (pilot, drugi pilot) z modelu kokpitu; ustawia SamolotWizual.PodepnijStery.</summary>
    public static readonly Node3D?[] Wolant = new Node3D?[2];
    Transform3D uchwytyKm = Transform3D.Identity; bool jestKm;
    Transform3D obrecz = Transform3D.Identity; float poprzPrze; bool jestObrecz;
    bool Pilot => fotel is "pilot" or "copilot";
    /// <summary>Pilot pracuje plecami: ciągnąc odchyla się na oparcie, pchając idzie za kolumną, przy lotkach przechyla bark w dół.</summary>
    public static Vector3 TulowPilota() => new(WolantPoch > 0 ? WolantPoch * 0.05f : WolantPoch * 0.14f, 0, -WolantPrze * 0.07f);
    ulong klatkaFotela = ulong.MaxValue; string fotel = "";

    /// <summary>Model dla nowego awatara; twarz zależy od nazwy gracza (u wszystkich graczy ta sama).</summary>
    public static PostacModel Zrob(string nazwa)
    {
        uint h = 2166136261; foreach (char c in nazwa) h = (h ^ c) * 16777619;
        return new PostacModel { Name = "Model", twarz = "ABCD"[(int)((h >> 8) % 4)].ToString(), ProcessPriority = 100, nazwaBot = nazwa == "bot" };
    }

    /// <summary>Strzelec burtowy: 0 = dłonie na uchwytach km, 1 = siedzi na krzesełku przy włazie.</summary>
    public float Spoczynek { get; private set; }
    public void KrokSpoczynku(bool spoczywa, float dt) => Spoczynek = Mathf.MoveToward(Spoczynek, spoczywa ? 1 : 0, dt / 1.4f);

    /// <summary>Wywoływane przy każdym ustawieniu siedzącego: strój wybiera pierwsze zajęte stanowisko, ręce idą do przyrządów.</summary>
    public void Siedzi(string klucz, bool siedzi)
    {
        if (string.IsNullOrEmpty(rola)) Ubierz(klucz);
        if (siedzi || klucz.StartsWith("waist")) { fotel = klucz; klatkaFotela = Engine.GetProcessFrames(); }   // strzelcy burtowi stoją, dłonie na uchwytach km
    }

    public override void _Ready()
    {
        scena ??= GD.Load<PackedScene>(Plik);
        var m = scena.Instantiate<Node3D>();
        AddChild(m);
        sk = (Skeleton3D)m.FindChildren("*", "Skeleton3D", true, false)[0];
        for (int i = 0; i < sk.GetBoneCount(); i++)
        {
            string n = sk.GetBoneName(i); var t = sk.GetBoneGlobalRest(i);
            int str = n.EndsWith("_P") ? 1 : 0;
            if (!Enum.TryParse<K>(n.Replace("_L", "").Replace("_P", ""), out var kk)) continue;
            int k = I(kk, str); kosc[k] = i; spocz[k] = t.Basis.Orthonormalized(); odwr[k] = spocz[k].Inverse(); staw[k] = t.Origin;
        }
        foreach (var n in sk.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mi = (MeshInstance3D)n; siatki[mi.Name] = mi; mi.Visible = false;
            mi.Layers = 1 | SladyRan.Warstwa;   // plamy krwi (SladyRan) tylko na postaciach
            bool drobna = Array.IndexOf(Drobne, mi.Name.ToString()) >= 0 || mi.Name.ToString().StartsWith("oczy");
            mi.VisibilityRangeEnd = drobna ? DrobneDo : WidacDo; mi.VisibilityRangeEndMargin = 2;
            if (drobna && mi.Name != "buty") mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            mi.ExtraCullMargin = 0.6f;          // pływak i leżący wychodzą poza obrys postawy spoczynkowej
        }
        foreach (var n in new[] { "Biodra", "Biodra/Glowa", "Biodra/RekaL", "Biodra/RekaP", "UdoL", "UdoP" })
        {
            var k = new Node3D { Name = "K_" + n.Replace("Biodra/", "") };
            AddChild(k); kotwice[n] = k;
        }
        awatar = GetParent<Node3D>(); biodra = awatar.GetNode<Node3D>("Biodra"); glowa = biodra.GetNode<Node3D>("Glowa"); latarka = glowa.GetNodeOrNull<Node3D>("Latarka");
        for (int i = 0; i < 2; i++)
        {
            string l = i == 0 ? "L" : "P";
            reka[i] = biodra.GetNode<Node3D>("Reka" + l); przedramie[i] = reka[i]!.GetNode<Node3D>("Przedramie");
            udo[i] = awatar.GetNode<Node3D>("Udo" + l); lydka[i] = udo[i]!.GetNode<Node3D>("Lydka"); stopa[i] = lydka[i]!.GetNode<Node3D>("Stopa");
        }
        sledzone.AddRange(new[] { biodra, glowa, reka[0]!, reka[1]!, przedramie[0]!, przedramie[1]!, udo[0]!, udo[1]!, lydka[0]!, lydka[1]!, stopa[0]!, stopa[1]! });
        poprz = new Transform3D[sledzone.Count];
        Scale = Vector3.One * Skala;
        Ubierz(rola ?? "");
    }

    /// <summary>Miejsce na ślad rany albo opatrunek: ta sama nazwa co węzeł awatara, ale w stawie modelu.</summary>
    public static Node3D? Kotwica(Node3D a, string wezel) =>
        a.GetNodeOrNull<PostacModel>("Model") is { } m && m.kotwice.TryGetValue(wezel, out var k) ? k : a.GetNodeOrNull<Node3D>(wezel);

    void Ubierz(string r)
    {
        rola = r;
        if (siatki.Count == 0) return;           // jeszcze przed _Ready
        var s = new HashSet<string>(Stroj(r)) { "cialo_" + twarz, "oczy_" + twarz };
        if (!s.Contains("kombinezon")) s.Add("rece_" + twarz);   // ramiona osobno: w długim rękawie skóra przebijałaby przez materiał
        foreach (var (n, mi) in siatki) mi.Visible = s.Contains(n);
    }

    static Basis Rama(Vector3 kier, Vector3 zawias)
    {   // Y wzdłuż kości, X = oś zgięcia
        var y = kier.Normalized(); var x = zawias - y * zawias.Dot(y);
        x = x.LengthSquared() > 1e-8f ? x.Normalized() : y.Cross(Mathf.Abs(y.Z) < 0.9f ? Vector3.Back : Vector3.Up).Normalized();
        return new Basis(x, y, x.Cross(y));
    }

    void Ustaw(int k, int rodzic, Basis b)
    {   // b = obrót całej kości w układzie szkieletu; położenie wynika z rodzica
        ref var r = ref poza[rodzic]; var bi = b.Orthonormalized();
        poza[k] = new Transform3D(bi, r.Origin + r.Basis * (odwr[rodzic] * (staw[k] - staw[rodzic])));
        sk.SetBonePoseRotation(kosc[k], (r.Basis.Inverse() * bi).GetRotationQuaternion());
    }

    public override void _Process(double delta)
    {
        zegar += delta;
        if (awatar == null || biodra == null || glowa == null || !awatar.IsVisibleInTree()) return;
        bool wFotelu = klatkaFotela == Engine.GetProcessFrames(), swieci = latarka is { Visible: true };
        // nic się nie ruszyło (siedzący, stojący w miejscu): kości zostają
        int stan = (wFotelu ? 1 : 0) + (swieci ? 2 : 0) + (wFotelu ? 4 * fotel.Length : 0) + (wFotelu && fotel == "turret_dorsal" ? 1000 * Mathf.RoundToInt(WiezyczkaGrzbietowa.El * 300) : 0); bool zmiana = stan != poprzStan; poprzStan = stan;
        for (int i = 0; i < poprz.Length; i++) { var t = sledzone[i].Transform; if (!t.IsEqualApprox(poprz[i])) { poprz[i] = t; zmiana = true; } }
        jestObrecz = false;
        if (wFotelu && Pilot && Wolant[fotel == "copilot" ? 1 : 0] is { } wol && GodotObject.IsInstanceValid(wol))
        {
            var ob = ObreczWzgledemAwatara(wol); jestObrecz = true;
            if (ob.Origin.DistanceTo(obrecz.Origin) > 0.0005f || Mathf.Abs(WolantPrze - poprzPrze) > 0.002f) { obrecz = ob; poprzPrze = WolantPrze; zmiana = true; }
        }
        jestKm = false;
        if (wFotelu && fotel.StartsWith("waist") && StanowiskaBurtowe.Km[fotel == "waist_L" ? 0 : 1] is { } km && GodotObject.IsInstanceValid(km) && km.IsInsideTree())
        {   // dłonie idą za uchwytami km (km wisi w modelu płatowca, a postać we wnętrzu)
            var t = awatar.GlobalTransform.AffineInverse() * km.GlobalTransform; jestKm = true;
            if (!t.IsEqualApprox(uchwytyKm)) { uchwytyKm = t; zmiana = true; }
        }
        if (!zmiana && !Siega) return;

        const int mi = (int)K.Miednica, br = (int)K.Brzuch, kl = (int)K.Klatka, sz = (int)K.Szyja, gw = (int)K.Glowa;
        var kt0 = Oczysc(poprz[0]); var kt = kt0;
        var skl = KrokSiegania(kt0);                       // sięga do przełącznika: tułów się pochyla (PostacSieganie.cs)
        kt.Basis *= new Basis(skl); kt.Origin += przes;
        // miednica: środek stawów biodrowych w węźle Biodra
        var srBioder = (staw[I(K.Udo)] + staw[I(K.Udo, 1)]) / 2;
        // sięgając, zgina się w pasie: miednica idzie tylko częściowo za tułowiem, a jej przesunięcie zostawia klatkę i bark tam, gdzie liczy je Sklon
        var bMied = kt0.Basis * new Basis(ObrotMiednicy(skl)); var pas = staw[br] - srBioder;
        var bm = bMied * spocz[mi];
        var pm = kt.Origin / Skala + kt.Basis * pas + bMied * (staw[mi] - staw[br]);
        poza[mi] = new Transform3D(bm, pm);
        TylMiednicy = 0; for (int str = 0; str < 2; str++) TylMiednicy = Mathf.Max(TylMiednicy, (kt0.Basis.Inverse() * ((pm + bMied * (staw[I(K.Udo, str)] - staw[mi] + new Vector3(0, 0, 0.12f))) - kt0.Origin / Skala)).Z - 0.12f);
        sk.SetBonePoseRotation(kosc[mi], bm.GetRotationQuaternion());
        sk.SetBonePosePosition(kosc[mi], pm);
        Ustaw(br, mi, kt.Basis * spocz[br]);
        Ustaw(kl, br, kt.Basis * spocz[kl]);
        var gt = kt * Oczysc(poprz[1]); gt.Basis = kt0.Basis * Oczysc(poprz[1]).Basis;   // głowa patrzy dalej tam, gdzie patrzy gracz
        if (Bot && prowadzi >= 0 && rece[prowadzi] is { Czynna: true } rp && rp.K > 0.01f) gt.Basis = NaReke(gt, rp);
        var pol = kt.Basis.GetRotationQuaternion().Slerp(gt.Basis.GetRotationQuaternion(), 0.45f);
        Ustaw(sz, kl, new Basis(pol) * spocz[sz]);
        Ustaw(gw, sz, gt.Basis * spocz[gw]);
        for (int str = 0; str < 2; str++) { Reka(str, kt, kt0, gt, wFotelu, swieci && str == 1); Noga(str, kt0); }
        Kotw("Biodra", kt.Basis, kt.Origin / Skala);
        Kotw("Biodra/Glowa", gt.Basis, poza[gw].Origin + gt.Basis * new Vector3(0, 0.040f, -0.045f));
    }

    void Kotw(string n, Basis b, Vector3 p) => kotwice[n].Transform = new Transform3D(b.Scaled(Vector3.One / Skala), p);
    static Transform3D Oczysc(Transform3D t) => new(t.Basis.Orthonormalized(), t.Origin);

    void Reka(int str, Transform3D kt, Transform3D kt0, Transform3D gt, bool wFotelu, bool swieci)
    {
        float zn = str == 0 ? -1 : 1;
        int ob = I(K.Obojczyk, str), ra = I(K.Ramie, str), pd = I(K.Przedramie, str), dn = I(K.Dlon, str), p1 = I(K.Palce1, str), p2 = I(K.Palce2, str), kc = I(K.Kciuk1, str), kc2 = I(K.Kciuk2, str);
        var tr = kt * Oczysc(poprz[2 + str]); var tp = tr * Oczysc(poprz[4 + str]);
        var dlonW = tp * new Vector3(0, -0.26f, 0);
        // bark opada z ręką
        var kier = (dlonW - tr.Origin).Normalized(); float wDol = Mathf.Clamp(kier.Dot(-kt.Basis.Y), 0, 1);
        Ustaw(ob, (int)K.Klatka, kt.Basis * new Basis(Vector3.Back, -zn * 0.17f * wDol) * spocz[ob]);
        if (rece[str].Czynna && prowadzi == str && wyciag > 0 && Cel(rece[str].Idx) is { } dokad)
        {   // sięga daleko: bark wysuwa się w stronę elementu
            var po = poza[ob].Origin; var v0 = kt.Basis * (staw[ra] - staw[ob]);
            Ustaw(ob, (int)K.Klatka, new Basis(Wysun(po, v0, dokad.P, wyciag)) * poza[ob].Basis);
        }
        // staw ramienny znany po ustawieniu obojczyka
        var o = poza[ob]; var bark = o.Origin + o.Basis * (odwr[ob] * (staw[ra] - staw[ob]));
        var cel = dlonW / Skala; var barkW = tr.Origin / Skala;
        cel += (bark - barkW) * wDol + kt.Basis * new Vector3(zn * 0.055f * wDol, 0, 0);     // wisząca ręka: obok biodra, nie w kamizelce
        var zawias = tp.Basis.X; bool chwyt = false, blat = false, wolant = false; float luzno = 0; var naObreczy = Basis.Identity;
        if (swieci) { cel = gt * Latarka.PrzesuniecieWRece / Skala; chwyt = true; }
        else if (wFotelu && NieRuszone(reka[str]!, przedramie[str]!))
        {   // siedzący: dłonie na sterach / rękojeściach / blacie
            // kolumna stoi na podłodze, więc cel dłoni pilota nie obraca się z tułowiem
            if (jestObrecz) { (naObreczy, cel) = DlonNaObreczy(str); wolant = true; }
            else if (jestKm) cel = uchwytyKm * new Vector3(zn * 0.10f, 0.01f, 0.46f + 0.07f) / Skala;   // uchwyty km burtowego 0,46 m za osią; nadgarstek 7 cm za nimi (zgadnięte)
            else cel = kt0 * CelSiedzacego(fotel, zn) / Skala;
            chwyt = fotel is "pilot" or "copilot" || fotel.StartsWith("turret") || fotel.StartsWith("waist"); blat = !chwyt;
            zawias = kt.Basis * new Vector3(1, zn * 0.45f, 0);
            if (Spoczynek > 0 && fotel.StartsWith("waist"))
            {   // odpoczywa na krzesełku: dłonie na udach (lewy strzelec, pochylony, bliżej kolan); wysokość niezależna od pochylenia tułowia
                bool lewy = fotel == "waist_L"; float s = Mathf.SmoothStep(0, 1, Spoczynek);
                cel = cel.Lerp((kt0.Origin + new Vector3(zn * (lewy ? 0.10f : 0.13f), 0.12f, lewy ? -0.36f : -0.24f)) / Skala, s);
                if (Spoczynek > 0.5f) { chwyt = false; blat = true; }
            }
            if (!Pilot && Wstal > 0) { luzno = Wstal; cel = cel.Lerp(bark + kt.Basis * new Vector3(zn * 0.10f, -0.50f, -0.08f), luzno); }   // wstał: wolna ręka opada
        }
        // ramię i przedramię: trójkąt o znanych bokach, łokieć w płaszczyźnie prostopadłej do zawiasu
        float l1 = staw[ra].DistanceTo(staw[pd]), l2 = staw[pd].DistanceTo(staw[dn]);
        float sieg = 0;
        if (rece[str].Czynna) { NadgarstekSiegania(str, kt.Basis, bark, l1, l2, ref cel, ref zawias); sieg = rece[str].K; }
        else ostatniNadgarstek[str] = cel;
        var d = cel - bark; float dl = Mathf.Clamp(d.Length(), 0.12f, (l1 + l2) * 0.995f); d = d.LengthSquared() > 1e-6f ? d.Normalized() : -kt.Basis.Y;
        var osZ = zawias - d * zawias.Dot(d); osZ = osZ.LengthSquared() > 1e-6f ? osZ.Normalized() : kt.Basis.X;
        float ka = Mathf.Acos(Mathf.Clamp((l1 * l1 + dl * dl - l2 * l2) / (2 * l1 * dl), -1, 1));
        var d1 = d.Rotated(osZ, -ka); var lokiec = bark + d1 * l1; var d2 = (bark + d * dl - lokiec).Normalized();
        var r1 = staw[pd] - staw[ra]; var r2 = staw[dn] - staw[pd]; var rz = r1.Cross(r2);
        Ustaw(ra, ob, Rama(d1, osZ) * Rama(r1, rz).Inverse() * spocz[ra]);
        var bp = Rama(d2, osZ) * Rama(r2, rz).Inverse();
        Ustaw(pd, ra, bp * spocz[pd]);
        // na blacie dłoń obraca się wnętrzem w dół, przy chwycie i luźno zostaje kciukiem do przodu
        if (blat) bp = new Basis(d2, -zn * 0.9f * (1 - sieg) * (1 - luzno)) * bp;
        // pilot: dłoń obejmuje obręcz, więc jej obrót wynika z wolantu, a nie z przedramienia; puszczając, wraca w linię z ręką
        if (wolant) bp = new Basis(naObreczy.GetRotationQuaternion().Slerp(bp.GetRotationQuaternion(), sieg));
        Ustaw(dn, pd, bp * spocz[dn]);
        // palce: lekko zgięte, przy chwycie mocno; oś zgięcia w poprzek dłoni (od kciuka)
        var os = staw[kc] - staw[p1]; var dp = staw[p1] - staw[dn]; os = (os - dp * os.Dot(dp) / dp.LengthSquared()).Normalized() * zn;
        float z1 = wolant ? 0.76f : chwyt ? 0.95f : 0.32f, z2 = wolant ? 0.85f : chwyt ? 1.15f : 0.42f;
        if (sieg > 0) { bool ch = rece[str].Chwyt; z1 = Mathf.Lerp(z1, ch ? 0.95f : 0.10f, sieg); z2 = Mathf.Lerp(z2, ch ? 1.15f : 0.18f, sieg); }
        Ustaw(p1, dn, bp * new Basis(os, z1) * spocz[p1]);
        Ustaw(p2, p1, bp * new Basis(os, z1 + z2) * spocz[p2]);
        // kciuk: na wolancie leży wzdłuż obręczy od strony pilota, poza tym jak w postawie spoczynkowej
        float kci = wolant ? -zn * (1 - sieg) : 0; var osK = dp.Normalized();
        Ustaw(kc, dn, bp * new Basis(osK, 0.47f * kci) * spocz[kc]);
        Ustaw(kc2, kc, bp * new Basis(osK, -0.13f * kci) * spocz[kc2]);
        Kotw(str == 0 ? "Biodra/RekaL" : "Biodra/RekaP", Rama(-d1, osZ), bark);
    }

    /// <summary>Ręce ustawione przez UstawAwatar, a nie przez ranę, ragdoll ani krok.</summary>
    bool NieRuszone(Node3D rk, Node3D pr) => fotel.StartsWith("waist")
        ? Mathf.Abs(pr.Rotation.X - 0.12f) < 0.01f && rk.Rotation.X < 0.4f
        : Mathf.Abs(rk.Rotation.X - 1.1f) < 0.01f && pr.Rotation.LengthSquared() < 1e-4f;

    /// <summary>Gdzie siedzący trzyma dłonie, względem stawów biodrowych [m] (−Z = przód fotela).</summary>
    static Vector3 CelSiedzacego(string f, float zn) => f switch
    {
        "turret_bow" => new(zn * 0.078f, 0.36f, -0.035f),                  // rękojeści w WIEZ_BOW.glb, tułów pochylony (StrzelecDziobowy)
        "turret_dorsal" => WiezyczkaGrzbietowa.Dlon(zn),                  // rękojeści jadą z lufami
        "turret_tail" => new(zn * 0.13f, 0.34f, -0.40f),
        "waist_L" or "waist_P" => new(zn * 0.10f, 0.38f, -0.40f),
        "engineer" => new(zn * 0.20f, 0.24f, -0.36f),
        _ => new(zn * 0.16f, 0.19f, -0.38f),                              // blat stołu
    };

    // Obręcz wolantu zmierzona w KOKPIT_1_0.glb: promień środka rury 0,198 m, rura Ø 36 mm, 7 mm bliżej pilota niż oś PIV_WOLANT.
    const float ObreczR = 0.198f, ObreczZ = 0.007f;
    // Położenie rury w dłoni (wzdłuż dłoni od nadgarstka, w głąb od strony wnętrza) i jej pochylenie: dopasowane do siatki dłoni tak,
    // żeby palce, wnętrze dłoni i kciuk dotykały rury. Zgięcia palców i kciuka w Reka() są z tego samego dopasowania.
    const float RuraWzdluz = 0.096f, RuraWGlab = 0.034f;
    static readonly Vector3 RuraKier = new(0.112f, 0.991f, -0.078f);   // wzdłuż dłoni, w stronę kciuka, w głąb
    // Zgadnięte: chwyt 26° powyżej poziomu (tuż nad ramionami wolantu), dłonie zwrócone do przodu i lekko do środka.
    const float KatChwytu = 0.45f, DlonDoSrodka = 0.45f, DlonWGore = 0.25f;

    /// <summary>Wolant w układzie awatara (oba wiszą w tym samym węźle wnętrza), bez jego obrotu: X w prawo, Z = oś w stronę pilota.</summary>
    Transform3D ObreczWzgledemAwatara(Node3D w)
    {
        var t = w.Transform; var wspolny = awatar!.GetParent();
        for (var n = w.GetParent(); n != null && n != wspolny; n = n.GetParent()) if (n is Node3D n3) t = n3.Transform * t;
        t = awatar.Transform.AffineInverse() * t;
        var z = t.Basis.Z.Normalized(); var x = (Vector3.Right - z * z.X).Normalized();
        return new Transform3D(new Basis(x, z.Cross(x), z), t.Origin);
    }

    /// <summary>Obrót dłoni zaciśniętej na obręczy i położenie nadgarstka (jednostki modelu). Dłoń idzie z obręczą do ok. ±35°,
    /// dalej ślizga się po niej, bo dolna weszłaby w udo.</summary>
    (Basis Obrot, Vector3 Nadgarstek) DlonNaObreczy(int str)
    {
        float zn = str == 0 ? -1 : 1; int dn = I(K.Dlon, str), p1 = I(K.Palce1, str), kc = I(K.Kciuk1, str);
        // punkt chwytu i styczna do obręczy w stronę kciuka; kąt od poziomu w górę, wolant w prawo = prawa dłoń w dół
        float kat = KatChwytu - zn * 0.6f * Mathf.Tanh(WolantPrze * 1.4f / 0.6f), c = Mathf.Cos(kat), s = Mathf.Sin(kat);
        var rura = obrecz * new Vector3(zn * c * ObreczR, s * ObreczR, ObreczZ) / Skala;
        var styczna = obrecz.Basis * new Vector3(-zn * s, c, 0);
        var naprzod = obrecz.Basis * new Vector3(-zn * DlonDoSrodka, DlonWGore, -1);
        // te same kierunki w dłoni w postawie spoczynkowej
        var wzdluz = (staw[p1] - staw[dn]).Normalized(); var kciuk = staw[kc] - staw[p1]; kciuk = (kciuk - wzdluz * kciuk.Dot(wzdluz)).Normalized();
        var wglab = wzdluz.Cross(kciuk) * -zn;
        var obrot = Rama(styczna, naprzod) * Rama(wzdluz * RuraKier.X + kciuk * RuraKier.Y + wglab * RuraKier.Z, wzdluz).Inverse();
        return (obrot, rura - obrot * (wzdluz * RuraWzdluz + wglab * RuraWGlab));
    }

    void Noga(int str, Transform3D kt0)
    {
        float zn = str == 0 ? -1 : 1; int u = I(K.Udo, str), l = I(K.Lydka, str), s = I(K.Stopa, str), ps = I(K.PalceStopy, str);
        var tu = Oczysc(poprz[6 + str]); var tl = tu * Oczysc(poprz[8 + str]);
        Vector3 ku = tu.Basis * new Vector3(zn * 0.03f, -1, 0), kl = tl.Basis * new Vector3(zn * 0.02f, -1, 0);
        var osX = tu.Basis.X; var stopaObr = Basis.Identity;
        if (Siega)
        {   // sięga daleko: biodra przesunięte, stopa stoi tam, gdzie stała (PostacSieganie.cs)
            float l1 = staw[u].DistanceTo(staw[l]), l2 = staw[l].DistanceTo(staw[s]); const int mi = (int)K.Miednica;
            var on = kt0.Basis * ObrotNog() * kt0.Basis.Inverse(); osX = on * osX; stopaObr = on; ku = on * ku; kl = on * kl;
            var b0 = kt0.Origin / Skala + on * kt0.Basis * (staw[u] - (staw[I(K.Udo)] + staw[I(K.Udo, 1)]) / 2);
            var k0 = b0 + ku.Normalized() * l1;
            var bt = poza[mi].Origin + poza[mi].Basis * (odwr[mi] * (staw[u] - staw[mi]));
            (ku, kl) = NogaDoStopy(bt, k0 + kl.Normalized() * l2, k0, l1, l2);
        }
        Ustaw(u, (int)K.Miednica, Rama(ku, osX) * Rama(staw[l] - staw[u], Vector3.Right).Inverse() * spocz[u]);
        Ustaw(l, u, Rama(kl, osX) * Rama(staw[s] - staw[l], Vector3.Right).Inverse() * spocz[l]);
        var bs = stopaObr * tl.Basis * poprz[10 + str].Basis.Orthonormalized() * new Basis(Vector3.Up, -zn * 0.12f);     // stopy lekko na zewnątrz
        Ustaw(s, l, bs * spocz[s]);
        Ustaw(ps, s, bs * spocz[ps]);
        Kotw(str == 0 ? "UdoL" : "UdoP", tu.Basis, poza[u].Origin);
    }
}
