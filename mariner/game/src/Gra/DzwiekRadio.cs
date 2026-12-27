// Słuchawki radiooperatora: szum, ton stacji kluczowany alfabetem Morse'a (Radio.Kluczuje z zegara misji),
// podsłuch własnego klucza. Generowane na bieżąco (AudioStreamGenerator), słychać tylko przy stanowisku radia.
// Niuanse: lampy odbiorników nagrzewają się kilkanaście sekund (dźwięk narasta), przetwornica (dynamotor) zasilania
// wyje cicho i rozpędza się po włączeniu, przy kluczowaniu nadajnika przysiada pod obciążeniem; trzaski atmosferyczne
// przychodzą seriami, sygnał stacji powoli faluje (zaniki), przy kręceniu strojeniem słychać gwizdy dudnień,
// klucz i stacje mają łagodne zbocza (bez stuków), a całość przechodzi przez pasmo słuchawek (300–3000 Hz).
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Dzwiek
{
    AudioStreamPlayer? radioGracz;
    AudioStreamGeneratorPlayback? radioWyj;
    double faza, zegarRadia, glosnoscRadia, szumF;
    readonly Random los = new(5);
    const int FsRadio = 22050;

    // stan niuansów (tylko obraz dźwięku, nie wpływa na symulację)
    double rozgrzOdb, dynOdb, dynNad, fazaDyn, fazaDynN, fazaGwizd, obwiedniaTonu, trzaskObw, trzaskTau = 0.05;
    double hpX, hpY, lpY, gwizdRuch, gwizdPoz;
    readonly double[] strojPoprz = new double[4];
    bool strojZnany;

    void ZbudujRadio()
    {
        var gen = new AudioStreamGenerator { MixRate = FsRadio, BufferLength = 0.15f };
        radioGracz = new AudioStreamPlayer { Stream = gen, Bus = Ustawienia.SzynaRadio, VolumeDb = -6 };
        AddChild(radioGracz);
        radioGracz.Play();
        radioWyj = (AudioStreamGeneratorPlayback)radioGracz.GetStreamPlayback();
    }

    /// <summary>Co klatkę: tel z migawki, przyRadiu = gracz siedzi/stoi przy stanowisku radia, k = stan kabiny (pokrętła).</summary>
    public void Radio(float[]? tel, bool przyRadiu, double dt, StanKabiny? k = null, float glosnosc = 1)
    {
        if (radioGracz == null) ZbudujRadio();
        if (radioWyj == null || tel == null || tel.Length < Tel.Ile) return;
        // zegar misji z telemetrii, wygładzony między migawkami (Morse potrzebuje równego czasu)
        double zt = tel[Tel.Zegar];
        if (Math.Abs(zegarRadia - zt) > 0.4) zegarRadia = zt;   // zegarRadia = czas następnej próbki
        double cel = przyRadiu ? glosnosc : 0;
        sluchawki = przyRadiu;

        // --- zasilanie odbiorników i nadajnika (z kabiny, gdy jest; inaczej z samego szumu) ---
        bool prad = tel[Tel.Napiecie] > 18;
        bool odbZas, nadWn = false, bfo = false;
        int ileStroj = 0;
        Span<double> stroj = stackalloc double[4];
        if (k != null)
        {
            bool fe = prad && k.Wl(Kabina.I("FE_RADIO"));
            odbZas = false;
            for (int i = 0; i < 3; i++)
            {
                string r = Mariner.Sim.Radio.Odbiorniki[i];
                bool wl = fe && k.Poz(Kabina.I($"RAX_{r}_WL")) != 1 && k.Poz(Kabina.I($"RAX_{r}_GNIAZDO")) == 1;   // MCW–OFF–CW: OFF to środek (1); wtyczka w gnieździe
                odbZas |= wl;
                stroj[ileStroj++] = wl ? k.W[Kabina.I($"RAX_{r}_STROJ")] : double.NaN;
            }
            bool dz = fe && k.Wl(Kabina.I("DZ_ZAS"));
            odbZas |= dz;
            stroj[ileStroj++] = dz ? k.W[Kabina.I("DZ_STROJ")] : double.NaN;
            bfo = dz && k.Wl(Kabina.I("DZ_BFO"));
            nadWn = fe && k.Wl(Kabina.I("GO9_ZAS")) && k.Wl(Kabina.I("GO9_WN"));
        }
        else odbZas = tel[Tel.RadioSzum] > 0;

        // lampy odbiorników: ok. 15 s do pełnej czułości, stygną szybciej; przetwornice rozpędzają się w ~1 s
        rozgrzOdb = Math.Clamp(rozgrzOdb + (odbZas ? dt / 15 : -dt / 6), 0, 1);
        dynOdb += ((odbZas ? 1 : 0) - dynOdb) * Math.Min(1, dt / (odbZas ? 0.8 : 2.0));
        // podsłuch własnego klucza od razu z lokalnego stanu kabiny (bez opóźnienia sieci, ważne przy ręcznym Morse)
        bool klucz = k != null ? nadWn && k.Wl(Kabina.I("RADIO_KLUCZ")) : tel[Tel.RadioKlucz] > 0.5f;
        dynNad += ((nadWn ? (klucz ? 0.9 : 1.0) : 0) - dynNad) * Math.Min(1, dt / (nadWn ? 1.2 : 2.5));

        // gwizdy przy strojeniu: prędkość kręcenia najszybszego pokrętła strojenia (włączonego odbiornika)
        double ruch = 0;
        for (int i = 0; i < ileStroj; i++)
        {
            if (double.IsNaN(stroj[i])) { strojPoprz[i] = double.NaN; continue; }
            if (strojZnany && !double.IsNaN(strojPoprz[i]))
            {
                double v = Math.Abs(stroj[i] - strojPoprz[i]) / Math.Max(dt, 1e-3);
                if (v > ruch) { ruch = v; gwizdPoz = stroj[i]; }
            }
            strojPoprz[i] = stroj[i];
        }
        strojZnany = true;
        gwizdRuch += (Math.Min(1, ruch * 6) - gwizdRuch) * Math.Min(1, dt * (ruch > gwizdRuch ? 20 : 3));

        int n = radioWyj.GetFramesAvailable();
        if (n <= 0) return;
        float szum = tel[Tel.RadioSzum], syg = tel[Tel.RadioSygnal], tonHz = tel[Tel.RadioTon];
        int stacja = (int)tel[Tel.RadioStacja];
        double odpT = tel[Tel.RadioOdpT];
        string odpTekst = RadioDepesze.TekstOdpowiedzi((int)tel[Tel.RadioOdpId], tel[Tel.RadioOdpP0..(Tel.RadioOdpP0 + RadioDepesze.IleParam)]);
        if (odpTekst == "") odpTekst = "R R R";
        double wrogT = tel[Tel.WrogNadT];
        int wrogNr = (int)tel[Tel.WrogNr];
        if (wrogNr != wrogNrPoprz) { wrogNrPoprz = wrogNr; wrogTekst = Mariner.Sim.Wabun.Depesza(wrogNr); }
        double t0 = zegarRadia;
        double czulosc = rozgrzOdb * rozgrzOdb * (3 - 2 * rozgrzOdb);   // narastanie po nagrzaniu lamp
        double szumEf = szum * (1 - 0.55 * Math.Min(1, syg * 1.5));    // ARW: silna stacja przycisza szum
        // zaniki (QSB): powolne falowanie siły sygnału
        double qsb = 0.72 + 0.28 * Math.Sin(t0 * 2 * Math.PI * 0.085) * Math.Sin(t0 * 2 * Math.PI * 0.031 + 1.3);
        double fGwizd = 180 + 2400 * Math.Abs(Math.Sin(gwizdPoz * Math.PI * 17 + 0.7));
        double aGwizd = gwizdRuch * Math.Max(szum, 0.1) * (bfo ? 0.35 : 0.18) * czulosc;
        // pokrętła GO-9: S3_DOL_1 = ton podsłuchu własnego (700/550/850 Hz), S3_DOL_2 = głośność (głośny/cichy/wyłączony)
        double tonKlucza = 700, glosKlucza = 1;
        if (k != null)
        {
            tonKlucza = new[] { 700.0, 550, 850 }[Math.Clamp(k.Poz(Kabina.I("GO9_S3_DOL_1")), 0, 2)];
            glosKlucza = new[] { 1.0, 0.4, 0 }[Math.Clamp(k.Poz(Kabina.I("GO9_S3_DOL_2")), 0, 2)];
        }
        double fDyn = 420 * dynOdb, fDynN = 610 * dynNad;
        // pasmo słuchawek: górnoprzepustowy ~300 Hz i dolnoprzepustowy ~3 kHz (jednobiegunowe)
        const double aHp = 0.918, aLp = 0.46;
        for (int i = 0; i < n; i++)
        {
            glosnoscRadia += (cel - glosnoscRadia) * 0.0005;
            double t = t0 + (double)i / FsRadio;   // czas tej próbki
            bool nadaje = false;
            if (stacja == Mariner.Sim.Systemy.StacjaOkret)
                nadaje = wrogT >= 0 && Mariner.Sim.NadawanieOkretu.Kluczuje(wrogTekst, wrogT + (t - t0));
            else if (stacja >= 0 && stacja < Mariner.Sim.Radio.Stacje.Length)
            {
                var st = Mariner.Sim.Radio.Stacje[stacja];
                nadaje = stacja == 1 && odpT >= 0 ? Mariner.Sim.Morse.Kluczuje(odpTekst, odpT + (t - t0)) : Mariner.Sim.Radio.NadajeTeraz(st, t);
            }
            // łagodne zbocza kluczowania (ok. 4 ms) — bez stuków
            obwiedniaTonu += ((klucz || nadaje ? 1.0 : 0.0) - obwiedniaTonu) * 0.012;
            double v = 0;
            // szum odbiornika: biały przez prosty filtr
            double b = los.NextDouble() * 2 - 1;
            szumF += (b - szumF) * 0.35;
            v += szumF * szumEf * 0.5 * czulosc;
            // trzaski atmosferyczne (QRN): serie trzasków z wygasającą obwiednią, średnio co kilka sekund
            if (los.NextDouble() < 0.4 * szum / FsRadio) { trzaskObw = 0.4 + los.NextDouble(); trzaskTau = 0.02 + 0.15 * los.NextDouble(); }
            if (trzaskObw > 0.001)
            {
                trzaskObw *= Math.Exp(-1.0 / (trzaskTau * FsRadio));
                if (los.NextDouble() < 0.08) v += (los.NextDouble() - 0.5) * 2.2 * trzaskObw * szum * czulosc;
                v += szumF * trzaskObw * szum * 0.6 * czulosc;
            }
            double hz = klucz ? tonKlucza : tonHz;
            faza += 2 * Math.PI * Math.Max(hz, 1) / FsRadio;
            if (faza > 2 * Math.PI) faza -= 2 * Math.PI;
            if (klucz) v += 0.35 * glosKlucza * Math.Sin(faza) * obwiedniaTonu;   // podsłuch własnego nadawania (bez lamp odbiornika)
            else if (tonHz > 0 && obwiedniaTonu > 0.001) v += syg * 0.6 * qsb * Math.Sin(faza) * obwiedniaTonu * czulosc;
            else if (obwiedniaTonu > 0.001) v += syg * 0.3 * qsb * szumF * obwiedniaTonu * czulosc;   // stacja CW bez generatora dudnień: tylko szelest nośnej
            // gwizd dudnień przy kręceniu strojeniem
            if (aGwizd > 1e-4)
            {
                fazaGwizd += 2 * Math.PI * fGwizd / FsRadio;
                if (fazaGwizd > 2 * Math.PI) fazaGwizd -= 2 * Math.PI;
                v += aGwizd * Math.Sin(fazaGwizd);
            }
            // przetwornice: cichy jęk komutatora (składowe 1., 2. i 3.), przenika do słuchawek
            if (fDyn > 5)
            {
                fazaDyn += 2 * Math.PI * fDyn / FsRadio;
                if (fazaDyn > 2 * Math.PI) fazaDyn -= 2 * Math.PI;
                v += 0.012 * dynOdb * (Math.Sin(fazaDyn) + 0.5 * Math.Sin(2 * fazaDyn) + 0.25 * Math.Sin(3 * fazaDyn));
            }
            if (fDynN > 5)
            {
                fazaDynN += 2 * Math.PI * fDynN / FsRadio;
                if (fazaDynN > 2 * Math.PI) fazaDynN -= 2 * Math.PI;
                v += 0.02 * dynNad * (Math.Sin(fazaDynN) + 0.4 * Math.Sin(2 * fazaDynN) + 0.3 * Math.Sin(5 * fazaDynN));
            }
            // pasmo słuchawek i miękkie przesterowanie
            double hp = aHp * (hpY + v - hpX); hpX = v; hpY = hp;
            lpY += aLp * (hp - lpY);
            double o = Math.Tanh(lpY * 1.3) / 1.3;
            float wy = (float)(o * glosnoscRadia);
            radioWyj.PushFrame(new Vector2(wy, wy));
        }
        zegarRadia = t0 + (double)n / FsRadio;
    }
    int wrogNrPoprz = -1; string wrogTekst = "";
}
