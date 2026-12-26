// Działa przeciwlotnicze okrętu nieprzyjaciela u każdego gracza (Sim/ObronaOkretu.cs liczy je host): bryły dział na okręcie, lufy
// za celem, błyski, smugi, huk i czarne obłoczki granatów 127 mm. Wszystko z telemetrii (Tel.Okr0…, Tel.RozNr…), więc host i klienci
// widzą ten sam ogień; pojedyncze pociski są u każdego własne (jak u myśliwców), trafienia liczy host.
// Wieże 127 mm z modelu okrętu (KAGERO.glb), działka 25 mm i 13,2 mm to proste bryły z kodu, kształt zgadnięty.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class ObronaOkretuWizual : Node3D
{
    sealed class Jedno
    {
        public Node3D Obrot = null!, Lufa = null!; public Node3D? Obrot2, Lufa2;   // 2: wieża X
        public BlyskLufy[] Blyski = null!;
        public AudioStreamPlayer3D Huk = null!;
        public double Ulamek; public int Nr, Strzaly = -1;
        public float DlLufy;
    }
    public EfektyWalki Walka = null!;
    readonly DzialoOkretu[] opis = ObronaOkretu.NoweDziala();
    readonly Jedno[] dziala = new Jedno[ObronaOkretu.IleDzial];
    readonly AudioStream?[] seria = new AudioStream?[8];
    readonly Random los = new(71);
    int poprzRozprysk = -1;
    // wieża 127 mm (tools/models/flota/kagero.py): oś luf przed osią obrotu, lufy od swojej osi, rozstaw od środka; miejsce wieży X
    const float OsLuf = 1.2f, DlLufy127 = 5.1f, Rozstaw127 = 0.55f, WysX = 7.1f, ZX = 28.25f;
    const float Rozstaw = 0.17f;                     // m od osi do lufy w podwójnym 25 mm

    public override void _Ready()
    {
        for (int i = 0; i < seria.Length; i++)
        {
            var p = $"res://assets/audio/zero/zero_20_daleko_{i}.ogg";
            if (ResourceLoader.Exists(p)) seria[i] = GD.Load<AudioStream>(p);
        }
        var szary = new StandardMaterial3D { AlbedoColor = new Color(0.33f, 0.35f, 0.34f), Roughness = 0.75f };
        var stal = new StandardMaterial3D { AlbedoColor = new Color(0.13f, 0.135f, 0.14f), Roughness = 0.5f, Metallic = 0.6f };
        for (int i = 0; i < dziala.Length; i++)
        {
            var o = opis[i]; var m = SamolotWizual.Wek(o.Miejsce);
            void Bryla(Node3D rodzic, Mesh me, Vector3 poz, Material mat, float pochyl = 0) =>
                rodzic.AddChild(new MeshInstance3D { Mesh = me, Position = poz, MaterialOverride = mat, RotationDegrees = new Vector3(pochyl, 0, 0), VisibilityRangeEnd = 9000 });
            var j = dziala[i] = new Jedno { Obrot = new Node3D { Name = $"Dzialo_{i}", Position = m }, Lufa = new Node3D() };
            AddChild(j.Obrot); j.Obrot.AddChild(j.Lufa);
            bool duze = o.Typ == TypDziala.Dz127, dwa = o.Typ == TypDziala.Dz25;
            if (duze)
            {   // wieża typu C z modelu; rufowe stanowisko ma dwie (X nad Y), obracają się razem jak przy wspólnym dalocelowniku
                j.Blyski = new BlyskLufy[i == 1 ? 4 : 2]; j.DlLufy = DlLufy127;
                Wieza(j.Obrot, j.Lufa); BlyskiWiezy(j.Lufa, j.Blyski, 0);
                if (i == 1)
                {
                    j.Obrot2 = new Node3D { Name = "Dzialo_X", Position = new Vector3(0, WysX, ZX) }; j.Lufa2 = new Node3D();
                    AddChild(j.Obrot2); j.Obrot2.AddChild(j.Lufa2); Wieza(j.Obrot2, j.Lufa2); BlyskiWiezy(j.Lufa2, j.Blyski, 2);
                }
                j.Huk = new AudioStreamPlayer3D { Bus = Ustawienia.SzynaEfekty }; j.Obrot.AddChild(j.Huk);
                continue;
            }
            // podest z osłoną jest w modelu okrętu, 1,1 m pod lufami; tu sam słupek i działko
            Bryla(j.Obrot, new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.35f, Height = 1.1f, RadialSegments = 10 }, new Vector3(0, -0.55f, 0), szary);
            float dl = dwa ? 1.5f : 1.0f, kal = dwa ? 0.03f : 0.022f;   // część lufy przed łożem [m], promień
            j.DlLufy = dl;
            foreach (float x in dwa ? new[] { -Rozstaw, Rozstaw } : new[] { 0f })
            {
                Bryla(j.Lufa, new CylinderMesh { TopRadius = kal, BottomRadius = kal * 1.5f, Height = dl, RadialSegments = 8 }, new Vector3(x, 0, -dl / 2), stal, -90);
                Bryla(j.Lufa, new BoxMesh { Size = new Vector3(0.13f, 0.18f, 0.7f) }, new Vector3(x, 0, 0.25f), stal);
                Bryla(j.Lufa, new BoxMesh { Size = new Vector3(0.05f, 0.35f, 0.14f) }, new Vector3(x, 0.24f, 0.1f), stal);   // magazynek od góry
            }
            j.Blyski = new BlyskLufy[dwa ? 2 : 1];
            for (int b = 0; b < j.Blyski.Length; b++)
                j.Blyski[b] = dwa ? new BlyskLufy(j.Lufa, 1.3f, 0.8f, 0.03, 0.003f) : new BlyskLufy(j.Lufa, 0.7f, 0.4f, 0.02, 0.0025f);
            j.Huk = new AudioStreamPlayer3D { Bus = Ustawienia.SzynaEfekty, UnitSize = dwa ? 45 : 28, MaxPolyphony = 6, MaxDistance = 4000, MaxDb = 8, VolumeDb = 8 };
            j.Obrot.AddChild(j.Huk);
        }
    }

    static void Wieza(Node3D obrot, Node3D lufa)
    {
        MeshInstance3D S(string n) => new() { Mesh = FlotaWizual.Siatka("KAGERO.glb", n, _ => BazaWizual.Material("farba")), VisibilityRangeEnd = 20000 };
        obrot.AddChild(S("WIEZA127")); lufa.AddChild(S("LUFY127")); lufa.Position = new Vector3(0, 0, -OsLuf);
    }

    static void BlyskiWiezy(Node3D lufa, BlyskLufy[] b, int od)
    { for (int i = od; i < od + 2; i++) b[i] = new BlyskLufy(lufa, 5.0f, 2.8f, 0.06, 0.004f); }

    /// <summary>Co klatkę, po Okrety.Aktualizuj: węzeł jest dzieckiem okrętu, więc płynie, kołysze się i tonie z nim.</summary>
    public void Aktualizuj(float[]? t, W3 poczatek, W3 pozSam, double dt, Strzelanie strz)
    {
        if (t == null || t.Length < Tel.Ile) { poprzRozprysk = -1; return; }
        double kurs = t[Tel.CelKurs];
        var vOkr = ObronaOkretu.DoSwiata(new W3(0, 0, -t[Tel.CelKt] * Jedn.Kt), kurs);
        for (int i = 0; i < dziala.Length; i++)
        {
            var j = dziala[i]; var o = opis[i]; var d = ObronaOkretu.Dane(o.Typ);
            int b = Tel.Okr0 + Tel.OkrIle * i, stan = (int)t[b + 2];
            float az = t[b], el = t[b + 1];
            j.Obrot.Rotation = new Vector3(0, -az, 0);
            j.Lufa.Rotation = new Vector3((stan & Tel.OkrZniszczone) != 0 ? -0.15f : el, 0, 0);   // zniszczone: lufa opadła
            if (j.Obrot2 != null) { j.Obrot2.Rotation = j.Obrot.Rotation; j.Lufa2!.Rotation = j.Lufa.Rotation; }
            foreach (var bl in j.Blyski) bl.Krok(dt);
            var skad = ObronaOkretu.MiejsceDziala(o, t[Tel.CelX], t[Tel.CelZ], kurs);
            int strzaly = stan / Tel.OkrStrzal;
            if (o.Typ == TypDziala.Dz127)
            {
                if (j.Strzaly >= 0 && strzaly != j.Strzaly)
                {
                    for (int l = 0; l < j.Blyski.Length; l++) j.Blyski[l].Strzal(new Vector3(l % 2 == 0 ? -Rozstaw127 : Rozstaw127, 0, -j.DlLufy), Vector3.Forward);
                    var wyl = skad + ObronaOkretu.DoSwiata(ObronaOkretu.Kierunek(az, el), kurs) * (OsLuf + j.DlLufy + 1);
                    Walka.WystrzalOkretu(wyl, poczatek, pozSam);
                }
                j.Strzaly = strzaly;
                continue;
            }
            if ((stan & Tel.OkrOgien) == 0) { j.Ulamek = 0.9; continue; }
            j.Ulamek += dt * d.Kad;
            while (j.Ulamek >= 1)
            {
                j.Ulamek -= 1; j.Nr++;
                for (int l = 0; l < j.Blyski.Length; l++)
                {
                    double R() => (los.NextDouble() + los.NextDouble() + los.NextDouble() - 1.5) * 2 * d.Rozrzut;   // σ ≈ Rozrzut
                    var kier = ObronaOkretu.DoSwiata(ObronaOkretu.Kierunek(az + R(), el + R()), kurs);
                    strz.Dodaj(new Pocisk { P = skad + kier * j.DlLufy, V = vOkr + kier * d.V0, Smuga = (j.Nr + 2 * l) % d.CoSmuga == 0, Bron = ObronaOkretu.BronOkretu + i, Rodzaj = (byte)ObronaOkretu.Pocisk(o.Typ) });
                    j.Blyski[l].Strzal(new Vector3(j.Blyski.Length == 2 ? (l == 0 ? -Rozstaw : Rozstaw) : 0, 0, -j.DlLufy), Vector3.Forward);
                }
                if (seria[los.Next(seria.Length)] is AudioStream s)
                { j.Huk.Stream = s; j.Huk.PitchScale = (o.Typ == TypDziala.Dz25 ? 0.85f : 1.2f) * (0.96f + 0.08f * (float)los.NextDouble()); j.Huk.Play(); }
            }
        }
        int nr = (int)t[Tel.RozNr];
        if (poprzRozprysk >= 0 && nr != poprzRozprysk) Walka.Rozprysk(new W3(t[Tel.RozX], t[Tel.RozY], t[Tel.RozZ]), poczatek, pozSam);
        poprzRozprysk = nr;
    }
}

