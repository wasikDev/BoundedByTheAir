// Skok ze spadochronem (od 2026-12-24): obraz i sieć. Ruch liczy Sim/PozaSamolotem.cs, każdy gracz swój; do innych idzie położenie
// w świecie (InfoGracza.Srodek) i napełnienie czaszy (Obnizenie), bo samolot leci dalej i układ samolotu skacze razem z nim.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    readonly Dictionary<long, Spadochron> czasze = new();
    readonly List<(Spadochron S, W3 Gdzie)> czaszeOpadle = new();
    readonly Dictionary<Node3D, W3> skoczkowie = new();   // wygładzone położenie awatara w świecie

    bool WSwiecie => zew is { WSwiecie: true };
    static W3 GdzieGracz(InfoGracza g) => W(g.Srodek);

    /// <summary>Kołysanie pod czaszą: mocne po otwarciu, potem lekkie. Kąty w radianach (przód–tył, boki).</summary>
    Vector2 Kolysanie(double odOtwarcia, float nap, long id)
    {
        float a = nap * (0.045f + 0.22f * Mathf.Exp(-(float)odOtwarcia / 7)); float t = (float)czasGry;
        return new Vector2(a * Mathf.Sin(t * 1.35f + id % 7), a * 0.7f * Mathf.Sin(t * 1.13f + 1.7f + id % 5));
    }
    static Basis Przechyl(Vector2 k) => new Basis(Vector3.Right, k.X) * new Basis(Vector3.Back, k.Y);

    /// <summary>Host: skok (arg 0) albo uderzenie skoczka o wodę lub ląd (arg = prędkość × 100, skala RanyZalogi.Uderzenie).</summary>
    void SkokHost(long kto, int arg)
    {
        if (!siec.Gracze.TryGetValue(kto, out var g)) return;
        if (arg == 0) siec.WyslijMeldunek($"{g.Nazwa} opuścił samolot w locie!");
        else RanyUderzenie(kto, arg / 100.0, "uderzył o powierzchnię bez otwartego spadochronu, nie żyje!");
    }

    /// <summary>Co klatkę po ruchu: czasze wszystkich skoczków i te, które opadły.</summary>
    void RysujSpadochrony(double dt)
    {
        var teraz = new HashSet<long>();
        void Czasza(long id, W3 stopy, float yaw, float nap, double odOtw)
        {
            teraz.Add(id);
            if (!czasze.TryGetValue(id, out var s)) { s = new Spadochron(); AddChild(s); czasze[id] = s; }
            s.Transform = new Transform3D(new Basis(Vector3.Up, yaw) * Przechyl(Kolysanie(odOtw, nap, id)), SamolotWizual.Wek(stopy - poczatek));
            s.Ustaw(nap, czasGry, kamera.Position.DistanceTo(s.Position)); czaszaGdzie[id] = stopy;
        }
        if (zew is { Otwarty: true }) Czasza(siec.MojeId, zew.Swiat, KursKlatki() + yawCzaszy, (float)zew.Wypelnienie, zew.CzasOtwarcia);
        foreach (var g in siec.Gracze.Values)
            if (g.Id != siec.MojeId && g.Fotel < 0 && g.Postawa == PozaSamolotem.KodSpadochron)
                Czasza(g.Id, awatary.TryGetValue(g.Id, out var a) && skoczkowie.TryGetValue(a, out var p) ? p : GdzieGracz(g), KursKlatki() + g.Yaw, g.Obnizenie, g.Obnizenie < 1 ? 0 : 20);
        foreach (long id in new List<long>(czasze.Keys))
            if (!teraz.Contains(id)) { czaszeOpadle.Add((czasze[id], czaszaGdzie[id])); czasze.Remove(id); }
        var w = sim.Wiatr.Sredni(3);
        for (int i = czaszeOpadle.Count - 1; i >= 0; i--)
        {
            var (s, gdzie) = czaszeOpadle[i];
            gdzie.Y = Math.Max(Fala(gdzie.X, gdzie.Z), Atole.WysokoscDna(gdzie.X, gdzie.Z) ?? -99) + 0.05;
            s.Position = SamolotWizual.Wek(gdzie - poczatek);
            if (!s.Opadnij((float)dt, V3(w))) { s.QueueFree(); czaszeOpadle.RemoveAt(i); }
        }
    }
    readonly Dictionary<long, W3> czaszaGdzie = new();
    float yawCzaszy;   // kurs uprzęży: głowa się rozgląda, czasza dochodzi powoli

    void SprzatnijSpadochrony()
    {
        foreach (var s in czasze.Values) s.QueueFree(); czasze.Clear();
        foreach (var (s, _) in czaszeOpadle) s.QueueFree(); czaszeOpadle.Clear();
    }

    /// <summary>Awatar poza samolotem i niezwiązany z nim (spada, wisi pod czaszą, płynie, stoi na wysepce): najpierw ustawiany
    /// względem świata, na końcu przeliczany do układu samolotu, w którym leżą węzły postaci.</summary>
    void AwatarWSwiecie(Node3D a, byte kod, W3 gdzie, float yaw, float pitch, float nap, long id, bool gladko)
    {
        if (ragdolle.Remove(a)) PrzywrocCzesci(a);
        float dt = (float)GetProcessDeltaTime();
        W3 przed = skoczkowie.TryGetValue(a, out var b0) ? b0 : gdzie, p = gladko && (gdzie - przed).Dl < 40 ? przed + (gdzie - przed) * (1 - Math.Exp(-10 * dt)) : gdzie;
        skoczkowie[a] = p;
        float yawS = KursKlatki() + yaw, droga = (float)Math.Sqrt((p.X - przed.X) * (p.X - przed.X) + (p.Z - przed.Z) * (p.Z - przed.Z));
        UstawAwatar(a, -1, Vector3.Zero, yawS, kod == PozaSamolotem.KodPlywa ? 0 : pitch, true);
        if (kod == PozaSamolotem.KodPlywa) UlozPlywaka(a, yawS, dt > 1e-5f && droga < 3 ? droga / dt : 0, dt);
        else if (kod == PozaSamolotem.KodLad)
        {
            float ile = droga < 2 && !NaLodzi(p) ? droga : 0; KrokiAwatara(a, ile);
            KrokInnego(a, id, p, ile, dt > 1e-5f ? ile / dt : 0);   // GraWnetrza.cs
        }
        else if (kod == PozaSamolotem.KodSiedzi)
        {   // miejsce i kierunek z tabeli siedzeń, z sieci tylko dokąd patrzy
            var sd = BazaLadowa.Siedzenia[Math.Clamp((int)nap, 0, BazaLadowa.Siedzenia.Count - 1)];
            a.Basis = new Basis(Vector3.Up, (float)sd.Yaw); BazaWizual.Usadz(a, Vector3.Zero, (float)czasGry + id % 7, false, (float)sd.H, (Mathf.Clamp(Mathf.Wrap(yawS - (float)sd.Yaw, -Mathf.Pi, Mathf.Pi), -1.2f, 1.2f), pitch));
        }
        else
        {
            bool wisi = kod == PozaSamolotem.KodSpadochron && nap > 0.25f;
            float u = Mathf.Sin((float)czasGry * (wisi ? 1.3f : 7) + id % 5);
            if (wisi) a.Basis = new Basis(Vector3.Up, yawS) * Przechyl(Kolysanie(nap < 1 ? 0 : 20, nap, id));
            else { a.Basis = new Basis(Vector3.Up, yawS) * new Basis(Vector3.Right, -1.35f + 0.06f * u); a.Position = new Vector3(0, 0.9f, 0) - a.Basis * new Vector3(0, 0.9f, 0); }
            foreach (var (l, z) in new[] { ("L", -1f), ("P", 1f) })
            {   // pod czaszą dłonie na taśmach nad barkami; w spadaniu ręce i nogi rozrzucone
                if (a.GetNodeOrNull<Node3D>("Biodra/Reka" + l) is Node3D rk) rk.Rotation = wisi ? new Vector3(2.75f, 0, 0) : new Vector3(0.5f, 0, z * (1.5f + 0.08f * u));
                if (a.GetNodeOrNull<Node3D>($"Biodra/Reka{l}/Przedramie") is Node3D pr) pr.Rotation = new Vector3(wisi ? 0.35f : 0.7f, 0, 0);
                if (a.GetNodeOrNull<Node3D>("Udo" + l) is Node3D ud) ud.Rotation = wisi ? new Vector3(0.18f + 0.06f * u * z, 0, 0) : new Vector3(-0.1f, 0, z * 0.35f);
                if (a.GetNodeOrNull<Node3D>($"Udo{l}/Lydka") is Node3D ly) ly.Rotation = new Vector3(wisi ? -0.35f : -0.7f, 0, 0);
            }
            if (!wisi && a.GetNodeOrNull<Node3D>("Biodra/Glowa") is Node3D gl) gl.Rotation = new Vector3(0.6f, 0, 0);
        }
        var r = RamaKlatki(); var q = SamolotWizual.Kwat(r.Q).Inverse();
        a.Transform = new Transform3D(new Basis(q) * a.Basis, V3(r.Model(p)) + q * a.Position);
    }
}
