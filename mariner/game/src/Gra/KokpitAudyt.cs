// Przegląd klikania (--audyt-klikow=plik.tsv, z --solo i --headless): dla każdego elementu kabiny i każdego fotela w pobliżu
// ile widocznych punktów jego bryły klik naprawdę łapie; osobno ruchome części modelu bez elementu w grze.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Kokpit
{
    /// <summary>Nieprzezroczyste siatki wnętrza, bez postaci załogi (boty siedzą w fotelach).</summary>
    List<BrylaKlik> Zaslony()
    {
        var zaslony = new List<BrylaKlik>();
        foreach (var mi in Siatki(GetParent()))
        {
            if (mi.Mesh == null || mi.Skin != null || !mi.IsVisibleInTree()) continue;   // bez postaci załogi (boty siedzą w fotelach)
            if (mi.MaterialOverride is StandardMaterial3D { Transparency: not BaseMaterial3D.TransparencyEnum.Disabled }) continue;
            bool szklo = mi.Name.ToString().Contains("SZYB", StringComparison.OrdinalIgnoreCase);
            for (int s = 0; s < mi.Mesh.GetSurfaceCount() && !szklo; s++)
                if (mi.GetActiveMaterial(s) is StandardMaterial3D { Transparency: not BaseMaterial3D.TransparencyEnum.Disabled }) szklo = true;
            if (!szklo && SiatkaTrafien(mi.Mesh) is { } t) zaslony.Add(new BrylaKlik(mi, t, mi.Mesh.GetAabb().Grow(0.001f)));
        }
        return zaslony;
    }

    List<BrylaKlik>? przeszkody;
    /// <summary>Nazwy siatek, które przecina odcinek (układ wnętrza), bez samego elementu.</summary>
    public void Przeszkody(Vector3 a, Vector3 b, int bezElementu, HashSet<string> wynik)
    {
        przeszkody ??= Zaslony();
        var swoje = elementy.Find(x => x.Idx == bezElementu);
        foreach (var z in przeszkody)
        {
            if (swoje != null && swoje.Bryly.Exists(x => x.M == z.M)) continue;
            var inv = z.M.GlobalTransform.AffineInverse(); Vector3 p = inv * ToGlobal(a), k = inv * ToGlobal(b);
            if (z.Ramka.IntersectsSegment(p, k) && z.Przeciecie(p, k) != null) wynik.Add(z.M.Name);
        }
    }

    public void AudytKlikow(string plik, IReadOnlyList<Vector3> oczy, IReadOnlyList<string> nazwy)
    {
        var zaslony = Zaslony();
        var sb = new StringBuilder("id\tnazwa\tfotel\todl\tprob\twidoczne\ttrafione\ttrafia_w\trozmiar\tzaslania\tgora_mm\tdol_mm\n");
        string F(float v) => v.ToString("0.000", CultureInfo.InvariantCulture);
        foreach (var e in elementy)
        {
            if (e.Kotwica == null || e.Promien <= 0) continue;
            var punkty = new List<Vector3>();
            float rozm = 0;
            foreach (var b in e.Bryly)
            {
                var f = b.M.Mesh.GetFaces();
                int ile = f.Length / 3, krok = Math.Max(1, ile / 30);
                for (int i = 0; i < ile; i += krok) punkty.Add(b.M.GlobalTransform * ((f[i * 3] + f[i * 3 + 1] + f[i * 3 + 2]) / 3));
                rozm = Math.Max(rozm, b.Ramka.GetLongestAxisSize());
            }
            if (punkty.Count == 0) punkty.Add(e.Kotwica.GlobalPosition);
            var d = Kabina.Def[e.Idx];
            for (int o = 0; o < oczy.Count; o++)
            {
                var oko = ToGlobal(oczy[o]);
                float odl = (e.Kotwica.GlobalPosition - oko).Length();
                if (odl > 1.7f) continue;
                var kto = new Dictionary<string, int>(); int wid = 0, traf = 0; var inne = new SortedDictionary<string, int>();
                foreach (var p in punkty)
                {
                    var kier = p - oko; float dl = kier.Length(); kier /= dl; if (dl > 1.7f) continue;   // drugi komplet dźwigni (mechanik i piloci)
                    bool zasl = false;
                    foreach (var z in e.Bryly.Count > 0 ? zaslony : new())   // element bez siatki: sprawdzamy tylko punkt chwytu
                    {
                        var inv = z.M.GlobalTransform.AffineInverse();
                        Vector3 a = inv * (oko + kier * 0.05f), k = inv * (oko + kier * (dl - 0.003f));
                        if (z.Ramka.IntersectsSegment(a, k) && z.Przeciecie(a, k) != null) { zasl = true; kto[z.M.Name] = kto.GetValueOrDefault(z.M.Name) + 1; break; }
                    }
                    if (zasl) continue;
                    wid++;
                    int c = Celuj(oczy[o], (GlobalBasis.Inverse() * kier).Normalized());
                    if (c == e.Idx) traf++;
                    else { string n = c < 0 ? "-" : Kabina.Def[c].Id; inne[n] = inne.GetValueOrDefault(n) + 1; }
                }
                sb.Append($"{d.Id}\t{d.Nazwa}\t{nazwy[o]}\t{F(odl)}\t{punkty.Count}\t{wid}\t{traf}\t{string.Join(",", System.Linq.Enumerable.Select(inne, x => x.Key + ":" + x.Value))}\t{F(rozm)}\t{string.Join(",", System.Linq.Enumerable.Take(System.Linq.Enumerable.OrderByDescending(kto, x => x.Value), 2))}\t{Zapas(e, oczy[o])}\n");
            }
        }
        System.IO.File.WriteAllText(plik, sb.ToString());
        var uzyte = new HashSet<Node>();
        foreach (var e in elementy) { foreach (var (n, _, _) in e.Czesci) uzyte.Add(n); if (e.Kotwica != null) uzyte.Add(e.Kotwica); foreach (var k in e.Kotwice) uzyte.Add(k); }
        var wolne = new StringBuilder();
        foreach (var (nm, n) in wezly)
        {
            if (!IsInstanceValid(n)) continue;
            bool u = false;
            for (Node? x = n; x != null && x != this; x = x.GetParent()) if (uzyte.Contains(x)) { u = true; break; }
            if (u) continue;
            var p = ToLocal(n.GlobalPosition);
            wolne.Append($"{nm}\t{n.GetClass()}\t{n.GetParent().Name}\t{F(p.X)}\t{F(p.Y)}\t{F(p.Z)}\t{F((n as MeshInstance3D)?.Mesh?.GetAabb().GetLongestAxisSize() ?? 0)}\n");
        }
        System.IO.File.WriteAllText(plik + ".wolne", wolne.ToString());
        GD.Print("AUDYT zapisany: " + plik);
    }

    /// <summary>Ile milimetrów nad i pod widoczną częścią (w pionie ekranu, przez jej środek) klik jeszcze łapie ten element; równe = obszar nieprzesunięty.</summary>
    string Zapas(ElWiz e, Vector3 oko)
    {
        if (e.Bryly.Count == 0 || (PozycjaElementu(e.Idx)!.Value - oko).Length() > 1.3f) return "\t";
        var kier = ToLocal(e.Bryly[0].M.GlobalTransform * e.Bryly[0].Ramka.GetCenter()) - oko;
        float odl = kier.Length(); kier /= odl;
        var gora = kier.Cross(Vector3.Up).Cross(kier).Normalized();
        int b0 = 999, b1 = -999, k0 = 999, k1 = -999;                 // [mm] zakres bryły i zakres kliku
        for (int i = -60; i <= 60; i += 2)
        {
            var d = (kier * odl + gora * i * 0.001f).Normalized();
            if (TrafionaBryla(e, ToGlobal(oko), ToGlobal(oko + d * ZasiegReki)) != null) { b0 = Math.Min(b0, i); b1 = Math.Max(b1, i); }
            if (Celuj(oko, d) == e.Idx) { k0 = Math.Min(k0, i); k1 = Math.Max(k1, i); }
        }
        return b0 > b1 || k0 > k1 ? "\t" : $"{k1 - b1}\t{b0 - k0}";
    }
}
