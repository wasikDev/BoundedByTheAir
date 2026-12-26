// Dziury w poszyciu i naprawy instalacji w locie (od 2026-12-14).
// Dziury: host zabiera z Systemy.NoweTrafienia wlot pocisku (układ modelu) i kierunek, szuka promieniem prawdziwego poszycia
// w siatce modelu (SamolotWizual.Przebicie), dodaje dziurę wlotową, a dla 7,7 mm także wylotową (ściana, podłoga, druga burta);
// odłamki 20 i 25 mm robią kilka małych przebić w tym, co jest za wyrwą. Każdy rodzaj pocisku ma własny rozmiar dziury (DziuraPo). Tylko wygląd, szkody liczy Sim/SystemyOstrzal.cs.
// Szyby: przestrzeliny w osobnej liście (Szyby.cs), w sieci dopisane za dziurami.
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
    /// <summary>Rodzaj dziury w shaderze i w sieci: poszarpany wlot odłamka granatu 8 cm (reszta: SamolotWizual.UstawDziury).</summary>
    const float DziuraOdlamka = 0.6f;
    bool dziurySieciZnane;

    /// <summary>Dziura wlotowa: promień (m) od–do, rodzaj w shaderze, promień wylotu od–do (0 = nie wylatuje), ile odłamków za wyrwą.
    /// Rozmiary zgadnięte: kaliber plus rozdarcie, powiększone 2026-12-24 (user: „zbyt delikatne”), 25 mm typ 96 niesie ok. dwa razy cięższy pocisk niż 20 mm typ 99.</summary>
    static (float Od, float Do, float Rodzaj, float WylotOd, float WylotDo, int Odlamki) DziuraPo(RodzajBroni r) => r switch
    {
        RodzajBroni.Dzialko20 => (0.105f, 0.165f, 2, 0, 0, 5),
        RodzajBroni.Dzialko25 => (0.150f, 0.220f, 2, 0, 0, 7),
        RodzajBroni.Km132 => (0.022f, 0.028f, 0, 0.032f, 0.045f, 0),
        RodzajBroni.Odlamek => (0.014f, 0.036f, DziuraOdlamka, 0, 0, 0),
        _ => (0.015f, 0.019f, 0, 0.022f, 0.032f, 0),
    };

    void UstawDziurySieci()
    {
        siec.DziuryOdebrane += d =>
        {
            if (siec.JestHostem) return;
            var stare = new HashSet<Vector4>(dziury);
            var stareSzyby = new HashSet<(Vector4, Vector4)>(wiz.Szyby.Lista);
            dziury.Clear(); dziuryK.Clear(); wiz.Szyby.Wyczysc();
            for (int i = 0; i + 7 < d.Length; i += 8)
            {
                if (d[i + 7] >= Szyby.SiecOd) { wiz.Szyby.DodajZSieci(new Vector4(d[i], d[i + 1], d[i + 2], d[i + 3]), new Vector4(d[i + 4], d[i + 5], d[i + 6], d[i + 7])); continue; }
                if (dziury.Count >= MaxDziur) continue;
                dziury.Add(new Vector4(d[i], d[i + 1], d[i + 2], d[i + 3]));
                dziuryK.Add(new Vector4(d[i + 4], d[i + 5], d[i + 6], d[i + 7]));
            }
            wiz.UstawDziury(dziury, dziuryK); wiz.Szyby.Pokaz();
            // odłamki losuje host, więc klient pokazuje ich uderzenia dopiero po nowych dziurach (nie przy pierwszej liście po dołączeniu)
            for (int i = 0; dziurySieciZnane && i < dziury.Count; i++)
                if (Mathf.Abs(dziuryK[i].W - DziuraOdlamka) < 0.01f && !stare.Contains(dziury[i]))
                    walka.OdlamekTrafil(new Vector3(dziury[i].X, dziury[i].Y, dziury[i].Z), new Vector3(dziuryK[i].X, dziuryK[i].Y, dziuryK[i].Z), vKlatki);
            if (dziurySieciZnane)
                foreach (var s in wiz.Szyby.Lista)
                    if (s.N.W % 1 > 0.25f && !stareSzyby.Contains(s) && wiz.Szyby.Miejsce(s.P, s.N, out var g, out var n)) walka.OdlamekTrafil(g, -n, vKlatki);
            dziurySieciZnane = true;
        };
        siec.NaprawaOdebrana += (id, nr, g) => sys.NaprawInstalacje(nr, new W3(g.X, g.Y, g.Z), sim);
        siec.NowyGracz += () => dziuryZmiana = true;
    }

    void DodajDziure(Vector3 p, float r, Vector3 kier, float rodzaj)
    {
        if (dziury.Count >= MaxDziur)
        {   // pełno: najpierw znika najstarsza mała (od km albo odłamka)
            int k = Math.Max(0, dziuryK.FindIndex(k => k.W < 1.5f));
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
            if (dziury.Count + wiz.Szyby.Ile > 0) { dziury.Clear(); dziuryK.Clear(); wiz.Szyby.Wyczysc(); dziuryZmiana = true; }
            RanyLecz();
        }
        int ile = Math.Min(12, sys.NoweTrafienia.Count);   // na klatkę (seria 20 mm + 7,7 mm to kilka trafień naraz)
        for (int n = 0; n < ile; n++)
        {
            var (wlot, k, r) = sys.NoweTrafienia[n];
            var kier = SamolotWizual.Wek(k).Normalized();
            var w = SamolotWizual.Wek(wlot);
            var dz = DziuraPo(r);
            float L() => (float)losDziur.NextDouble();
            bool trafil = wiz.PrzebicieLubSzyba(w - kier * 3, w + kier * 1.5f, true, out var p, out var szklo);
            RanyHost(wlot, k, r, szklo?.P);
            if (!trafil) continue;   // przeleciał przez tarczę śmigła albo obok blachy: bez śladu w powietrzu
            if (szklo is { } sz)
            {
                wiz.Szyby.Dodaj(sz, r, L()); dziuryZmiana = true;
                if (p.Z < 4.3f && p.Y > 3.3f) sys.Wywolaj(Awaria.SzybaPeknieta, sim);   // oszklenie kabiny pilotów
            }
            else DodajDziure(p, Mathf.Lerp(dz.Od, dz.Do, L()), kier, dz.Rodzaj);
            if (r == RodzajBroni.Odlamek) walka.OdlamekTrafil(p, kier, vKlatki);
            if (dz.WylotDo > 0) Dalej(p + kier * 0.04f, kier, Mathf.Lerp(dz.WylotOd, dz.WylotDo, L()), r);
            for (int i = 0; i < dz.Odlamki; i++)
            {   // odłamki: stożek ok. ±35° za wyrwą
                var ko = (kier + new Vector3(L() - 0.5f, L() - 0.5f, L() - 0.5f) * 1.3f).Normalized();
                Dalej(p + ko * 0.06f, ko, 0.012f + 0.020f * L(), RodzajBroni.Km77);
            }
            void Dalej(Vector3 od, Vector3 k2, float promien, RodzajBroni br)
            {   // co jest za wlotem: ściana, podłoga albo szyba po drugiej stronie
                if (!wiz.PrzebicieLubSzyba(od, od + k2 * 2.5f, true, out var p2, out var sz2)) return;
                if (sz2 is { } s2) { wiz.Szyby.Dodaj(s2, br, L()); dziuryZmiana = true; } else DodajDziure(p2, promien, k2, 1);
            }
        }
        if (ile > 0) sys.NoweTrafienia.RemoveRange(0, ile);
        double teraz = Time.GetTicksMsec() / 1000.0;
        if (dziuryZmiana)
        {
            wiz.UstawDziury(dziury, dziuryK); wiz.Szyby.Pokaz();
            if (teraz - dziuryWyslane > 0.3)
            {
                var d = new float[(dziury.Count + wiz.Szyby.Ile) * 8]; int nr = dziury.Count;
                for (int i = 0; i < dziury.Count; i++) for (int j = 0; j < 4; j++) { d[8 * i + j] = dziury[i][j]; d[8 * i + 4 + j] = dziuryK[i][j]; }
                foreach (var (sp, sn) in wiz.Szyby.Lista) { for (int j = 0; j < 4; j++) { d[8 * nr + j] = sp[j]; d[8 * nr + 4 + j] = sn[j]; } d[8 * nr++ + 7] += Szyby.SiecOd; }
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
        // nic do naprawy i nikt pilny: J otwiera niesioną apteczkę dla siebie
        if (naprawaNr < 0 && !apteczkaJ && !hud.Pisze && !hud.MenuWidoczne && Input.IsActionJustPressed("napraw_inst") && !NaZewnatrz) OtworzNaJ(siec.MojeId);
        hud.NaprawaOpis = opis != "" ? opis : pomocOpis;
    }
}