public partial class EfektyWalki
{
    /// <summary>Granat 127 mm z zapalnikiem czasowym: błysk ze środka, czarna kula dymu, która rozrasta się do ok. 12 m i odpływa z wiatrem.
    /// Bliski rozprysk szarpie kamerą; odłamki, które trafiły, słychać i widać osobno (OdlamekTrafil). Rozmiar, czas i barwa zgadnięte.</summary>
    public void Rozprysk(W3 gdzie, W3 poczatek, W3 pozSam)
    {
        var sw = SamolotWizual.Wek(gdzie - poczatek);
        float odl = (float)(gdzie - pozSam).Dl;
        Blysk(sw, 5, 90);
        // błysk wybuchu trwa ~0,1 s: krótka kula ognia w środku dymu
        Wyrzut(sw, false, 6, 0.16f, new QuadMesh { Size = new Vector2(4.5f, 4.5f), Material = mBlysk }, grBlysk, 2, 14, Vector3.Zero, 1f);
        var p = Emiter(sw, 34, 15, new Vector2(11, 11), mDym,
            Czastki.Grad((0, new Color(0.03f, 0.028f, 0.026f, 0)), (0.008f, new Color(0.03f, 0.028f, 0.026f, 0.75f)), (0.25f, new Color(0.07f, 0.068f, 0.066f, 0.5f)), (0.6f, new Color(0.16f, 0.16f, 0.16f, 0.2f)), (1, new Color(0.3f, 0.3f, 0.3f, 0))),
            2, 9, 180, 9, WiatrNiesie() * 0.12f, 0.985f, 0.6f, 1);   // wybuch = 1 kończy emiter w pierwszej klatce
        if (p != null) Czastki.Obrot(p, 12);
        if (odl < 120) Drgania.Trafienie(0.9f * (1 - odl / 120) * (1 - odl / 120));
        Pozniej(Math.Max(0.02, odl / PredkoscDzwieku), () =>
        {
            if (odl < 350) Graj(huk20N ?? huk20, ToLocal(p != null && IsInstanceValid(p) ? p.GlobalPosition : sw), this, 12, 0.5f + 0.1f * GD.Randf(), 1500, 35);
            else Graj(dalekiN ?? wybuch, ToLocal(p != null && IsInstanceValid(p) ? p.GlobalPosition : sw), this, 8, 1.1f + 0.15f * GD.Randf(), 7000, 110);
        });
    }

    /// <summary>Wystrzał działa 127 mm z okrętu: szary dym prochowy przy lufie i huk po czasie (błysk rysuje ObronaOkretuWizual).</summary>
    public void WystrzalOkretu(W3 wylot, W3 poczatek, W3 pozSam)
    {
        var sw = SamolotWizual.Wek(wylot - poczatek);
        Blysk(sw, 4, 60);
        var p = Emiter(sw, 12, 5, new Vector2(6, 6), mDym, Zanik(new Color(0.5f, 0.48f, 0.45f), 0.35f, 0.03f, 0.4f), 2, 9, 180, 5, WiatrNiesie() * 0.2f, 0.97f, 0.5f, 1);
        if (p != null) Czastki.Obrot(p, 20);
        double odl = (wylot - pozSam).Dl;
        Pozniej(Math.Max(0.02, odl / PredkoscDzwieku), () =>
            Graj(dalekiN ?? wybuch, ToLocal(p != null && IsInstanceValid(p) ? p.GlobalPosition : sw), this, 4, 1.35f + 0.1f * GD.Randf(), 7000, 90));
    }
}
