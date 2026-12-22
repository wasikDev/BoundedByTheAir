// Próby sieci bez ludzi: kilka kopii gry na jednym komputerze zapisuje swój obraz stanu, a skrypt je porównuje
// (tools/siec/proba_sieci.sh). Flagi: --slad=plik.jsonl (co 1 s czasu symulacji: gracze, boty, kabina, telemetria, km, dziury, pogoda),
// --wrog_ciagle (host: nowa para Zero, gdy nie ma żadnego), --celuj (lokalny strzelec sam celuje z wyprzedzeniem w najbliższe Zero i trzyma spust, gdy lufa doszła).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    string sladPlik = ""; double sladNast = double.NaN; bool celujTest, celujOgien, wrogCiagle;
    int trafienLokalnie, trafienZdalnie, trafienZdalnieUHosta, meldunkowRazem;   // trafienia w Zero: własnego km u klienta; przyjęte u hosta od strzelców-graczy; te same serie policzone u hosta

    readonly Dictionary<int, W3> vCelu = new();

    void FlagiProby()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--slad=")) sladPlik = a[7..];
            else if (a == "--celuj") celujTest = true;
            else if (a == "--wrog_ciagle") wrogCiagle = true;
        }
        if (sladPlik != "") siec.MeldunekOdebrany += _ => meldunkowRazem++;
    }

    void SladSieci(float[] tel, double czas, W3 poz)
    {
        if (sladPlik == "" || tel.Length < Tel.Ile) return;
        if (double.IsNaN(sladNast) || czas < sladNast - 2) sladNast = Math.Ceiling(czas);
        if (czas < sladNast) return;
        if (wrogCiagle && siec.JestHostem && !sys.WrogJest && czas > 5) sys.WrogTeraz(sim);
        double nr = sladNast; sladNast = Math.Floor(czas) + 1;
        var o = new Dictionary<string, object>
        {
            ["t"] = nr, ["zegar"] = Time.GetTicksMsec() / 1000.0, ["czas"] = czas, ["ja"] = siec.NazwaLokalna, ["host"] = siec.JestHostem,
            ["poz"] = new[] { poz.X, poz.Y, poz.Z },
            ["gracze"] = siec.Gracze.Values.Select(g => $"{g.Nazwa}:{g.Fotel}:{g.Rana}").OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            ["boty"] = siec.Boty.Select(b => $"{b.Key}:{b.Value.Fotel}").OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            ["kabina"] = sys.K.W.Select(v => MathF.Round(v, 4)).ToArray(),
            ["tel"] = tel.Select(v => float.IsFinite(v) ? v : -9999f).ToArray(),
            ["dziury"] = dziury.Count,
            ["amunicja"] = new object[] { siec.StojakAmunicji, siec.Gracze.Values.Count(g => g.Niesie) },
            ["km"] = strz.St.Values.ToDictionary(k => k.Klucz, k => new object[] { k.Spust, (int)k.Km.Stan, k.Km.Amunicja, k.Km.Skrzynki, Math.Round(k.Az, 3), Math.Round(k.El, 3) }),
            ["pogoda"] = new object[] { Sim.Pogoda.Kod, Sim.Pogoda.Ziarno, Math.Round(Sim.Pogoda.WiatrZ, 1), Math.Round(Sim.Pogoda.WiatrKt, 1) },
            ["morze"] = Math.Round(Ocean.Stan, 3), ["fala"] = Math.Round(Ocean.Wysokosc(100, 200, nr), 3),
            ["meldunki"] = meldunkowRazem, ["trafLok"] = trafienLokalnie, ["trafZdal"] = trafienZdalnie, ["trafZdalHost"] = trafienZdalnieUHosta, ["raport"] = raport?.Koncowy ?? false, ["status"] = siec.Status,
        };
        System.IO.File.AppendAllText(sladPlik, JsonSerializer.Serialize(o) + "\n");
    }

    /// <summary>Próba --celuj: wzrok w punkt spotkania pocisku z najbliższym Zero (widzianym u tego gracza).</summary>
    void CelujProba(Strzelanie.Stanowisko s, W3 vNas)
    {
        celujOgien = false;
        Mysliwiec? cel = null; double naj = 900;
        foreach (var l in wrog.Lustra) if (l.Walczy && (l.P - pozKlatki).Dl is double d && d < naj) { naj = d; cel = l; }
        if (cel == null) return;
        var wylot = pozKlatki + qKlatki.Obroc(new W3(s.Os.X, s.Os.Y, s.Os.Z) - sim.SrodekMasyModelu);
        var vC = vCelu.GetValueOrDefault(cel.Nr, cel.Vw); vC += (cel.Vw - vC) * 0.15; vCelu[cel.Nr] = vC;   // wygładzona: klatki mają różny czas
        var k = cel.P - wylot;
        for (int i = 0; i < 4; i++)
        {   // próbny pocisk z oporem i opadem: poprawka o tyle, ile minął cel
            var p = new Pocisk { P = wylot, V = vNas + k.Norm() * Km.V0 };
            var c = cel.P; double d2 = double.MaxValue; var chyb = W3.Zero;
            for (int n = 0; n < 150; n++)
            {
                p.Krok(0.01); c += vC * 0.01;
                var r = c - p.P;
                if (r.Dl2 > d2) break;
                d2 = r.Dl2; chyb = r;
            }
            k = k.Norm() * naj + chyb;
        }
        (ja.Yaw, ja.Pitch) = WzrokZ(qKlatki.OdwrocObroc(k));
        var (az, el) = KatyLufy(s.Klucz, ja.Yaw, ja.Pitch);
        celujOgien = Mathf.Abs(Mathf.Wrap(az - s.Az, -Mathf.Pi, Mathf.Pi)) < 0.02f && Mathf.Abs(el - s.El) < 0.02f;
    }
}
