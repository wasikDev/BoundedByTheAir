// Działa przeciwlotnicze okrętu nieprzyjaciela u każdego gracza (Sim/ObronaOkretu.cs liczy je host): bryły dział na okręcie, lufy
// za celem, błyski, smugi, huk i czarne obłoczki granatów 127 mm. Wszystko z telemetrii (Tel.Okr0…, Tel.RozNr…), więc host i klienci
// widzą ten sam ogień; pojedyncze pociski są u każdego własne (jak u myśliwców), trafienia liczy host.
// Wieże 127 mm z modelu okrętu (KAGERO.glb), działka 25 mm i 13,2 mm to proste bryły z kodu, kształt zgadnięty.
using System;
using System.Collections.Generic;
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
    AudioStream[] seria25 = Array.Empty<AudioStream>(), seria13 = Array.Empty<AudioStream>();
    readonly Random los = new(71);
    int poprzRozprysk = -1;
    // wieża 127 mm (tools/models/flota/kagero.py): oś luf przed osią obrotu, lufy od swojej osi, rozstaw od środka; miejsce wieży X
    const float OsLuf = 1.2f, DlLufy127 = 5.1f, Rozstaw127 = 0.55f, WysX = 7.1f, ZX = 28.25f;
    const float Rozstaw = 0.17f;                     // m od osi do lufy w podwójnym 25 mm

    public override void _Ready()
    {
        seria25 = EfektyWalki.WczytajOkret("okr25"); seria13 = EfektyWalki.WczytajOkret("okr13");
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
            j.Huk = new AudioStreamPlayer3D { Bus = Ustawienia.SzynaEfekty, UnitSize = dwa ? 45 : 28, MaxPolyphony = 6, MaxDistance = 4000, MaxDb = 8, VolumeDb = dwa ? 3 : 4 };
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
                    var lufa = ObronaOkretu.DoSwiata(ObronaOkretu.Kierunek(az, el), kurs);
                    // granaty widać w locie; pęka ten, który jest najbliżej rozprysku z telemetrii. Słaby świecący ślad jest zgadnięty (prawdziwe do samolotów smugi nie miały)
                    for (int l = 0; l < j.Blyski.Length; l++)
                    {
                        double R() => (los.NextDouble() + los.NextDouble() + los.NextDouble() - 1.5) * 2 * d.Rozrzut;
                        var kier = ObronaOkretu.DoSwiata(ObronaOkretu.Kierunek(az + R(), el + R()), kurs);
                        strz.Dodaj(new Pocisk { P = skad + kier * (OsLuf + j.DlLufy), V = vOkr + kier * d.V0, Smuga = true, Odbity = true, Bron = ObronaOkretu.BronOkretu + i, Rodzaj = (byte)RodzajBroni.Granat127 });
                    }
                    Walka.WystrzalOkretu(skad + lufa * (OsLuf + j.DlLufy + 1), poczatek, pozSam);
                    if (j.Obrot2 != null)   // druga wieża rufowa: własny dym, huk wspólny
                        Walka.WystrzalOkretu(new W3(t[Tel.CelX], 0, t[Tel.CelZ]) + ObronaOkretu.DoSwiata(new W3(0, WysX, ZX), kurs) + lufa * (OsLuf + j.DlLufy + 1), poczatek, pozSam, false);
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
                var seria = o.Typ == TypDziala.Dz25 ? seria25 : seria13;
                if (seria.Length > 0)
                { j.Huk.Stream = seria[los.Next(seria.Length)]; j.Huk.PitchScale = (0.96f + 0.08f * (float)los.NextDouble()); j.Huk.Play(); }
            }
        }
        int nr = (int)t[Tel.RozNr];                  // numer × 2, nieparzyste = pękł w naszym samolocie
        if (poprzRozprysk >= 0 && nr >> 1 != poprzRozprysk >> 1)
        {
            var g = new W3(t[Tel.RozX], t[Tel.RozY], t[Tel.RozZ]);
            strz.UsunGranat(g);
            Walka.Rozprysk(g, poczatek, pozSam, SamolotWizual.Wek((g - new W3(t[Tel.CelX], 5, t[Tel.CelZ])).Norm()), (nr >> 1) % 4 == 3, (nr & 1) != 0);
        }
        poprzRozprysk = nr;
    }
}

public partial class EfektyWalki
{
    // dźwięki okrętu (tools/audio/okret_elevenlabs.py, assets/audio/okret/CREDITS.md)
    internal static AudioStream[] WczytajOkret(string n)
    {
        var l = new List<AudioStream>();
        for (int i = 0; ResourceLoader.Exists($"res://assets/audio/okret/{n}_{i}.ogg"); i++) l.Add(GD.Load<AudioStream>($"res://assets/audio/okret/{n}_{i}.ogg"));
        return l.ToArray();
    }
    AudioStream[]? salwa127, rozBlisko, rozDaleko, magazyn;
    static AudioStream? Losowy(ref AudioStream[]? z, string n) { z ??= WczytajOkret(n); return z.Length > 0 ? z[GD.RandRange(0, z.Length - 1)] : null; }

