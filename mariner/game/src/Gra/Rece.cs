// Dłonie załogi przy przełącznikach: kto ruszył elementem kabiny → jego postać sięga do niego (PostacSieganie.cs).
// Host zna sprawcę (gracz: nadawca zmiany, bot: BotyZalogi.Ruchy i Systemy.RuchyMechanika) i rozsyła go przez Siec.ReceHost.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    string audytSiegania = "", siegaTest = ""; bool logRece;   // --log-rece: próby sieci
    float kluczPoprz;

    void RecePrzygotuj()
    {
        PostacModel.Miejsce = (i, skad) => kokpit.MiejsceChwytu(i, skad);
        PostacModel.Wcisniety = i => kokpit.Wcisniety(i);
        siec.RekaOdebrana += (kto, i) => Dlon(kto, i);
        boty.Ruchy = (st, i) => siec.ReceHost(Siec.IdBota(KluczeFoteli.IndexOf(st)), i);
        sys.RuchyMechanika = new List<int>();
    }

    /// <summary>Host: to, co przestawił mechanik komputerowy, robi dłoń bota-mechanika (jeśli siedzi przy pulpicie).</summary>
    void RuchyMechanikaHost()
    {
        if (sys.RuchyMechanika is not { Count: > 0 } r) return;
        if (boty.Ma("engineer") && !(boty.Chod?.PozaFotelem ?? false))
            foreach (int i in r) siec.ReceHost(Siec.IdBota(KluczeFoteli.IndexOf("engineer")), i);
        r.Clear();
    }

    /// <summary>Ten gracz rusza elementem: element od razu, dłoń własnej postaci (widać ją tylko z zewnątrz); host mówi reszcie.</summary>
    void MojaDlon(int idx)
    {
        kokpit.BezCzekania(idx);
        if (siec.JestHostem || !siec.Polaczony) siec.ReceHost(siec.MojeId, idx);
        else Dlon(siec.MojeId, idx);
    }

    void Dlon(long kto, int idx)
    {
        bool ja = kto == siec.MojeId;
        var a = ja ? mojAwatar : awatary.GetValueOrDefault(kto);
        if (a?.GetNodeOrNull<PostacModel>("Model") is not { } pm || !MozeSiegac(kto)) return;
        float trzymaj = Kabina.Def[idx].Id == "RADIO_KLUCZ" ? 3f : Kabina.Def[idx].Rodzaj == RodzajEl.Ciagly ? 0.7f : 0;
        float? za = pm.Siegnij(idx, trzymaj);
        if (za is float t && !ja) kokpit.CzekajNaDlon(idx, t);
        if (logRece) GD.Print($"DLON {(ja ? "ja" : kto.ToString())} {Kabina.Def[idx].Id} za={za?.ToString("0.00", CultureInfo.InvariantCulture) ?? "nie sięga"}");
    }

    /// <summary>Przytomny i siedzi albo stoi na podłodze (nie leży, nie leci, nie płynie).</summary>
    bool MozeSiegac(long id)
    {
        var g = id < 0 ? siec.Boty.GetValueOrDefault((int)(-100 - id)) : siec.Gracze.GetValueOrDefault(id);
        if (g == null || !g.Sprawny) return false;
        if (id == siec.MojeId) return MojFotel() >= 0 || !NaZewnatrz && postawa.Kod == 0;
        return g.Fotel >= 0 || g.Postawa == 0;
    }

    void ReceKlatka()
    {
        foreach (var (id, a) in awatary)
            if (!MozeSiegac(id) && a.GetNodeOrNull<PostacModel>("Model") is { } pm) pm.PrzerwijSieganie();
        if (mojAwatar != null && !MozeSiegac(siec.MojeId)) mojAwatar.GetNodeOrNull<PostacModel>("Model")?.PrzerwijSieganie();
        // klucz telegraficzny rusza też automat: dłoń trzyma na nim ten, kto siedzi przy radiu (stan kabiny i tak ma każdy)
        float klucz = sys.K.W[Kabina.I("RADIO_KLUCZ")];
        if (klucz != kluczPoprz)
        {
            kluczPoprz = klucz; int f = KluczeFoteli.IndexOf("radio");
            foreach (var (id, a) in awatary)
                if ((siec.Gracze.GetValueOrDefault(id) ?? siec.Boty.GetValueOrDefault((int)(-100 - id)))?.Fotel == f && MozeSiegac(id)) a.GetNodeOrNull<PostacModel>("Model")?.Siegnij(Kabina.I("RADIO_KLUCZ"), 3f);
        }
        if (siegaTest != "" && czasGry > 1)
            foreach (var kv in siegaTest.Split(','))   // zrzuty: --siega=stanowisko:ELEMENT,… dłoń siedzącego leży na elemencie
                if (kv.Split(':') is { Length: 2 } p && Kabina.Jest(p[1])) Dlon(siec.Gracze.Values.FirstOrDefault(g => g.Id != siec.MojeId && g.Fotel == KluczeFoteli.IndexOf(p[0]))?.Id ?? Siec.IdBota(KluczeFoteli.IndexOf(p[0])), Kabina.I(p[1]));
        if (audytSiegania != "" && czasGry > 2) { AudytSiegania(audytSiegania); audytSiegania = ""; GetTree().Quit(); }
    }

    /// <summary>--audyt-siegania=plik.tsv (z --headless --solo): dla każdego stanowiska i elementu w jego zasięgu, ile palcom brakuje
    /// i przez jakie siatki przechodzi ręka w chwili dotyku i w połowie drogi.</summary>
    void AudytSiegania(string plik)
    {
        var a = ZrobAwatar("bot"); wnetrze.AddChild(a);
        var pm = a.GetNode<PostacModel>("Model");
        string F(float v) => v.ToString("0.000", CultureInfo.InvariantCulture);
        var sb = new StringBuilder("stanowisko\tid\todl_oczu\treka\tbrak\tsklon_st\tkolizje\tkolizje_droga\tpalce\tprzes\ttulow\ttyl\n");
        for (int f = 0; f < Fotele.Count; f++)
        {
            UstawAwatar(a, f, Vector3.Zero, KierFoteli[f], 0, true);
            for (int i = 0; i < Kabina.Ile; i++)
            {
                if (kokpit.PozycjaElementu(i) is not { } poz || kokpit.MiejsceChwytu(i, Fotele[f]) is not { } mc) continue;
                float odl = mc.P.DistanceTo(Fotele[f]);
                if (odl > Kokpit.ZasiegReki) continue;
                bool blizej = false; for (int g = 0; g < Fotele.Count; g++) if (g != f && kokpit.MiejsceChwytu(i, Fotele[g]) is { } mg && mg.P.DistanceTo(Fotele[g]) < odl - 0.15f) blizej = true;
                if (blizej) continue;
                pm.Siedzi(KluczeFoteli[f], true);
                string Kol((int Reka, Vector3 Bark, Vector3 Lokiec, Vector3 Nadg, Vector3 Palce, float Brak, float Sklon, Vector3 Biodra, Vector3 Oczy, float Przes) r)
                {
                    var t = a.Transform; var k = (r.Palce - r.Nadg).Normalized();
                    var s = new HashSet<string>();
                    kokpit.Przeszkody(t * r.Bark, t * r.Lokiec, i, s); kokpit.Przeszkody(t * r.Lokiec, t * r.Nadg, i, s); kokpit.Przeszkody(t * r.Nadg, t * (r.Palce - k * 0.03f), i, s);
                    return string.Join(",", s);
                }
                if (pm.Sprawdz(i) is not { } w) { sb.Append($"{KluczeFoteli[f]}\t{Kabina.Def[i].Id}\t{F(odl)}\t-\t9\t0\t\t\t\t0\t\t0\n"); continue; }
                float tyl = pm.TylMiednicy;
                string k1 = Kol(w), k2 = pm.Sprawdz(i, 0.5f) is { } w2 ? Kol(w2) : "";
                var ciasno = new HashSet<string>();   // tułów i głowa
                if (w.Przes > 0.01f) { pm.Sprawdz(i); kokpit.Przeszkody(a.Transform * (w.Biodra + Vector3.Up * 0.15f), a.Transform * w.Oczy, i, ciasno); }
                var pp = a.Transform * w.Palce;
                sb.Append($"{KluczeFoteli[f]}\t{Kabina.Def[i].Id}\t{F(odl)}\t{"LP"[w.Reka]}\t{F(w.Brak)}\t{Mathf.RadToDeg(w.Sklon):0}\t{k1}\t{k2}\t{F(pp.X)},{F(pp.Y)},{F(pp.Z)}\t{F(w.Przes)}\t{string.Join(",", ciasno)}\t{F(tyl)}\n");
            }
        }
        System.IO.File.WriteAllText(plik, sb.ToString());
        GD.Print("AUDYT SIEGANIA zapisany: " + plik);
    }
}
