// Dźwięki z biblioteki nagrań (ElevenLabs, 2026-12-19; przygotowanie: tools/audio/przygotuj_biblioteke.py → assets/audio/biblioteka/).
// Wszystko sterowane telemetrią, jak reszta dźwięku samolotu: host i klienci słyszą to samo bez dodatkowego ruchu w sieci.
// Zdrowy silnik ze śmigłem od 2026-12-22 gra z pętli R-2600 (DzwiekSilniki.cs); bez ich plików wraca dawny sposób:
// Silnik: trzy barwy (jałowy / przelot / start) przenikane wg obrotów i strojone obrotami — pomiar pokazał, że nagrania
// „600…2600 obr/min” mają tę samą wysokość, więc wysokość daje strojenie. Synteza samolotu wyłączona (prośba użytkownika).
// Do tego szarpanie i przerywanie przy spadku sprawności, wiatrak bez zapłonu, rozrusznik, zaskok, wyłączenie, awaria,
// chorągiewka. Woda: postój / kołowanie / ślizg wg prędkości, uderzenie dna przy przyziemieniu. W kabinie: skrzypienie
// kadłuba przy przeciążeniu, wiatr, linki sterów (wolant i kolumna), silnik klap, pompa paliwa, kroki.
// Brak pliku = ten element milczy (a synteza gra jak dawniej, jeśli nie ma żadnego nagrania silnika).
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Audio;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Dzwiek
{
    const string Katalog = "res://assets/audio/biblioteka/";
    bool biblioteka;

    double linaCd, wioslaCd;

    // na silnik: [0..2] barwy silnika, [3] szarpie, [4] przerywa, [5..7] śmigło nisko/średnio/wysoko, [8] wiatrak
    const int IleWarstw = 9;
    static readonly double[] ObrSilnika = { 800, 2100, 2600 }, ObrSmigla = { 1200, 2000, 2600 };
    readonly AudioStreamPlayer3D[,] warstwa = new AudioStreamPlayer3D[2, IleWarstw];
    readonly double[,] glW = new double[2, IleWarstw];
    readonly AudioStreamPlayer3D?[] rozrusznik = new AudioStreamPlayer3D?[2], zdarzenie = new AudioStreamPlayer3D?[2];
    AudioStream? sRozr, sZaskok, sZaskokCieply, sWylacz, sAwaria, sChor, sUderzenie;

    // [0] woda postój, [1] kołowanie, [2] ślizg, [3] skrzyp kadłuba, [4] wiatr w kabinie, [5] wiatr na zewnątrz
    readonly AudioStreamPlayer?[] tlo = new AudioStreamPlayer?[6];
    readonly double[] glT = new double[6];
    // [0] wolant, [1] kolumna, [2] klapy, [3] pompa paliwa
    readonly AudioStreamPlayer3D?[] mech = new AudioStreamPlayer3D?[4];
    readonly double[] glM = new double[4];
    AudioStreamPlayer? krokGracz, alarmGracz, naprawaGracz;
    readonly AudioStream?[] kroki = new AudioStream?[4];
    int krokNr;
    readonly Random losKrok = new(19);

    readonly bool[] pRozr = new bool[2], pDziala = new bool[2], pChor = new bool[2];
    float pPrze, pPoch, pKlapy;
    double odStartu;

    /// <summary>Nagranie z biblioteki w pętli dla odtwarzaczy spoza tej klasy; brak pliku = null.</summary>
    public static AudioStream? Petla(string nazwa) => Nagranie(nazwa, true);

    static AudioStream? Nagranie(string nazwa, bool petla)
    {
        string p = Katalog + nazwa + ".ogg";
        if (!ResourceLoader.Exists(p)) return null;
        var s = GD.Load<AudioStream>(p);
        if (s is AudioStreamOggVorbis o) o.Loop = petla;
        return s;
    }

    AudioStreamPlayer3D Gracz3DB(AudioStream? st, Vector3 poz, string szyna, float unit = 25, float zasieg = 6000)
    {
        var p = new AudioStreamPlayer3D
        {
            Stream = st, Position = poz, Bus = szyna, UnitSize = unit, MaxDb = 6, VolumeDb = -80,
            AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance, MaxDistance = zasieg,
        };
        AddChild(p);
        return p;
    }

    void ZbudujBiblioteke(Geometria geo)
    {
        string[] nazwy = { "silnik_jalowy", "silnik_przelot", "silnik_start", "silnik_szarpie", "silnik_przerywa", "smiglo_nisko", "smiglo_srednio", "smiglo_wysoko", "smiglo_wiatrak" };
        var st = new AudioStream?[IleWarstw];
        for (int k = 0; k < IleWarstw; k++) st[k] = Nagranie(nazwy[k], true);
        biblioteka = st[1] != null && st[6] != null;
        if (!biblioteka) return;
        petleSilnika = PetlaR2600("r2600_kab_2200_mocno") != null && PetlaR2600("r2600_zewn_2200_mocno") != null;
        if (petleSilnika) st[0] = st[1] = st[2] = null;   // zdrowy silnik gra z pętli R-2600 (DzwiekSilniki.cs)
        string[] strony = { "L", "R" };
        for (int i = 0; i < 2; i++)
        {
            var poz = geo.Smigla.TryGetValue(strony[i], out var sm) ? new Vector3((float)sm.Srodek[0], (float)sm.Srodek[1], (float)sm.Srodek[2] + 1.5f) : new Vector3(i == 0 ? -4.4f : 4.4f, 5.5f, 4f);
            for (int k = 0; k < IleWarstw; k++)
            {
                warstwa[i, k] = Gracz3DB(st[k], k >= 5 ? poz - new Vector3(0, 0, 1.5f) : poz, Ustawienia.SzynaSamolot);
                if (st[k] != null) warstwa[i, k].Play(i == 0 ? 0 : 3.7f);   // drugi silnik od innego miejsca nagrania, żeby nie dudniły identycznie
            }
            ZbudujPetleSilnika(i, poz);
            rozrusznik[i] = Gracz3DB(null, poz, Ustawienia.SzynaSamolot);
            zdarzenie[i] = Gracz3DB(null, poz, Ustawienia.SzynaSamolot);
        }
        sRozr = Nagranie("silnik_rozrusznik", false); sZaskok = Nagranie("silnik_zaskok", false); sZaskokCieply = Nagranie("silnik_zaskok_cieply", false);
        sWylacz = Nagranie("silnik_wylaczenie", false); sAwaria = Nagranie("silnik_awaria", false); sChor = Nagranie("choragiewka", false);
        sUderzenie = Nagranie("woda_uderzenie", false);

        string[] tla = { "woda_postoj", "woda_kolowanie", "woda_slizg", "kadlub_skrzyp", "wiatr_kabina", "wiatr_zewn" };
        for (int k = 0; k < tla.Length; k++)
        {
            var s = Nagranie(tla[k], true);
            if (s == null) continue;
            tlo[k] = new AudioStreamPlayer { Stream = s, Bus = k == 3 ? Ustawienia.SzynaEfekty : Ustawienia.SzynaSamolot, VolumeDb = -80, Autoplay = true };
            AddChild(tlo[k]);
        }
        // wolant i kolumna przy pilotach, silnik klap w kadłubie pod skrzydłem, pompy przy zbiornikach kadłubowych nad redanem
        var kokpit = Gra.Fotele.Count > 0 ? (Gra.Fotele[0] + (Gra.Fotele.Count > 1 ? Gra.Fotele[1] : Gra.Fotele[0])) / 2 + new Vector3(0, -0.6f, -0.4f) : new Vector3(0, 3.0f, 3.0f);
        Vector3[] gdzie = { kokpit, kokpit, new Vector3(0, 4.3f, 7.5f), new Vector3(0, 1.4f, 9.8f) };
        string[] mn = { "wolant", "kolumna", "klapy", "pompa_elektryczna" };
        for (int k = 0; k < mech.Length; k++)
        {
            var s = Nagranie(mn[k], true);
            if (s == null) continue;
            mech[k] = Gracz3DB(s, gdzie[k], Ustawienia.SzynaEfekty, 1.5f, 25);
            mech[k]!.Play();
        }
        for (int k = 0; k < kroki.Length; k++) kroki[k] = Nagranie($"krok_{k}", false);
        krokGracz = new AudioStreamPlayer { Bus = Ustawienia.SzynaEfekty, VolumeDb = -14 };
        AddChild(krokGracz);
        alarmGracz = new AudioStreamPlayer { Stream = Nagranie("alarm", false), Bus = Ustawienia.SzynaEfekty, VolumeDb = -6 };
        naprawaGracz = new AudioStreamPlayer { Stream = Nagranie("naprawa", true), Bus = Ustawienia.SzynaEfekty, VolumeDb = -10 };
        AddChild(alarmGracz); AddChild(naprawaGracz);
    }

    /// <summary>Waga barwy k przy obrotach obr (trójkąty między punktami, przenikanie o stałej mocy).</summary>
    static double Waga(double[] pkt, int k, double obr)
    {
        double w;
        if (k == 0) w = obr <= pkt[0] ? 1 : Math.Clamp((pkt[1] - obr) / (pkt[1] - pkt[0]), 0, 1);
        else if (k == pkt.Length - 1) w = obr >= pkt[k] ? 1 : Math.Clamp((obr - pkt[k - 1]) / (pkt[k] - pkt[k - 1]), 0, 1);
        else w = obr < pkt[k] ? Math.Clamp((obr - pkt[k - 1]) / (pkt[k] - pkt[k - 1]), 0, 1) : Math.Clamp((pkt[k + 1] - obr) / (pkt[k + 1] - pkt[k]), 0, 1);
        return Math.Sqrt(w);
    }

    void UstawW(int i, int k, double wys, double glos, double dt)
    {
        var p = warstwa[i, k];
        if (p == null || p.Stream == null) return;
        glW[i, k] += (glos - glW[i, k]) * Math.Min(1, dt * 8);
        p.PitchScale = (float)Math.Clamp(wys, 0.3, 2.0);
        p.VolumeDb = Db(glW[i, k]);
    }

    static void Glosnosc(Node? p, ref double gl, double cel, double szybkosc, double dt, double wys = 1)
    {
        gl += (cel - gl) * Math.Min(1, dt * szybkosc);
        if (p is AudioStreamPlayer a) { a.VolumeDb = Db(gl); a.PitchScale = (float)wys; }
        else if (p is AudioStreamPlayer3D b) { b.VolumeDb = Db(gl); b.PitchScale = (float)wys; }
    }

    void Jednorazowy(AudioStreamPlayer3D? p, AudioStream? s, double glos)
    {
        if (p == null || s == null) return;
        p.Stream = s; p.VolumeDb = Db(glos); p.PitchScale = 1; p.Play();
    }

    void AktualizujBiblioteke(float[] tel, bool wKabinie, double kab, double dt)
    {
        if (!biblioteka) return;
        odStartu += dt;
        // pauza, pierwsze sekundy i przeskoki stanu (nowa misja, start w powietrzu) nie wywołują zdarzeń silnika
        bool zdarzenia = odStartu > 2 && tel[Tel.Pauza] < 0.5f;
        int flagi = tel.Length > Tel.DzwFlagi ? (int)tel[Tel.DzwFlagi] : 0;
        for (int i = 0; i < 2; i++)
        {
            double obr = tel[Tel.Obr0 + i], moc = tel[Tel.Moc0 + i];
            bool dziala = tel[Tel.Dziala0 + i] > 0.5f, chor = tel[Tel.Chor0 + i] > 0.5f;
            bool rozr = (flagi & (i == 0 ? Tel.DzRozrL : Tel.DzRozrP)) != 0;
            double spr = tel.Length > Tel.Spraw0 + i ? tel[Tel.Spraw0 + i] : 1;
            Miks.Silnik(obr, moc, out _, out double g);
            if (!dziala) g *= 0.15;   // obracany wiatrem albo dobiegający: tylko mechanika, bez spalania
            double szarp = dziala ? Math.Clamp((0.92 - spr) / 0.5, 0, 1) : 0, przer = dziala ? Math.Clamp((0.6 - spr) / 0.4, 0, 1) : 0;
            double zdrowy = 1 - 0.7 * Math.Max(szarp, przer);
            for (int k = 0; k < 3; k++) UstawW(i, k, obr / ObrSilnika[k], g * kab * 0.8 * zdrowy * Waga(ObrSilnika, k, obr), dt);
            UstawW(i, 3, obr / 1800, g * kab * szarp, dt);
            UstawW(i, 4, obr / 1800, g * kab * przer, dt);
            Miks.Smiglo(obr, moc, out _, out double gs);
            if (petleSilnika)
            {   // wydech i śmigło razem; głośność = suma mocy dawnych dwóch warstw, żeby proporcje do reszty gry zostały
                double gp = dziala ? Math.Sqrt(0.64 * g * g + 1.44 * gs * gs) * zdrowy : 0.8 * g;
                PetleSilnika(i, obr, moc, gp * kab, wKabinie, dt);
                if (dziala) gs = 0;   // osobne śmigło tylko przy stojącym silniku
            }
            for (int k = 0; k < 3; k++) UstawW(i, 5 + k, obr / ObrSmigla[k], gs * kab * 1.2 * Waga(ObrSmigla, k, obr), dt);
            UstawW(i, 8, Math.Max(0.5, obr / 1200), !dziala && obr > 100 ? Math.Clamp(obr / 1200, 0, 1) * 0.5 * kab : 0, dt);

            // rozrusznik: gra, dopóki mechanik kręci (po końcu nagrania od nowa)
            var rp = rozrusznik[i];
            if (rp != null && sRozr != null)
            {
                if (rozr && (!pRozr[i] || !rp.Playing)) { rp.Stream = sRozr; rp.VolumeDb = Db(0.7 * kab); rp.Play(); }
                else if (!rozr && pRozr[i]) rp.Stop();
            }
            if (zdarzenia)
            {
                double temp = tel[Tel.TempOl0 + i];
                if (dziala && !pDziala[i] && obr < 900) Jednorazowy(zdarzenie[i], temp > 40 && sZaskokCieply != null ? sZaskokCieply : sZaskok, 0.6 * kab);
                if (!dziala && pDziala[i] && obr > 200) Jednorazowy(zdarzenie[i], spr <= 0.01 || obr > 1500 ? sAwaria : sWylacz, 0.7 * kab);
                if (chor && !pChor[i] && obr > 300) Jednorazowy(zdarzenie[i], sChor, 0.6 * kab);
            }
            pRozr[i] = rozr; pDziala[i] = dziala; pChor[i] = chor;
        }

        // uderzenia dna o fale (Drgania.Dno): każde ma swój huk, słabe niższe i stłumione przez kadłub, mocne z łoskotem
        if (zdarzenia && Drgania.Dno.Nowe is > 0 and var ud) UderzenieFali((float)ud, wKabinie);
        // woda wg prędkości po wodzie
        bool naWodzie = tel[Tel.NaWodzie] > 0.5f;
        double v = tel[Tel.PoWodzie], wod = naWodzie ? 1 / (1 + odSamolotu / 25) : 0;
        Glosnosc(tlo[0], ref glT[0], wod * 0.45 * Math.Clamp(1 - v / 10, 0, 1), 4, dt);
        Glosnosc(tlo[1], ref glT[1], wod * 0.7 * Math.Clamp(v / 8, 0, 1) * Math.Clamp((50 - v) / 20, 0, 1), 4, dt, 0.85 + 0.3 * Math.Clamp(v / 40, 0, 1));
        Glosnosc(tlo[2], ref glT[2], wod * Math.Clamp((v - 28) / 25, 0, 1), 4, dt, 0.9 + 0.2 * Math.Clamp((v - 30) / 50, 0, 1));
        // kadłub skrzypi przy przeciążeniu i na wodzie przy prędkości; słychać tylko w środku
        double nz = Math.Abs(tel[Tel.Nz] - 1);
        Glosnosc(tlo[3], ref glT[3], wKabinie ? Math.Clamp(nz / 1.5, 0, 1) * 0.6 + wod * Math.Clamp(v / 60, 0, 1) * 0.3 + 0.35 * Math.Min(1, Drgania.Dno.Wstrzas) : 0, 3, dt);
        double vw = Math.Clamp(tel[Tel.Tas] / 170, 0, 1.6);
        Glosnosc(tlo[4], ref glT[4], wKabinie ? vw * vw * 0.5 * tlumSluch : 0, 6, dt, 0.85 + 0.3 * Math.Min(vw, 1));
        Glosnosc(tlo[5], ref glT[5], wKabinie ? vw * 0.7 * Przewiew * tlumSluch : (odSamolotu > 0 ? Math.Pow(Math.Clamp(pedSkoczka / 55, 0, 1.4), 2) * 0.8 + 0.05 : vw * vw * 0.6), 6, dt, 0.85 + 0.3 * Math.Min(vw, 1));

        // linki sterów: z szybkości ruchu wolantu (przechylenie) i kolumny (pochylenie)
        float prze = tel[Tel.DrPrze], poch = tel[Tel.DrPoch], klapy = tel[Tel.KlapyKat];
        if (dt > 1e-4)
        {
            double sPrze = Math.Abs(prze - pPrze) / dt, sPoch = Math.Abs(poch - pPoch) / dt, sKlap = Math.Abs(klapy - pKlapy) / dt;
            Glosnosc(mech[0], ref glM[0], Math.Clamp(sPrze / 1.5, 0, 1) * 0.5, 10, dt, 0.9 + 0.2 * Math.Clamp(sPrze / 1.5, 0, 1));
            Glosnosc(mech[1], ref glM[1], Math.Max(Math.Clamp(sPoch / 1.5, 0, 1) * 0.5, wKabinie ? 0.18 * Drgania.Wysilek : 0), 10, dt, 0.9 + 0.2 * Math.Clamp(sPoch / 1.5, 0, 1));
            Glosnosc(mech[2], ref glM[2], sKlap > 0.01 ? 0.6 : 0, 5, dt);
        }
        Glosnosc(mech[3], ref glM[3], (flagi & Tel.DzPompa) != 0 ? 0.5 : 0, 3, dt);
        pPrze = prze; pPoch = poch; pKlapy = klapy;
    }

    double odSamolotu, pedSkoczka;
    /// <summary>Słuchacz poza samolotem: odległość (m, 0 = na pokładzie) ścisza wodę przy kadłubie, wiatr szumi od jego własnej prędkości.</summary>
    public void PozaPokladem(double odl, double ped) { odSamolotu = odl; pedSkoczka = ped; }

    readonly System.Collections.Generic.Dictionary<string, AudioStream?> efekty = new();

    /// <summary>Jednorazowy efekt z biblioteki (assets/audio/biblioteka/&lt;nazwa&gt;.ogg) na szynie efektów; brak pliku = cisza.</summary>
    public void Efekt(string nazwa, double glosnosc = 0.8)
    {
        var s = Nagr(nazwa);
        if (s == null) return;
        var p = new AudioStreamPlayer { Stream = s, Bus = Ustawienia.SzynaEfekty, VolumeDb = Db(glosnosc) };
        AddChild(p);
        p.Play();
        p.Finished += p.QueueFree;
    }

    /// <summary>Ciało rzucone o podłogę albo burtę (v m/s): tępy huk z biblioteki kroków i uderzeń, niżej i głośniej przy mocniejszym. Na słuch (C).</summary>
    public void Lomot(double v)
    {
        double m = Math.Clamp((v - 0.9) / 4, 0, 1);
        foreach (var (nazwa, glos, ton) in new[] { ($"krok_{losKrok.Next(4)}", 0.7 + 0.6 * m, 0.62 - 0.12 * m), ("woda_huk_dna", 0.15 + 0.45 * m, 1.5 - 0.3 * m) })
        {
            if (Nagr(nazwa) is not { } s) continue;
            var p = new AudioStreamPlayer { Stream = s, Bus = Ustawienia.SzynaEfekty, VolumeDb = Db(glos), PitchScale = (float)(ton * (0.94 + 0.12 * losKrok.NextDouble())) };
            AddChild(p); p.Play(); p.Finished += p.QueueFree;
        }
    }

    void UderzenieFali(float sila, bool wKabinie)
    {
        var s = sila > 0.55f ? Nagr("woda_uderzenie_mocne") ?? sUderzenie : sUderzenie;
        if (s == null) return;
        var p = new AudioStreamPlayer
        {   // szyna Samolot: w kabinie przechodzi przez filtr ścian kadłuba razem z silnikami
            Stream = s, Bus = Ustawienia.SzynaSamolot, VolumeDb = Db(Math.Clamp(0.35 + 0.9 * sila, 0.4, 1.3)) + (wKabinie ? 3 : 0),
            PitchScale = (float)((wKabinie ? 0.72 : 0.9) + 0.22 * losKrok.NextDouble() - 0.08 * Math.Min(1, sila)),
        };
        AddChild(p);
        p.Play();
        p.Finished += p.QueueFree;
        // mocne uderzenie: pod pluskiem tępy huk całego kadłuba i grzechot wyposażenia
        if (wKabinie && sila > 0.45f) WKadlubie("woda_huk_dna", 0.55 + 0.6 * Math.Min(1, sila), 1.08f - 0.16f * Math.Min(1.2f, sila));
    }

    /// <summary>Jednorazowe nagranie na szynie Samolot (filtr ścian kadłuba), z lekko losową wysokością; brak pliku = cisza.</summary>
    void WKadlubie(string nazwa, double glosnosc, float wys)
    {
        var st = Nagr(nazwa);
        if (st == null) return;
        var p = new AudioStreamPlayer { Stream = st, Bus = Ustawienia.SzynaSamolot, VolumeDb = Db(glosnosc * tlumSluch), PitchScale = wys * (float)(0.95 + 0.1 * losKrok.NextDouble()) };
        AddChild(p);
        p.Play();
        p.Finished += p.QueueFree;
    }

    /// <summary>Fala klaszcze o dziób przy małej prędkości (postój na kotwicy, kołowanie), sila 0..1.</summary>
    public void KlasniecieFali(float sila, bool wKabinie)
    {
        if (sUderzenie == null) return;
        var p = new AudioStreamPlayer { Stream = sUderzenie, Bus = Ustawienia.SzynaSamolot, VolumeDb = Db(0.10 + 0.35 * sila) + (wKabinie ? 2 : 0), PitchScale = (float)(0.62 + 0.25 * losKrok.NextDouble()) };
        AddChild(p);
        p.Play();
        p.Finished += p.QueueFree;
    }

    /// <summary>Woda uderza w szyby kabiny, sila 0..1.</summary>
    public void ChlustNaSzyby(float sila) => WKadlubie("woda_chlust_szyba", 0.12 + 0.45 * sila, 1);

    AudioStream? Nagr(string nazwa)
    {
        if (!efekty.TryGetValue(nazwa, out var s)) efekty[nazwa] = s = Nagranie(nazwa, false);
        return s;
    }

    /// <summary>Uderzenie dna o wodę przy przyziemieniu (siła 0,3–1,2).</summary>
    void UderzenieDna(float sila)
    {
        if (sUderzenie == null) return;
        var p = new AudioStreamPlayer { Stream = sUderzenie, Bus = Ustawienia.SzynaEfekty, VolumeDb = Db(0.8 * sila) };
        AddChild(p);
        p.Play();
        p.Finished += p.QueueFree;
    }

    /// <summary>Dzwonek alarmu bojowego w kadłubie (myśliwce nadlatują).</summary>
    public void Alarm()
    {
        if (alarmGracz?.Stream != null && !alarmGracz.Playing) alarmGracz.Play();
    }

    /// <summary>Narzędzia przy naprawie instalacji (trzymane J).</summary>
    public void Naprawa(bool trwa)
    {
        if (naprawaGracz?.Stream == null) return;
        if (trwa && !naprawaGracz.Playing) naprawaGracz.Play();
        else if (!trwa && naprawaGracz.Playing) naprawaGracz.Stop();
    }

    /// <summary>Jeden krok własnej postaci (woła Gra co ~0,7 m drogi).</summary>
    readonly Dictionary<BazaLadowa.Podloze, AudioStream?[]> krokiPodloza = new(); int krokPodlozaNr = -1;
    static readonly (BazaLadowa.Podloze P, string Plik, int Ile, float Db)[] KrokiPlik =
    { (BazaLadowa.Podloze.Koral, "krok_koral_", 5, -15), (BazaLadowa.Podloze.Deski, "krok_deski_", 5, -13), (BazaLadowa.Podloze.Beton, "krok_beton_", 5, -16), (BazaLadowa.Podloze.Trawa, "krok_trawa_", 4, -18), (BazaLadowa.Podloze.Woda, "krok_woda_", 3, -14) };   // głośność na słuch (zgadnięta)

    (AudioStream? S, float Db) NagranieKroku(BazaLadowa.Podloze p)
    {
        var d = Array.Find(KrokiPlik, x => x.P == p);
        if (!krokiPodloza.TryGetValue(p, out var l)) { l = new AudioStream?[d.Ile]; for (int i = 0; i < d.Ile; i++) l[i] = Nagranie($"{d.Plik}{i}", false); krokiPodloza[p] = l; }
        int n = losKrok.Next(l.Length); if (n == krokPodlozaNr) n = (n + 1) % l.Length; krokPodlozaNr = n;
        return (l[n], d.Db);
    }

    /// <summary>Krok gracza na lądzie: nagranie zależy od podłoża, w biegu mocniejsze.</summary>
    public void Krok(BazaLadowa.Podloze p, double sila)
    {
        if (krokGracz == null) return;
        var (s, db) = NagranieKroku(p); if (s == null) return;
        krokGracz.Stream = s; krokGracz.VolumeDb = db + Mathf.LinearToDb((float)sila); krokGracz.PitchScale = (float)(0.94 + 0.12 * losKrok.NextDouble()); krokGracz.Play();
    }

    /// <summary>Krok kogoś innego: dźwięk wychodzi z jego stóp.</summary>
    public void KrokObok(Node3D kto, BazaLadowa.Podloze p, double sila)
    {
        var (s, db) = NagranieKroku(p); if (s == null) return;
        if (kto.GetNodeOrNull<AudioStreamPlayer3D>("Stopy") is not { } g) kto.AddChild(g = new AudioStreamPlayer3D { Name = "Stopy", Bus = Ustawienia.SzynaEfekty, UnitSize = 3, MaxDistance = 35 });
        g.Stream = s; g.VolumeDb = db + 8 + Mathf.LinearToDb((float)sila); g.PitchScale = (float)(0.94 + 0.12 * losKrok.NextDouble()); g.Play();
    }

    public void Krok()
    {
        if (krokGracz != null) krokGracz.VolumeDb = -14;
        if (krokGracz == null) return;
        int n = losKrok.Next(kroki.Length);
        if (n == krokNr) n = (n + 1) % kroki.Length;
        krokNr = n;
        if (kroki[n] == null) return;
        krokGracz.Stream = kroki[n];
        krokGracz.PitchScale = (float)(0.92 + 0.16 * losKrok.NextDouble());
        krokGracz.Play();
    }
}
