// Dziury w poszyciu i naprawy instalacji w locie (od 2026-12-14).
// Dziury: host zabiera z Systemy.NoweTrafienia wlot pocisku (układ modelu) i kierunek, szuka promieniem prawdziwego poszycia
// w siatce modelu (SamolotWizual.Przebicie), dodaje dziurę wlotową, a dla 7,7 mm także wylotową (ściana, podłoga, druga burta);
// odłamki 20 mm robią do 3 małych przebić w tym, co jest za wyrwą. Tylko wygląd, szkody liczy Sim/SystemyOstrzal.cs.
// Lista (do 64) idzie do shadera samolotu i — przy zmianie — do wszystkich graczy (Siec.WyslijDziury).
// Naprawy: każdy stojący gracz przy uszkodzonej instalacji (≤1,6 m od miejsca pracy) trzyma J; po czasie naprawy host
// łata instalację (Systemy.NaprawInstalacje). Stan instalacji dochodzi do klientów w telemetrii (Tel.Inst0).
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    public const int MaxDziur = 64;
    readonly List<Vector4> dziury = new();          // xyz = środek (układ modelu), w = promień (m)
    readonly List<Vector4> dziuryK = new();         // kierunek lotu pocisku, w = rodzaj (SamolotWizual.UstawDziury)
    readonly Random losDziur = new(41);
    bool dziuryZmiana; double dziuryWyslane; int wersjaNaprawDziur = -1;
    int naprawaNr = -1; double naprawaPostep;

    void UstawDziurySieci()
    {
        siec.DziuryOdebrane += d =>
        {
            if (siec.JestHostem) return;
            dziury.Clear(); dziuryK.Clear();
            for (int i = 0; i + 7 < d.Length && dziury.Count < MaxDziur; i += 8)
            {
                dziury.Add(new Vector4(d[i], d[i + 1], d[i + 2], d[i + 3]));
                dziuryK.Add(new Vector4(d[i + 4], d[i + 5], d[i + 6], d[i + 7]));
            }
            wiz.UstawDziury(dziury, dziuryK);
        };
        siec.NaprawaOdebrana += (id, nr, g) => sys.NaprawInstalacje(nr, new W3(g.X, g.Y, g.Z), sim);
        siec.NowyGracz += () => dziuryZmiana = true;
    }

    void DodajDziure(Vector3 p, float r, Vector3 kier, int rodzaj)
    {
        if (dziury.Count >= MaxDziur)
        {   // pełno: najpierw znika najstarsza mała (7,7 mm)
            int k = Math.Max(0, dziury.FindIndex(d => d.W < 0.03f));
            dziury.RemoveAt(k); dziuryK.RemoveAt(k);
        }
        dziury.Add(new Vector4(p.X, p.Y, p.Z, r));
        dziuryK.Add(new Vector4(kier.X, kier.Y, kier.Z, rodzaj));
        dziuryZmiana = true;
    }

    /// <summary>Host (i lot solo): trafienia → dziury, rozesłanie; po naprawie wszystkiego (F8, nowa misja) dziury znikają.</summary>
    void DziuryHost()
    {
        if (sys.WersjaNapraw != wersjaNaprawDziur)
        {
            wersjaNaprawDziur = sys.WersjaNapraw;
            if (dziury.Count > 0) { dziury.Clear(); dziuryK.Clear(); dziuryZmiana = true; }
            RanyLecz();
        }
        int ile = Math.Min(12, sys.NoweTrafienia.Count);   // na klatkę (seria 20 mm + 7,7 mm to kilka trafień naraz)
        for (int n = 0; n < ile; n++)
        {
            var (wlot, k, r) = sys.NoweTrafienia[n];
            var kier = SamolotWizual.Wek(k).Normalized();
            var w = SamolotWizual.Wek(wlot);
            bool dzialko = r == RodzajBroni.Dzialko20;
            RanyHost(wlot, k, r);
            if (!wiz.Przebicie(w - kier * 3, w + kier * 1.5f, out var p)) p = w;
            float L() => (float)losDziur.NextDouble();
            DodajDziure(p, dzialko ? 0.065f + 0.035f * L() : 0.012f + 0.003f * L(), kier, dzialko ? 2 : 0);
            if (!dzialko && wiz.Przebicie(p + kier * 0.04f, p + kier * 2.5f, out var p2)) DodajDziure(p2, 0.014f + 0.008f * L(), kier, 1);
            for (int i = 0; dzialko && i < 3; i++)
            {   // odłamki: stożek ok. ±35° za wyrwą
                var ko = (kier + new Vector3(L() - 0.5f, L() - 0.5f, L() - 0.5f) * 1.3f).Normalized();
                if (wiz.Przebicie(p + ko * 0.06f, p + ko * 2.5f, out var po)) DodajDziure(po, 0.007f + 0.012f * L(), ko, 1);
            }
        }
        if (ile > 0) sys.NoweTrafienia.RemoveRange(0, ile);
        double teraz = Time.GetTicksMsec() / 1000.0;
        if (dziuryZmiana)
        {
            wiz.UstawDziury(dziury, dziuryK);
            if (teraz - dziuryWyslane > 0.3)
            {
                var d = new float[dziury.Count * 8];
                for (int i = 0; i < dziury.Count; i++) for (int j = 0; j < 4; j++) { d[8 * i + j] = dziury[i][j]; d[8 * i + 4 + j] = dziuryK[i][j]; }
                siec.WyslijDziury(d);
                dziuryWyslane = teraz; dziuryZmiana = false;
            }
        }
    }

    /// <summary>Klient: stan instalacji z telemetrii hosta (do podpowiedzi napraw).</summary>
    void InstalacjeZTelemetrii(float[] tel)
    {
        if (tel.Length < Tel.Ile) return;
        for (int i = 0; i < sys.Instalacje.Length && i < Tel.InstLiczba; i++)
        {
            int b = Tel.Inst0 + Tel.InstIle * i;
            sys.Instalacje[i].Zycie = tel[b];
            sys.Instalacje[i].Miejsce = new W3(tel[b + 1], tel[b + 2], tel[b + 3]);
        }
    }

    void TelemetriaInstalacji(float[] t)
    {
        for (int i = 0; i < sys.Instalacje.Length && i < Tel.InstLiczba; i++)
        {
            var ins = sys.Instalacje[i]; int b = Tel.Inst0 + Tel.InstIle * i;
            t[b] = (float)ins.Zycie; t[b + 1] = (float)ins.Miejsce.X; t[b + 2] = (float)ins.Miejsce.Y; t[b + 3] = (float)ins.Miejsce.Z;
        }
    }

    /// <summary>Naprawa w locie: stoisz przy uszkodzeniu, trzymasz J.</summary>
    void NaprawaLokalna(float dt)
    {
        string opis = "";
        if (!NaZewnatrz && PierwszaPomoc(dt)) { naprawaNr = -1; naprawaPostep = 0; dzwiek.Naprawa(false); hud.NaprawaOpis = pomocOpis; return; }   // Rany.cs: ranny przed instalacją
        if (MojFotel() < 0 && !KameraPoza && Sprawny() && postawa.S is PostawaZalogi.Stan.Stoi or PostawaZalogi.Stan.Trzyma)
        {   // leżący, lecący i zabity nie naprawia
            var rece = MojaPow() >= 0 ? postawa.Srodek - PostawaZalogi.Osie[MojaPow()] * 0.6 : new W3(ja.Poz.X, ja.Poz.Y + 1.2, ja.Poz.Z);
            int best = -1; double bd = 1.6;
            for (int i = 0; i < sys.Instalacje.Length; i++)
            {
                var ins = sys.Instalacje[i];
                if (ins.Stan == StanInstalacji.Sprawna || ins.CzasNaprawy <= 0 || ins.MiejscePracy() is not W3 m) continue;
                double d = (m - rece).Dl;
                if (d < bd) { bd = d; best = i; }
            }
            if (best != naprawaNr) { naprawaNr = best; naprawaPostep = 0; }
            if (best >= 0)
            {
                var ins = sys.Instalacje[best];
                bool trzyma = !hud.Pisze && !hud.MenuWidoczne && Input.IsActionPressed("napraw_inst");
                if (trzyma) naprawaPostep += dt;
                dzwiek.Naprawa(trzyma);
                string stan = ins.Stan == StanInstalacji.Przerwana ? "przerwana" : "uszkodzona";
                opis = trzyma
                    ? $"Naprawiam: {ins.Nazwa} — {naprawaPostep:F0}/{ins.CzasNaprawy:F0} s  ({ins.JakNaprawic})"
                    : $"J (trzymaj) — napraw: {ins.Nazwa} ({stan}) · {ins.JakNaprawic} · ok. {ins.CzasNaprawy:F0} s";
                if (naprawaPostep >= ins.CzasNaprawy)
                {
                    if (siec.JestHostem || siec.Gracze.Count <= 1) sys.NaprawInstalacje(best, rece, sim);
                    else siec.WyslijNaprawe(best, SamolotWizual.Wek(rece));
                    naprawaPostep = 0; naprawaNr = -1;
                }
            }
        }
        else { naprawaNr = -1; naprawaPostep = 0; }
        if (naprawaNr < 0) dzwiek.Naprawa(false);
        hud.NaprawaOpis = opis;
    }
}
