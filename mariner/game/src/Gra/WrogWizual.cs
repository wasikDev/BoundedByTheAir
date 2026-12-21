// Wygląd pary japońskich myśliwców A6M (model użytkownika assets/wrog/A6M.glb; bez niego zastępcza bryła do prób)
// i ich ognia — z telemetrii, więc host i klienci widzą to samo. Smugi rysuje Strzelanie (te same pociski co nasze),
// szkody liczy host (Sim/SystemyOstrzal.cs). Śmigło kręci się, lotki/stery idą za przechyleniem, dym i ogień z trafień,
// upadek z rozbryzgiem.
using System;
using Godot;
using Mariner.Audio;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class WrogWizual : Node3D
{
    public const string SciezkaModelu = "res://assets/wrog/A6M.glb";

    sealed class Jeden
    {
        public Node3D Wezel = null!;
        public Node3D? Smiglo, LotkaL, LotkaP, SterWys, SterKier;
        public CpuParticles3D Dym = null!, Ogien = null!, Blysk = null!;
        public Slad SladDymu = null!;
        public float Dopp = 1;
        public W3 PoprzW;
        public AudioStreamPlayer3D Silnik = null!, Huk = null!, Huk20 = null!;   // Huk = km 7,7 mm, Huk20 = działka 20 mm
        public readonly double[] Ulamek = new double[4];
        public readonly int[] Nr = new int[4];
        public int PoprzEtap;
        public Vector3 PoprzPoz; public bool MaPoprz;
    }

    readonly Jeden[] samoloty = new Jeden[Systemy.IleWrogow];
    /// <summary>Lustra stanu z telemetrii (pozycja, obrót, etap) — do sprawdzania trafień smug u każdego gracza.</summary>
    public readonly Mysliwiec[] Lustra = new Mysliwiec[Systemy.IleWrogow];
    AudioStreamWav strzal = null!;
    Gradient grDymZero = null!, grPara = null!;
    // Strzały Typ 97 (7,7) i Typ 99 (20 mm): synteza z paczki użytkownika, assets/audio/zero/CREDITS.md.
    // [broń 0 = 7,7 / 1 = 20 mm][0 blisko, 1 daleko, 2 przez kadłub blisko, 3 przez kadłub daleko]
    readonly AudioStream[,][] hukZero = new AudioStream[2, 4][];
    /// <summary>Granica bliski/daleki dźwięk strzału (m).</summary>
    public const double ZeroBlisko = 350;
    static AudioStream[] WczytajZero(string nazwa)
    {
        var l = new System.Collections.Generic.List<AudioStream>();
        for (int i = 0; i < 8; i++)
        {
            var sc = $"res://assets/audio/zero/zero_{nazwa}_{i}.ogg";
            if (ResourceLoader.Exists(sc) && GD.Load<AudioStream>(sc) is AudioStream a) l.Add(a);
        }
        return l.ToArray();
    }
    readonly Random los = new(17);
    public event Action<W3>? Wpadl;   // rozbryzg przy upadku do wody
    public event Action? Nadlatuja;   // para zaczyna podejście (alarm bojowy w kadłubie)
    AudioStream? spadaNagr;

    public override void _Ready()
    {
        strzal = Dzwiek(Synteza.Strzal(23, true), false);
        AudioStream sSil = Dzwiek(Synteza.Silnik(13), true);
        // 2026-12-19: silnik Zero z nagrania z biblioteki (barwa „start”, strojona wyżej), spadanie z nagrania
        const string pSil = "res://assets/audio/biblioteka/silnik_start.ogg", pSpada = "res://assets/audio/biblioteka/zero_spada.ogg";
        if (ResourceLoader.Exists(pSil) && GD.Load<AudioStream>(pSil) is AudioStreamOggVorbis os) { os.Loop = true; sSil = os; }
        if (ResourceLoader.Exists(pSpada)) spadaNagr = GD.Load<AudioStream>(pSpada);
        string[] pers = { "blisko", "daleko", "kadlub_blisko", "kadlub_daleko" };
        for (int b = 0; b < 2; b++) for (int q = 0; q < 4; q++) hukZero[b, q] = WczytajZero((b == 0 ? "77_" : "20_") + pers[q]);
        var gest = Czastki.Mat(Colors.White);
        var plom = Czastki.Mat(Colors.White, true);
        var grDym = Czastki.Grad((0, new Color(0.4f, 0.38f, 0.36f, 0)), (0.05f, new Color(0.3f, 0.28f, 0.27f, 0.4f)), (0.2f, new Color(0.12f, 0.12f, 0.12f, 0.45f)), (1, new Color(0.45f, 0.45f, 0.47f, 0)));
        grDymZero = grDym;
        grPara = Czastki.Grad((0, new Color(0.9f, 0.92f, 0.95f, 0)), (0.05f, new Color(0.9f, 0.92f, 0.95f, 0.25f)), (0.4f, new Color(0.92f, 0.93f, 0.95f, 0.12f)), (1, new Color(0.95f, 0.95f, 0.97f, 0)));
        var grOg = Czastki.Grad((0, new Color(1, 0.85f, 0.45f, 0)), (0.08f, new Color(1, 0.78f, 0.35f, 0.85f)), (0.45f, new Color(1, 0.45f, 0.08f, 0.7f)), (1, new Color(0.2f, 0.08f, 0.05f, 0)));
        PackedScene? model = ResourceLoader.Exists(SciezkaModelu) ? GD.Load<PackedScene>(SciezkaModelu) : null;
        for (int k = 0; k < samoloty.Length; k++)
        {
            Lustra[k] = new Mysliwiec(1, k);
            var j = new Jeden { Wezel = new Node3D { Name = $"A6M_{k}", Visible = false } };
            var bryla = model != null ? model.Instantiate<Node3D>() : Zastepcza();
            j.Wezel.AddChild(bryla);
            foreach (var n in new[] { "AnimationPlayer" }) if (bryla.FindChild(n, true, false) is AnimationPlayer ap) ap.Stop();
            j.Smiglo = bryla.FindChild("PROP_Pivot", true, false) as Node3D;
            j.LotkaL = bryla.FindChild("Aileron_L_Pivot", true, false) as Node3D;
            j.LotkaP = bryla.FindChild("Aileron_R_Pivot", true, false) as Node3D;
            j.SterWys = bryla.FindChild("Elevator_L_Pivot", true, false) as Node3D;
            j.SterKier = bryla.FindChild("Rudder_Pivot", true, false) as Node3D;
            foreach (var g in new[] { "Gear_L_Pivot", "Gear_R_Pivot", "Tailwheel_Pivot" })
                if (bryla.FindChild(g, true, false) is Node3D w) w.Visible = false;   // w locie podwozie schowane
            j.Dym = new CpuParticles3D
            {
                Emitting = false, Amount = 1500, Lifetime = 7, Mesh = new QuadMesh { Size = new Vector2(5f, 5f), Material = gest },   // Zero ~150 m/s = 5 m na klatkę: gęsto, inaczej koraliki
                Direction = new Vector3(0, 0.2f, 1), Spread = 8, InitialVelocityMin = 1, InitialVelocityMax = 3, Gravity = new Vector3(0, 1.2f, 0),
                ScaleAmountMin = 0.75f, ScaleAmountMax = 1.25f, ScaleAmountCurve = Czastki.Rosnie(0.12f), ColorRamp = grDym,
                AngleMin = -180, AngleMax = 180, AngularVelocityMin = -25, AngularVelocityMax = 25, DampingMin = 0.5f, DampingMax = 1.5f,
            };
            j.Ogien = new CpuParticles3D
            {
                Emitting = false, Amount = 320, Lifetime = 0.3, Mesh = new QuadMesh { Size = new Vector2(0.35f, 1.5f), Material = Czastki.MatJezyk() },
                Direction = new Vector3(0, 0.05f, 1), Spread = 6, InitialVelocityMin = 10, InitialVelocityMax = 20, ScaleAmountMin = 0.7f, ScaleAmountMax = 1.3f,
                ScaleAmountCurve = Czastki.Plomien(), ParticleFlagAlignY = true,
                ColorRamp = grOg, Position = new Vector3(-1.2f, 0, -1.0f), EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(1.0f, 0.15f, 0.5f),
            };
            j.Silnik = new AudioStreamPlayer3D
            {
                Stream = sSil, Bus = Ustawienia.SzynaEfekty, UnitSize = 40, MaxDb = 2, MaxDistance = 7000, PitchScale = 1.25f,
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
            };
            j.Huk = new AudioStreamPlayer3D { Stream = strzal, Bus = Ustawienia.SzynaEfekty, UnitSize = 25, MaxPolyphony = 8, MaxDistance = 3000 };
            j.Huk20 = new AudioStreamPlayer3D { Stream = strzal, Bus = Ustawienia.SzynaEfekty, UnitSize = 30, MaxPolyphony = 6, MaxDistance = 3500 };
            // błyski wylotowe: działka w skrzydłach, km nad silnikiem (punkty jak Mysliwiec.Lufy)
            j.Blysk = new CpuParticles3D
            {
                Emitting = false, Amount = 6, Lifetime = 0.06, LocalCoords = true, Mesh = new QuadMesh { Size = new Vector2(0.35f, 0.35f), Material = Czastki.Mat(new Color(1f, 0.55f, 0.2f, 0.55f), true, true) },   // 2026-12-21: było 16 × 0,8 m białych, nakładały się w białe kule
                Spread = 20, Direction = new Vector3(0, 0, -1), InitialVelocityMin = 2, InitialVelocityMax = 6, ScaleAmountMin = 0.6f, ScaleAmountMax = 1.4f,
                ColorRamp = grOg, EmissionShape = CpuParticles3D.EmissionShapeEnum.Points,
                EmissionPoints = Array.ConvertAll(Mysliwiec.Lufy, l => new Vector3((float)l.Miejsce.X, (float)l.Miejsce.Y, (float)l.Miejsce.Z - 0.6f)),
            };
            j.Wezel.AddChild(j.Blysk);
            j.SladDymu = new Slad(j.Dym);   // dym zostaje w powietrzu (kotwica świata), punkty emisji za silnikiem
            j.Ogien.LocalCoords = true;     // płomień leci z samolotem, struga ciągnie go do tyłu
            j.Wezel.AddChild(j.Ogien); j.Wezel.AddChild(j.Silnik); j.Wezel.AddChild(j.Huk); j.Wezel.AddChild(j.Huk20);
            AddChild(j.Wezel);
            samoloty[k] = j;
        }
    }

    public static AudioStreamWav Dzwiek(float[] s, bool petla) => new()
    {
        Data = Synteza.Pcm16(s), Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Synteza.Fs, Stereo = false,
        LoopMode = petla ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled, LoopEnd = petla ? s.Length : 0,
    };

    /// <summary>Zastępcza bryła (bez modelu): kadłub, skrzydło, usterzenie, śmigło — tylko do prób.</summary>
    static Node3D Zastepcza()
    {
        var w = new Node3D();
        var mat = new StandardMaterial3D { AlbedoColor = new Color(0.6f, 0.6f, 0.55f) };
        void M(Mesh m, Vector3 p, Vector3? rot = null) { var mi = new MeshInstance3D { Mesh = m, Position = p, MaterialOverride = mat }; if (rot is Vector3 r) mi.RotationDegrees = r; w.AddChild(mi); }
        M(new CapsuleMesh { Radius = 0.6f, Height = 9 }, new Vector3(0, 0, 0), new Vector3(90, 0, 0));
        M(new BoxMesh { Size = new Vector3(12, 0.25f, 2) }, new Vector3(0, -0.2f, -1.6f));
        M(new BoxMesh { Size = new Vector3(3.4f, 0.15f, 1) }, new Vector3(0, 0.2f, 3.4f));
        M(new BoxMesh { Size = new Vector3(0.15f, 1.4f, 1.2f) }, new Vector3(0, 0.9f, 3.6f));
        var pr = new Node3D { Name = "PROP_Pivot", Position = new Vector3(0, 0, -4.3f) };
        pr.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.2f, 2.9f, 0.05f) }, MaterialOverride = mat });
        w.AddChild(pr);
        return w;
    }

    /// <summary>Co klatkę u każdego gracza: położenie z telemetrii, stery, efekty, ogień (smugi do Strzelanie).</summary>
    public void Aktualizuj(float[]? t, W3 poczatek, double dt, Strzelanie strz, W3 nasP = default, W3 nasV = default, bool zKabiny = false)
    {
        for (int k = 0; k < samoloty.Length; k++)
        {
            var j = samoloty[k]; var l = Lustra[k];
            if (t == null || t.Length < Tel.Ile) { j.Wezel.Visible = false; l.Etap = EtapWroga.Brak; continue; }
            int b = Tel.Wr0 + Tel.WrIle * k;
            int etap = (int)t[b + Tel.WrEtap];
            var e = (EtapWroga)etap;
            l.Etap = e;
            var poz = new W3(t[b + Tel.WrX], t[b + Tel.WrY], t[b + Tel.WrZ]);
            if (e == EtapWroga.Zniszczony && j.PoprzEtap == (int)EtapWroga.Spada) Wpadl?.Invoke(new W3(poz.X, 0, poz.Z));
            if (e == EtapWroga.Ustawienie && j.PoprzEtap == (int)EtapWroga.Brak) Nadlatuja?.Invoke();
            if (e == EtapWroga.Spada && j.PoprzEtap != (int)EtapWroga.Spada && spadaNagr != null)
            {
                var sp = new AudioStreamPlayer3D { Stream = spadaNagr, Bus = Ustawienia.SzynaEfekty, UnitSize = 40, MaxDistance = 5000 };
                j.Wezel.AddChild(sp); sp.Play(); sp.Finished += sp.QueueFree;
            }
            j.PoprzEtap = etap;
            bool widac = e is not (EtapWroga.Brak or EtapWroga.Zniszczony);
            j.Wezel.Visible = widac;
            if (!widac) { j.Silnik.Playing = false; j.Dym.Emitting = j.Ogien.Emitting = j.Blysk.Emitting = false; j.SladDymu.Przerwij(); j.MaPoprz = false; continue; }
            var q = new Quaternion(t[b + Tel.WrQX], t[b + Tel.WrQY], t[b + Tel.WrQZ], t[b + Tel.WrQW]).Normalized();
            l.P = poz; l.Q = new Kw(q.W, q.X, q.Y, q.Z);
            var p = SamolotWizual.Wek(poz - poczatek);
            if (j.MaPoprz && dt > 0 && (poz - j.PoprzW).Dl > 1e-3) l.Vw = (poz - j.PoprzW) / dt;   // ze świata: przesunięcie początku nie robi skoku
            j.PoprzW = poz;
            j.PoprzPoz = p; j.MaPoprz = true;
            j.Wezel.Position = p;
            j.Wezel.Quaternion = q;
            int fl = (int)t[b + Tel.WrFlagi];
            bool dymi = (fl & 1) != 0, pali = (fl & 2) != 0, spada = (fl & 4) != 0, paliwo = (fl & 16) != 0;
            j.Dym.Emitting = dymi || pali || spada || paliwo;
            var ramp = dymi || pali || spada ? grDymZero : grPara;   // sam wyciek paliwa = jasna mgiełka, nie czarny dym
            if (j.Dym.ColorRamp != ramp) j.Dym.ColorRamp = ramp;
            if (j.Dym.Emitting) j.SladDymu.Krok(j.Wezel, new Vector3(0, 0, -1.2f), new Vector3(0.25f, 0.25f, 0.25f), new Vector3(0, 0.2f, 1));
            else j.SladDymu.Przerwij();
            j.Ogien.Emitting = pali;
            j.Smiglo?.Rotate(Vector3.Forward, (float)dt * (dymi && !pali ? 12f : 45f));
            // stery z grubsza z przechylenia (kąt przechylenia z obrotu)
            var prawo = q * Vector3.Right;
            float prze = Mathf.Asin(Mathf.Clamp(-prawo.Y, -1, 1));
            if (j.LotkaL != null) j.LotkaL.Rotation = new Vector3(Mathf.Clamp(prze * 0.3f, -0.3f, 0.3f), 0, 0);
            if (j.LotkaP != null) j.LotkaP.Rotation = new Vector3(Mathf.Clamp(-prze * 0.3f, -0.3f, 0.3f), 0, 0);
            if (!j.Silnik.Playing) j.Silnik.Play();
            // Doppler liczony sam (pływający początek przesuwa węzły skokiem, więc nie z Godota): prędkości wzdłuż linii słuchacz–źródło
            float dop = 1;
            if (nasV.Dl > 1 && l.Vw.Dl > 1)
            {
                var lin = (poz - nasP).Norm();
                double vs = W3.Dot(l.Vw, lin), vl = W3.Dot(nasV, lin);   // + = oddala się źródło / słuchacz goni źródło
                dop = (float)Math.Clamp((343 + vl) / (343 + vs), 0.6, 1.6);
            }
            j.Dopp += (dop - j.Dopp) * Mathf.Min(1, (float)dt * 6);
            j.Silnik.PitchScale = (spada ? 1.45f : 1.25f) * j.Dopp;
            j.Blysk.Emitting = (fl & 8) != 0;

            // ogień: lufy stałe do przodu, kadencja z zegara
            if ((fl & 8) == 0) { for (int i = 0; i < 4; i++) j.Ulamek[i] = 0.9; continue; }
            var fw = l.Q.Obroc(new W3(0, 0.004, -1)).Norm();
            // perspektywa strzału: blisko/daleko wg odległości od nas; z wnętrza Marinera stłumiona przez poszycie
            int pers = ((poz - nasP).Dl > ZeroBlisko ? 1 : 0) + (zKabiny ? 2 : 0);
            for (int i = 0; i < Mysliwiec.Lufy.Length; i++)
            {
                var (m, br) = Mysliwiec.Lufy[i];
                j.Ulamek[i] += dt * Bronie.Kadencja(br);
                while (j.Ulamek[i] >= 1)
                {
                    j.Ulamek[i] -= 1; j.Nr[i]++;
                    strz.Dodaj(new Pocisk
                    {
                        P = poz + l.Q.Obroc(m) + fw * 1.0, V = l.Vw + fw * Bronie.V0(br), Smuga = j.Nr[i] % Bronie.CoSmuga(br) == 0,
                        Bron = 100 + 10 * k + i, Rodzaj = (byte)br,
                    });
                    bool dz = br == RodzajBroni.Dzialko20;
                    var huk = dz ? j.Huk20 : j.Huk;
                    var zestaw = hukZero[dz ? 1 : 0, pers];
                    huk.Position = SamolotWizual.Wek(m);
                    if (zestaw.Length > 0)
                    {   // nagrania mają już barwę broni — wysokość tylko z Dopplera i drobnego rozrzutu
                        huk.Stream = zestaw[los.Next(zestaw.Length)];
                        huk.PitchScale = j.Dopp * (0.97f + 0.06f * (float)los.NextDouble());
                        huk.VolumeDb = pers % 2 == 1 ? 4 : 0;   // „daleko” jest w pliku ~6 dB ciszej, a odległość i tak tłumi
                    }
                    else { huk.Stream = strzal; huk.PitchScale = dz ? 0.7f : 1.2f; huk.VolumeDb = 0; }
                    huk.Play();
                }
            }
        }
    }
}