    /// <summary>Granat 127 mm z zapalnikiem czasowym: błysk ze środka i czarna kula dymu, która rozrasta się do ok. 18 m i odpływa z wiatrem.
    /// zapalajacy: „sankaidan”, snop płonących rurek lecący dalej w kierunku strzału. Nad samą wodą: słup wody. wprost: pękł w naszym samolocie.
    /// Bliski rozprysk szarpie kamerą; odłamki, które trafiły, słychać i widać osobno (OdlamekTrafil). Rozmiary, czas i barwy zgadnięte.</summary>
    public void Rozprysk(W3 gdzie, W3 poczatek, W3 pozSam, Vector3 lot = default, bool zapalajacy = false, bool wprost = false)
    {
        var sw = SamolotWizual.Wek(gdzie - poczatek);
        float odl = (float)(gdzie - pozSam).Dl;
        bool woda = gdzie.Y < 4 && !wprost;
        Blysk(sw + Vector3.Up * (woda ? 2 : 0), wprost ? 10 : 6, 130);
        CpuParticles3D? p = null;
        if (woda) { SlupWody(sw, 24, 0.55f); Piana?.Invoke(gdzie, 10); }
        else
        {   // błysk wybuchu trwa ~0,1 s: krótka kula ognia w środku dymu
            Wyrzut(sw, false, 8, 0.18f, new QuadMesh { Size = new Vector2(6.5f, 6.5f), Material = mBlysk }, grBlysk, 2, 20, Vector3.Zero, 1f);
            p = Emiter(sw, zapalajacy ? 24 : 44, 17, new Vector2(15, 15), mDym,
                Czastki.Grad((0, new Color(0.03f, 0.028f, 0.026f, 0)), (0.008f, new Color(0.03f, 0.028f, 0.026f, 0.8f)), (0.25f, new Color(0.07f, 0.068f, 0.066f, 0.5f)), (0.6f, new Color(0.16f, 0.16f, 0.16f, 0.2f)), (1, new Color(0.3f, 0.3f, 0.3f, 0))),
                3, 14, 180, 9, WiatrNiesie() * 0.12f, 0.985f, 0.6f, 1);   // wybuch = 1 kończy emiter w pierwszej klatce
            if (p != null) Czastki.Obrot(p, 12);
        }
        if (zapalajacy && !woda && !wprost) Sankaidan(sw, lot);
        if (wprost)
        {   // ogień i strzępy lecą jeszcze chwilę z samolotem, dlatego chmura jest duża
            OgienWybuchu(sw, 4, 9, 4, 20); Odlamki(sw, 40);
            Drgania.Trafienie(1.5f);
        }
        else if (odl < 140) Drgania.Trafienie(1.0f * (1 - odl / 140) * (1 - odl / 140));
        Pozniej(wprost ? 0.02 : Math.Max(0.02, odl / PredkoscDzwieku), () =>
        {
            var tu = ToLocal(p != null && IsInstanceValid(p) ? p.GlobalPosition : sw);
            if (woda) { Graj(torpedaN ?? pluskN ?? plusk, tu, this, 4, 1.35f + 0.1f * GD.Randf(), 5000, 60); return; }
            if (odl < 450) Graj(Losowy(ref rozBlisko, "roz_blisko") ?? huk20N ?? huk20, tu, this, wprost ? 12 : 6, 0.92f + 0.16f * GD.Randf(), 2500, 40, 12);
            else Graj(Losowy(ref rozDaleko, "roz_daleko") ?? dalekiN ?? wybuch, tu, this, 8, 0.92f + 0.16f * GD.Randf(), 7000, 110);
        });
    }

    /// <summary>Granat zapalający: kilkadziesiąt palących się rurek w stożku do przodu, po ok. 2 s gasną, zostaje siwy dym. Liczba, prędkość i kąt zgadnięte.</summary>
    void Sankaidan(Vector3 sw, Vector3 lot)
    {
        var k = lot.LengthSquared() > 0.1f ? lot.Normalized() : Vector3.Up;
        var iskry = Emiter(sw, 90, 2.2f, new Vector2(1.5f, 1.5f), mBlysk, Czastki.Grad((0, new Color(1, 0.95f, 0.8f, 1)), (0.4f, new Color(1, 0.72f, 0.3f, 0.95f)), (0.8f, new Color(1, 0.4f, 0.1f, 0.6f)), (1, new Color(0.7f, 0.15f, 0.03f, 0))),
            55, 170, 17, 45, new Vector3(0, -9.8f, 0), 0.97f, 1f, 3);
        if (iskry != null) { iskry.Direction = k; iskry.VisibilityAabb = new Aabb(new Vector3(-300, -300, -300), new Vector3(600, 600, 600)); }
        var dym = Emiter(sw, 40, 6, new Vector2(9, 9), mDym, Zanik(new Color(0.75f, 0.74f, 0.72f), 0.3f, 0.05f, 0.4f), 25, 150, 15, 45, WiatrNiesie() * 0.1f, 0.9f, 0.4f, 0);
        if (dym != null) { dym.Direction = k; dym.VisibilityAabb = new Aabb(new Vector3(-300, -300, -300), new Vector3(600, 600, 600)); }
    }

    /// <summary>Wystrzał działa 127 mm z okrętu: szary dym prochowy przy lufie i huk po czasie (błysk rysuje ObronaOkretuWizual).</summary>
    public void WystrzalOkretu(W3 wylot, W3 poczatek, W3 pozSam, bool dzwiek = true)
    {
        var sw = SamolotWizual.Wek(wylot - poczatek);
        Blysk(sw, 4, 60);
        var p = Emiter(sw, 12, 5, new Vector2(6, 6), mDym, Zanik(new Color(0.5f, 0.48f, 0.45f), 0.35f, 0.03f, 0.4f), 2, 9, 180, 5, WiatrNiesie() * 0.2f, 0.97f, 0.5f, 1);
        if (p != null) Czastki.Obrot(p, 20);
        if (!dzwiek) return;
        double odl = (wylot - pozSam).Dl;
        Pozniej(Math.Max(0.02, odl / PredkoscDzwieku), () =>
            Graj(Losowy(ref salwa127, "okr127") ?? dalekiN ?? wybuch, ToLocal(p != null && IsInstanceValid(p) ? p.GlobalPosition : sw), this, 4, 0.95f + 0.1f * GD.Randf(), 7000, 90));
    }
}
