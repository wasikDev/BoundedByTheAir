// Instalacje samolotu i losowe awarie (bez Godota), liczone u hosta przed krokiem fizyki.
// Łączy stan kabiny (Kabina.cs) z fizyką: dźwignie silników, klapy (silnik elektryczny), trymery, zapłon,
// tryb śmigieł Curtiss Electric, chorągiewkowanie. Dodaje: elektrykę (2 prądnice, akumulator, odbiorniki
// z wyłączników na pulpicie), podciśnienie (żyroskopy), paliwo i olej silników, rozruch przez mechanika,
// autopilot Sperry A-3 (uproszczony) i losowe awarie z objawami na przyrządach i meldunkami mechanika.
// Założenia gry (C): przypisanie wyłączników pulpitu do obwodów, progi i czasy — opis w docs/KOKPIT_GRA.md.
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public enum Awaria { WyciekOlejuL, WyciekOlejuP, PompaPaliwaL, PompaPaliwaP, PradnicaL, PradnicaP, PompaPodcisnienia, RegulatorL, RegulatorP, SilnikKlap, WyciekPaliwa, IskrownikL, IskrownikP }

public class Systemy
{
    public readonly StanKabiny K = new();
    readonly Random los = new();

    // ---- stan instalacji (wskazania) ----
    public double Napiecie = 24;                      // V, szyna główna
    public double Akumulator = 1;                     // 0..1
    public readonly bool[] Pradnica = { false, false };
    public double Podcisnienie;                       // inHg
    public readonly double[] CisnPaliwa = new double[2], CisnOleju = new double[2], TempOleju = { 40, 40 }, Olej = { 1, 1 }, Zuzycie = new double[2];
    public readonly bool[] Dziala = { true, true };   // silnik pracuje (zapłon + paliwo + obroty)
    public readonly double[] Rozruch = new double[2];  // s pozostałe kręcenia rozrusznikiem
    public readonly double[] CzasInc = new double[2];  // jak długo silnik skoku pracuje ciągle (bezpiecznik termiczny)
    public double ZyroPrze, ZyroPoch, ZyroKurs;       // co pokazują horyzonty i żyrokompas (rad)
    public double ZyroKursAp, ZyroPrzeAp, ZyroPochAp;
    public double OlejAp;                              // psi, manometr autopilota (tablica 31)
    public bool ApWlaczony;
    public static double ApK1 = 0.8, ApK2 = 2.0;
    double apPoch, apKurs;
    public double Zegar;                               // s od północy
    public readonly bool[] LampkiPaliwa = new bool[4];
    public double PaliwoPoczatek = 1;

    // ---- awarie ----
    public readonly HashSet<Awaria> Awarie = new();
    public bool LosoweAwarie = true;
    public double DoAwarii = 300;                      // s lotu do następnej losowej awarii
    public double CzasLotu;
    public readonly List<string> Meldunki = new();     // nowe meldunki mechanika do rozesłania
    readonly Dictionary<string, double> zgloszone = new();

    public Systemy() { Zegar = 7 * 3600 + 40 * 60; NowyLos(true); }

    void NowyLos(bool pierwszy) => DoAwarii = pierwszy ? 240 + los.NextDouble() * 360 : 420 + los.NextDouble() * 480;

    int i_(string id) => Kabina.I(id);

    /// <summary>Zimny start: silniki stoją, wszystko wyłączone poza zapłonem OFF.</summary>
    public void ZimnyStart(Samolot s)
    {
        K.Domyslne();
        K.Ustaw(i_("ZAP_L"), 0); K.Ustaw(i_("ZAP_P"), 0);
        for (int i = 0; i < 2; i++) { Dziala[i] = false; s.Silniki[i].UstawObroty(0); s.Silniki[i].Pracuje = false; }
        Akumulator = 1;
    }

    /// <summary>Stan kabiny po ustawieniu samolotu (na wodzie z pracującymi silnikami albo w powietrzu).</summary>
    public void PoUstawieniu(Samolot s, bool powietrze)
    {
        for (int i = 0; i < 2; i++) { Dziala[i] = true; Zuzycie[i] = 0; CisnPaliwa[i] = 17; CisnOleju[i] = 60; Olej[i] = 1; TempOleju[i] = powietrze ? 70 : 55; s.Silniki[i].Zatarty = false; s.Silniki[i].Sprawnosc = 1; }
        K.Ustaw(i_("ZAP_L"), 3); K.Ustaw(i_("ZAP_P"), 3); K.Ustaw(i_("ZAP_GL"), 0);
        K.Ustaw(i_("CHOR_L"), 0); K.Ustaw(i_("CHOR_P"), 0);
        K.Ustaw(i_("SMIG_TRYB_L"), 2); K.Ustaw(i_("SMIG_TRYB_P"), 2);
        K.Ustaw(i_("PRZEP_L"), (float)s.Ster.Przepustnica[0]); K.Ustaw(i_("PRZEP_P"), (float)s.Ster.Przepustnica[1]);
        K.Ustaw(i_("OBR_L"), (float)s.Ster.Obroty[0]); K.Ustaw(i_("OBR_P"), (float)s.Ster.Obroty[1]);
        K.Ustaw(i_("TRYM_W"), (float)s.Ster.TrymWys); K.Ustaw(i_("TRYM_K"), (float)s.Ster.TrymKier);
        K.Ustaw(i_("KLAPY"), 1);
        s.Q.Katy(out double kurs, out double poch, out double prze);
        ZyroKurs = ZyroKursAp = kurs; ZyroPoch = ZyroPochAp = poch; ZyroPrze = ZyroPrzeAp = prze;
        PaliwoPoczatek = Math.Max(1, s.MasaPaliwaKg);
        Akumulator = 1;
    }

    public void Napraw(Samolot s)
    {
        Awarie.Clear();
        for (int i = 0; i < 2; i++)
        {
            Olej[i] = 1; Zuzycie[i] = 0; s.Silniki[i].Zatarty = false; s.Silniki[i].RegulatorUszkodzony = false; s.Silniki[i].Sprawnosc = 1;
        }
        Akumulator = 1;
        zgloszone.Clear();
    }

    public void Wywolaj(Awaria a, Samolot s)
    {
        if (!Awarie.Add(a)) return;
        if (a == Awaria.RegulatorL) s.Silniki[0].RegulatorUszkodzony = true;
        if (a == Awaria.RegulatorP) s.Silniki[1].RegulatorUszkodzony = true;
        if (a == Awaria.SilnikKlap) K.Ustaw(i_("BEZP25_1"), 0);   // wyskakuje wyłącznik silnika klap
    }

    public Awaria? LosowaAwaria(Samolot s)
    {
        var mozliwe = new List<Awaria>();
        foreach (Awaria a in Enum.GetValues(typeof(Awaria)))
        {
            if (Awarie.Contains(a)) continue;
            if (a is Awaria.SilnikKlap && s.KlapyKat < 0.05 && K.Poz(i_("KLAPY")) == 1) continue;   // nikt by nie zauważył
            mozliwe.Add(a);
        }
        if (mozliwe.Count == 0) return null;
        var w = mozliwe[los.Next(mozliwe.Count)];
        Wywolaj(w, s);
        return w;
    }

    void Melduj(string klucz, string tekst, double odstep = 60)
    {
        if (zgloszone.TryGetValue(klucz, out var t) && CzasLotu - t < odstep) return;
        zgloszone[klucz] = CzasLotu;
        Meldunki.Add(tekst);
    }

    /// <summary>Mechanik uruchamia silnik (polecenie pilota).</summary>
    public void UruchomSilnik(int i, Samolot s)
    {
        string st = i == 0 ? "lewy" : "prawy";
        if (Dziala[i]) { Meldunki.Add($"Mechanik: {st} już pracuje."); return; }
        if (s.Silniki[i].Zatarty) { Meldunki.Add($"Mechanik: {st} jest zatarty, nie ruszy."); return; }
        if (K.Wl(i_(i == 0 ? "CHOR_L" : "CHOR_P"))) { Meldunki.Add($"Mechanik: {st} śmigło w chorągiewce — najpierw NORMAL."); return; }
        if (Napiecie < 20) { Meldunki.Add("Mechanik: za mało prądu na rozrusznik."); return; }
        Rozruch[i] = 7;
        Meldunki.Add($"Mechanik: rozruch {(i == 0 ? "lewego" : "prawego")}… pompka, rozrusznik.");
    }

    public void Krok(double dt, Samolot s)
    {
        Zegar += dt;
        bool wLocie = !s.NaWodzie || s.IasKt > 50;
        if (wLocie) CzasLotu += dt;
        Atmosfera.Stan(s.Poz.Y, out _, out _, out double tPow);

        // ---------- elektryka ----------
        for (int i = 0; i < 2; i++)
            Pradnica[i] = s.Silniki[i].ObrotySilnika > 1300 && !Awarie.Contains(i == 0 ? Awaria.PradnicaL : Awaria.PradnicaP);
        int pr = (Pradnica[0] ? 1 : 0) + (Pradnica[1] ? 1 : 0);
        double pobor = 25;   // A: stałe odbiorniki (zapłon? nie — iskrowniki są niezależne; przetwornice, lampki)
        string[] b12 = { "BEZP12_1", "BEZP12_2", "BEZP12_3", "BEZP12_4", "BEZP12_5", "BEZP12_6", "BEZP12_7" };
        double[] a12 = { 6, 4, 35, 30, 40, 12, 10 };
        for (int k = 0; k < 7; k++) if (K.Wl(i_(b12[k]))) pobor += a12[k];
        if (K.Wl(i_("RADIO_ZAS"))) pobor += 8;
        for (int k = 1; k <= 11; k++) if (K.Wl(i_($"SWIATLA_{k}"))) pobor += k <= 2 ? 20 : 3;
        if (K.Wl(i_("BEZP25_4"))) pobor += 10;
        pobor += 6 * (K.Wart(i_("UV_L")) + K.Wart(i_("UV_P")) + K.Wart(i_("PODSW_DOL")) + K.Wart(i_("PODSW_GORA")));
        bool silnikKlap = K.Wl(i_("BEZP25_1")) && K.Poz(i_("KLAPY")) != 1 && Math.Abs(s.Ster.Klapy - s.KlapyKat) > 0.002;
        if (silnikKlap) pobor += 60;
        for (int i = 0; i < 2; i++)
        {
            if (K.Wl(i_(i == 0 ? "BEZP25_2" : "BEZP25_3"))) pobor += 10;
            if (Rozruch[i] > 0) pobor += 300;
        }
        if (pr > 0)
        {
            Napiecie = Jedn.Ku(Napiecie, 28.0, 10 * dt);
            Akumulator = Math.Min(1, Akumulator + dt / 1800);
            if (pr == 1 && pobor > 220) Napiecie = Jedn.Ku(Napiecie, 26.0, 10 * dt);
        }
        else
        {
            Akumulator = Math.Max(0, Akumulator - pobor * dt / (34.0 * 3600));   // 34 Ah (szacunek C)
            double cel = Akumulator > 0.02 ? 21.5 + 3.0 * Math.Sqrt(Akumulator) - pobor * 0.004 : 0;
            Napiecie = Jedn.Ku(Napiecie, Math.Max(0, cel), 10 * dt);
        }
        bool prad = Napiecie > 18;
        bool przyrzadyEl = prad && K.Wl(i_("BEZP25_4"));

        // ---------- dźwignie i zapłon ----------
        var st = s.Ster;
        st.Przepustnica[0] = K.Wart(i_("PRZEP_L")); st.Przepustnica[1] = K.Wart(i_("PRZEP_P"));
        st.Obroty[0] = K.Wart(i_("OBR_L")); st.Obroty[1] = K.Wart(i_("OBR_P"));
        st.TrymWys = K.Wart(i_("TRYM_W")); st.TrymKier = K.Wart(i_("TRYM_K"));
        bool glowny = K.Poz(i_("ZAP_GL")) == 0;
        for (int i = 0; i < 2; i++)
        {
            var sil = s.Silniki[i];
            string L = i == 0 ? "L" : "P";
            int zap = K.Poz(i_($"ZAP_{L}"));
            bool iskrownikL = !Awarie.Contains(i == 0 ? Awaria.IskrownikL : Awaria.IskrownikP);
            bool iskra = glowny && (zap == 3 || zap == 2 || (zap == 1 && iskrownikL));
            double sprawnoscIskry = !iskra ? 0 : zap == 3 ? (iskrownikL ? 1 : 0.95) : 0.96;

            // paliwo: pompa napędzana od silnika + pomocnicza elektryczna (wyłącznik na pulpicie, założenie gry)
            bool pompaSil = !Awarie.Contains(i == 0 ? Awaria.PompaPaliwaL : Awaria.PompaPaliwaP) && sil.ObrotySilnika > 200;
            bool pompaEl = prad && K.Wl(i_(i == 0 ? "BEZP25_2" : "BEZP25_3"));
            double celP = s.MasaPaliwaKg <= 0 ? 0 : (pompaSil ? 17 : 0) + (pompaEl ? 15 : 0);
            if (pompaSil && pompaEl) celP = 18;
            CisnPaliwa[i] = Jedn.Ku(CisnPaliwa[i], celP, 20 * dt);
            // bez pompy silnikowej i pomocniczej silnik dławi się przy mocy (grawitacja wystarcza tylko na mały gaz)
            double glod = CisnPaliwa[i] >= 12 ? 1 : CisnPaliwa[i] < 3 ? Math.Clamp(1.2 - st.Przepustnica[i] * 2.5, 0, 1) : 0.6 + CisnPaliwa[i] / 30;

            // olej
            if (Awarie.Contains(i == 0 ? Awaria.WyciekOlejuL : Awaria.WyciekOlejuP) && Dziala[i]) Olej[i] = Math.Max(0, Olej[i] - dt / 420);
            double obr = sil.ObrotySilnika;
            double celOl = Dziala[i] ? Math.Min(85, 30 + obr / 2800 * 60) * Math.Clamp(Olej[i] / 0.35, 0, 1) : 0;
            CisnOleju[i] = Jedn.Ku(CisnOleju[i], celOl, 15 * dt);
            double moc = Math.Max(0, sil.MocW / Jedn.Hp);
            double celT = (tPow - 273.15) + (Dziala[i] ? 40 + moc / 1900 * 45 : 0) + (Olej[i] < 0.35 ? (0.35 - Olej[i]) * 300 : 0);
            TempOleju[i] = Jedn.Ku(TempOleju[i], celT, dt * 0.4);
            if (Dziala[i] && CisnOleju[i] < 25 && obr > 600) Zuzycie[i] += dt * (obr / 2800) / 60;   // ok. minuty bez oleju na zatarcie
            if (Zuzycie[i] >= 1 && !sil.Zatarty)
            {
                sil.Zatarty = true; Dziala[i] = false;
                Meldunki.Add($"Mechanik: {(i == 0 ? "lewy" : "prawy")} się zatarł! Chorągiewka, zapłon OFF!");
            }

            // rozruch
            if (Rozruch[i] > 0)
            {
                Rozruch[i] -= dt;
                sil.MomentRozrusznika = prad ? 1800 : 0;
                if (iskra && CisnPaliwa[i] > 6 && obr > 140 && !sil.Zatarty) { Dziala[i] = true; Rozruch[i] = 0; Meldunki.Add($"Mechanik: {(i == 0 ? "lewy" : "prawy")} zaskoczył."); }
                if (Rozruch[i] <= 0 && !Dziala[i])
                    Meldunki.Add($"Mechanik: {(i == 0 ? "lewy" : "prawy")} nie zaskoczył{(iskra ? CisnPaliwa[i] > 6 ? "" : " — brak ciśnienia paliwa (pompa pomocnicza?)" : " — zapłon wyłączony")}.");
            }
            else sil.MomentRozrusznika = 0;
            if (!iskra || sil.Zatarty || s.MasaPaliwaKg <= 0 || (obr < 250 && Rozruch[i] <= 0) || (glod < 0.15 && obr < 900)) Dziala[i] = false;
            st.Zaplon[i] = Dziala[i];
            sil.Sprawnosc = sprawnoscIskry * glod * (1 - 0.3 * Math.Clamp(Zuzycie[i], 0, 1));

            // śmigło Curtiss Electric: tryb z przełącznika, chorągiewka spod klapki, bezpiecznik termiczny
            int tryb = K.Poz(i_($"SMIG_TRYB_{L}"));
            bool bezp = K.Wl(i_($"SMIG_BEZP_{L}"));
            bool chor = K.Wl(i_($"CHOR_{L}"));
            if (tryb is 0 or 3 || chor && sil.Beta < Silnik.BetaChor - 0.5) CzasInc[i] += dt; else CzasInc[i] = Math.Max(0, CzasInc[i] - dt * 0.5);
            if (CzasInc[i] > 20 && bezp)
            {
                K.Ustaw(i_($"SMIG_BEZP_{L}"), 0); CzasInc[i] = 0;
                Melduj($"bezp{i}", $"Mechanik: wyskoczył bezpiecznik śmigła {(i == 0 ? "lewego" : "prawego")} — za długo na INC/DEC.", 20);
            }
            sil.TrybSmigla = tryb;
            st.Choragiewka[i] = chor;   // Samolot przekazuje to do silnika
            sil.ZasilanieSkoku = prad && bezp;
            if (tryb == 2 && sil.RegulatorUszkodzony && obr > 2950)
                Melduj($"reg{i}", $"Mechanik: {(i == 0 ? "lewy" : "prawy")} kręci {obr:F0}! Regulator nie trzyma — stały skok albo chorągiewka!", 45);
            if (Pradnica[i] == false && obr > 1300) Melduj($"prad{i}", $"Mechanik: prądnica {(i == 0 ? "lewego" : "prawego")} nie ładuje.", 600);
            if (Olej[i] < 0.6 && Dziala[i]) Melduj($"olej{i}", $"Mechanik: {(i == 0 ? "lewy" : "prawy")} — spada ciśnienie oleju, {CisnOleju[i]:F0} psi, temperatura {TempOleju[i]:F0}°C.", 50);
            if (CisnPaliwa[i] < 10 && Dziala[i] && Rozruch[i] <= 0) Melduj($"pal{i}", $"Mechanik: {(i == 0 ? "lewy" : "prawy")} — ciśnienie paliwa {CisnPaliwa[i]:F0} psi! Pompa pomocnicza!", 40);
        }
        if (pr == 0 && (s.Silniki[0].ObrotySilnika > 1300 || s.Silniki[1].ObrotySilnika > 1300))
            Melduj("brakpradu", $"Mechanik: obie prądnice nie ładują, jedziemy na akumulatorze ({Napiecie:F1} V). Wyłączcie co zbędne!", 240);

        // ---------- klapy: silnik elektryczny, przełącznik UP/OFF/DOWN ----------
        int kl = K.Poz(i_("KLAPY"));
        bool klapyZas = prad && K.Wl(i_("BEZP25_1")) && !Awarie.Contains(Awaria.SilnikKlap);
        if (!klapyZas || kl == 1) st.Klapy = s.KlapyKat;
        else st.Klapy = kl == 2 ? 1 : 0;
        if (Awarie.Contains(Awaria.SilnikKlap) && K.Wl(i_("BEZP25_1")))
        {   // po skasowaniu wyłącznika silnik rusza, ale wyłącznik znów wyskakuje przy ruchu (zwarcie w silniku)
            if (kl != 1 && Math.Abs((kl == 2 ? 1 : 0) - s.KlapyKat) > 0.01 && los.NextDouble() < dt * 0.6) K.Ustaw(i_("BEZP25_1"), 0);
        }

        // ---------- podciśnienie i żyroskopy ----------
        double pompy = 0;
        for (int i = 0; i < 2; i++) if (s.Silniki[i].ObrotySilnika > 600) pompy += 1;
        if (Awarie.Contains(Awaria.PompaPodcisnienia)) pompy = Math.Max(0, pompy - 1.6);
        Podcisnienie = Jedn.Ku(Podcisnienie, Math.Min(4.6, pompy * 2.9), 2 * dt);
        s.Q.Katy(out double kurs, out double poch, out double prze);
        double sila = Math.Clamp((Podcisnienie - 1.5) / 2.0, 0, 1);   // poniżej 3,5 inHg żyroskop słabnie
        double szum = (1 - sila) * 0.05;
        ZyroPrze += (prze - ZyroPrze) * Math.Min(1, dt * 3 * sila) + (los.NextDouble() - 0.45) * szum * dt * 4;
        ZyroPoch += (poch - ZyroPoch) * Math.Min(1, dt * 3 * sila) + (los.NextDouble() - 0.55) * szum * dt * 2;
        ZyroKurs += Math.IEEERemainder(kurs - ZyroKurs, 2 * Math.PI) * Math.Min(1, dt * 3 * sila) + (los.NextDouble() - 0.4) * szum * dt * 3;
        bool klK = K.Wl(i_("AP_KLATKA_K")), klH = K.Wl(i_("AP_KLATKA_H"));
        if (!klK) ZyroKursAp = kurs; else ZyroKursAp += Math.IEEERemainder(kurs - ZyroKursAp, 2 * Math.PI) * Math.Min(1, dt * 3 * sila);
        if (!klH) { ZyroPrzeAp = 0; ZyroPochAp = 0; }
        else { ZyroPrzeAp += (prze - ZyroPrzeAp) * Math.Min(1, dt * 3 * sila); ZyroPochAp += (poch - ZyroPochAp) * Math.Min(1, dt * 3 * sila); }
        if (pompy < 1.5 && Podcisnienie < 3.2 && (s.Silniki[0].ObrotySilnika > 600 || s.Silniki[1].ObrotySilnika > 600))
            Melduj("podc", $"Mechanik: podciśnienie {Podcisnienie:F1} inHg — horyzontom i żyrokompasowi nie ufać.", 300);

        // ---------- paliwo ----------
        if (Awarie.Contains(Awaria.WyciekPaliwa))
        {
            s.MasaPaliwaKg = Math.Max(0, s.MasaPaliwaKg - dt * 0.9);   // ok. 7 gal/min
            if (CzasLotu > 0) Melduj("wyciek", "Mechanik: paliwa ubywa szybciej niż powinno — mamy wyciek!", 400);
        }
        double frac = s.MasaPaliwaKg / PaliwoPoczatek;
        double[] progi = { 0.40, 0.25, 0.15, 0.08 };
        bool test = K.Wl(i_("TEST_PALIWA"));
        for (int k = 0; k < 4; k++) LampkiPaliwa[k] = prad && (test || frac < progi[k]);

        // ---------- autopilot (uproszczony Sperry A-3) ----------
        bool olejAp = s.Silniki[0].ObrotySilnika > 600 || s.Silniki[1].ObrotySilnika > 600;
        OlejAp = Jedn.Ku(OlejAp, olejAp ? 140 : 0, 40 * dt);
        bool chceAp = K.Wl(i_("AP")) && K.Wl(i_("AP_BLOKADA")) && K.Wl(i_("BEZP12_6")) && prad;
        bool gotowy = klK && klH && OlejAp > 100 && sila > 0.5;
        if (chceAp && gotowy && !ApWlaczony) { ApWlaczony = true; apPoch = poch; }
        if (!chceAp || !gotowy) ApWlaczony = false;
        if (ApWlaczony)
        {
            apKurs = K.Wart(i_("KURS_AP")) * Jedn.Deg;
            double gZ = Math.Min(1, K.Wart(i_("AP_ZAWOR_1")) / 1.5), gW = Math.Min(1, K.Wart(i_("AP_ZAWOR_2")) / 1.5), gK = Math.Min(1, K.Wart(i_("AP_ZAWOR_3")) / 1.5);
            double bladK = Math.IEEERemainder(apKurs - ZyroKursAp, 2 * Math.PI);
            double r = -s.Q.Obroc(s.Om).Y;   // prędkość zakrętu (w prawo +)
            double celPrze = Math.Clamp(bladK * ApK1 - r * ApK2, -0.30, 0.30);
            st.Przechylenie = Math.Clamp(st.Przechylenie + gZ * ((celPrze - ZyroPrzeAp) * 2.2 + s.Om.Z * 1.4), -1, 1);
            double celPoch = apPoch + Math.Abs(Math.Sin(ZyroPrzeAp)) * 0.12;   // w zakręcie trochę więcej pochylenia (jak przy ręcznym pilotażu)
            st.Pochylenie = Math.Clamp(st.Pochylenie + gW * ((celPoch - ZyroPochAp) * 5.0 - s.Om.X * 2.0), -1, 1);
            st.Kierunek = Math.Clamp(st.Kierunek + gK * (-s.Beta * 2.0), -1, 1);
        }

        // ---------- losowe awarie ----------
        if (LosoweAwarie && wLocie && !s.NaWodzie)
        {
            DoAwarii -= dt;
            if (DoAwarii <= 0 && Awarie.Count < 3) { LosowaAwaria(s); NowyLos(false); }
        }
    }

    // ---- wskazania dla przyrządów (wysyłane w telemetrii) ----
    public bool PradDlaPrzyrzadow => Napiecie > 18 && K.Wl(Kabina.I("BEZP25_4"));
}
