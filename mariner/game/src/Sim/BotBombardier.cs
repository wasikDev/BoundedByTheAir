// Bot-bombardier (zlecenie użytkownika 2026-12-27: „Okej poprawmy to”, lista braków do 100%) i podejście 2. pilota-bota do ataku. Liczy host.
// Bombardier robi to, co gracz w tym fotelu: przygotowuje tablicę bomb (ta sama lista co wiersz TY), zaznacza okręt w celowniku, naprowadza
// pilota (P.D.I. i głosem), a zrzut idzie z celownika (drzwi otwiera celownik, SystemyPulpit.cs). Gdy tor jest zły, sam kasuje cel i prosi o nowe podejście.
// Myli się jak człowiek: stała skłonność (poprawia ją po obejrzeniu wybuchów), losowy błąd każdego celowania rosnący z wysokością,
// źle oceniony ruch okrętu; strach pogarsza jedno i drugie. Człowiek w fotelu przejmuje celownik od razu, już bez błędów bota.
// Torpedy należą do pilotów: pilot-człowiek zrzuca je sam. Bot zrzuca tylko wtedy, gdy sam prowadzi (nikt nie trzyma sterów) i atakuje.
// Wartości oznaczone (zgadnięte) nie mają źródła.
using System;

namespace Mariner.Sim;

public partial class BotyZalogi
{
    // ---- (zgadnięte) bombardier ----
    public const double CelowanieOd = 4500;                        // m: z tylu najdalej zaznacza okręt (wysoko: dalej, 45 s przed zrzutem)
    public const double ZapasCelowania = 12;                       // s: bliżej zrzutu już nie zaznacza
    public const double KatCelowania = 30;                         // °: okręt musi być przed dziobem
    public const double SklonnoscM = 12;                           // m: stały błąd tego człowieka (1 sigma), po każdym zrzucie ×0,6
    public const double BladBazowyM = 8, BladNaMetr = 0.035;       // m i m na metr wysokości: błąd jednego celowania (wzdłuż ×1,5)
    public const double OcenaRuchu = 0.6, OcenaRuchuSigma = 0.35;  // jaką część ruchu okrętu przez czas spadania bomb odgadnie
    public const double MaxBokM = 120, MaxPrzechylDeg = 15;        // przy gorszym torze nie zrzuca
    public const float OdstepSerii = 1.5f;                         // podziałka interwałomierza: 50 ft między bombami
    // ---- (zgadnięte) podejście 2. pilota-bota ----
    public const double AtakWys = 1000 * Jedn.Ft, AtakKt = 140;    // jak podpowiedź pilota (Prowadzenie.cs)
    public const double TorpWys = 600 * Jedn.Ft;                   // limit Mk 13 w grze: 800 ft
    public const double OdejscieM = 6500, ZaBliskoBomby = 700, ZaBliskoTorpeda = 800;
    public const double BladTorpedyDeg = 3.5, BladPredkosci = 0.30, BladKursuDeg = 15, DrugaTorpedaPo = 1.5;   // 1 sigma: celowanie, ocena prędkości i kursu okrętu

    public const double UnikKat = 30, UnikWys = 45;                // °, m: wężyk pod ogniem okrętu

    /// <summary>Rozkaz z kartki: bombardier niczego nie zrzuca.</summary>
    public bool BombyWstrzymane;
    readonly Random losB;
    readonly double umBom;                    // 0,3–0,65: przeciętny, nie as
    double skWzdluz, skBok;                   // stała skłonność [m]
    bool mojCel, czekaPrzelotu, bylZrzut, podanoCzas; int bombPrzed;
    double reakcjaBom, brakZa, brakCo = 15, mowaZa; int ostatniaKomenda;

    double GaussB() { double u = 1 - losB.NextDouble(), v = losB.NextDouble(); return Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v); }
    static double Kat180(double a) => Math.IEEERemainder(a, 360);
    static double NamiarOkretu(Samolot s, Misja m) => Math.Atan2(m.CelX - s.Poz.X, -(m.CelZ - s.Poz.Z)) / Jedn.Deg;
    static bool WidacOkret(Samolot s, Systemy y) => y.CelTonie < 1 && y.Misja.OdlCelu(s.Poz) < Pogoda.ZasiegObserwacji(s.Poz, s.Czas, y.Zegar, Misja.ZasiegWzroku);

    void BombardierOdNowa()
    {
        mojCel = czekaPrzelotu = bylZrzut = podanoCzas = false; mowaZa = 0; brakZa = 10; brakCo = 15; ostatniaKomenda = 0; reakcjaBom = -1;
        skWzdluz = SklonnoscM * GaussB(); skBok = SklonnoscM * GaussB();
        odejscie = torpTura = mimoDziur = false; torpZrzut = -1;
    }

    // ---------------- tablica bomb: jeden ruch na raz ----------------
    bool Bombardier(Samolot s, Systemy y, ListaRozruchu.Wsk w)
    {
        var m = y.Misja;
        bool Na(string id, float v) { int i = Kabina.I(id); return y.K.W[i] != v && y.K.Ustaw(i, v); }
        bool poAtaku = m.Atak != StanAtaku.Brak && !m.AtakTrwa;
        if (poAtaku || BombyWstrzymane || y.Bomby == 0)
        {   // zabezpiecza to, co zostało; zostawia zasilanie (P.D.I.)
            if (y.SeriaBomb) return false;
            if (Na("BOM_AUTOMAT", 0) || Na("BOM_AUTOMAT_OSL", 0) || Na("BOM_ZAPALNIKI", 0)) return true;
            if (!poAtaku) return false;
            foreach (int i in new[] { 0, 1 })
            {   // drzwi otwarte ręcznie: CLOSE trzyma się, aż się zamkną, potem puszcza
                string id = i == 0 ? "BOM_DRZWI_L" : "BOM_DRZWI_P"; int poz = y.K.Poz(Kabina.I(id));
                if (y.DrzwiKomor[i] > 0 && poz != 0 && y.TablicaBomb) return Na(id, 0);
                if (y.DrzwiKomor[i] <= 0 && poz != 1) return Na(id, 1);
            }
            return false;
        }
        if (Ustaw(y, ListaRozruchu.RuchWLocie("bombardier", m.Etap, y.K, w))) return true;
        // wszystkie bomby w jednym przelocie: drugi raz nad działa okrętu to zwykle strata samolotu
        return m.Etap is EtapMisji.Kontakt or EtapMisji.Zameldowano && y.K.Wl(Kabina.I("BOM_AUTOMAT")) && (Na("BOM_SELECT_TRAIN", 0) || Na("BOM_LICZBA", Systemy.BombNaPoczatek) || Na("BOM_ODSTEP", OdstepSerii));
    }

    /// <summary>Czego bombardier potrzebuje od innych („” = nic).</summary>
    static string ProsbaBombardiera(Systemy y) =>
        !y.PradDziobu ? "mechanik, brak prądu na dziobie: szyna i obwód G7"
        : !y.K.Wl(Kabina.I("RYGIEL_BOMB")) ? "piloci, blokada wyrzutników bomb UNLOCK (tablica 18)"
        : !y.K.Wl(Kabina.I("KLUCZ_BOMB")) ? "piloci, klucz bomb w gniazdo (pulpit 32)"
        : y.TablicaBomb && !y.CelownikZasilony ? "mechanik, celownik bez zasilania: obwód D8" : "";

    // ---------------- celownik i naprowadzanie: co krok ----------------
    void BombardierCelowanie(double dt, Samolot s, Systemy y)
    {
        void Mel(string t) => y.Meldunki.Add("Bombardier: " + t);
        var m = y.Misja; var em = Emocje.Kto("bombardier");
        double kat = Kat180(NamiarOkretu(s, m) - s.KursDeg), odl = m.OdlCelu(s.Poz);
        brakZa -= dt; mowaZa -= dt;
        if (mojCel && !y.CelownikMaCel)
        {   // bomby poszły albo przelot bez zrzutu
            mojCel = false; czekaPrzelotu = true;
            if (y.SeriaBomb || y.Bomby < bombPrzed) { bylZrzut = true; if (y.Bomby > 0) mowaZa = 0; }
        }
        if (czekaPrzelotu && Math.Abs(kat) > 90)
        {
            czekaPrzelotu = false;
            if (bylZrzut) { bylZrzut = false; skWzdluz *= 0.6; skBok *= 0.6; }   // widział wybuchy: poprawka
            if (m.AtakTrwa && y.Bomby > 0 && !Pilot.Steruje) Mel("nowe podejście: prosto przez 3 Mm, potem zawracaj na okręt.");
        }
        bool moze = m.AtakTrwa && !s.NaWodzie && y.Bomby > 0 && !BombyWstrzymane && y.CelTonie <= 0;
        if (!moze)
        {
            if (mojCel) { mojCel = false; y.Meldunki.Add(y.UstawCelownik(-1, s)); }
            reakcjaBom = -1; brakZa = Math.Max(brakZa, 10); return;
        }
        if (em.Zastygl > 0) return;

        if (mojCel) { Naprowadzaj(s, y, Mel); return; }
        if (y.CelownikMaCel) return;                                  // cel po człowieku, który wstał: celownik prowadzi go dalej
        string prosba = ProsbaBombardiera(y);
        if (prosba != "")
        {
            if (odl < 12000 && brakZa <= 0) { brakZa = brakCo = Math.Min(180, brakCo * 2); Mel($"{prosba}. Bez tego nie zrzucę."); }
            return;
        }
        brakZa = Math.Max(brakZa, 10);                                // (zgadnięte) 10 s, żeby inni zdążyli sami
        if (czekaPrzelotu || !y.CelownikZasilony || y.BrakDoZrzutu(true) != "" || !WidacOkret(s, y)) { reakcjaBom = -1; return; }
        double vg = Math.Max(30, Math.Sqrt(s.V.X * s.V.X + s.V.Z * s.V.Z)), tSpad = Math.Sqrt(2 * Math.Max(1, s.Poz.Y) / 9.81) * 1.05;
        double doZrzutu = odl / vg - tSpad;
        if (Math.Abs(kat) > KatCelowania || doZrzutu < ZapasCelowania || odl > CelowanieOd && doZrzutu > 45) { reakcjaBom = -1; return; }
        if (reakcjaBom < 0) reakcjaBom = (1.5 + 2.5 * losB.NextDouble()) * em.Zwloka;
        if ((reakcjaBom -= dt) > 0) return;
        reakcjaBom = -1;

        y.Meldunki.Add(y.UstawCelownik(Systemy.KodujCel(m.CelX - s.Poz.X, m.CelZ - s.Poz.Z), s));
        if (!y.CelownikMaCel) return;
        double sg = (BladBazowyM + BladNaMetr * s.Poz.Y) * (1.4 - 0.6 * umBom) * em.Rozrzut;
        double wzdl = skWzdluz + 1.5 * sg * GaussB(), bok = skBok + sg * GaussB();
        double nx = (m.CelX - s.Poz.X) / odl, nz = (m.CelZ - s.Poz.Z) / odl;
        double ruch = m.CelKt * Jedn.Kt * tSpad * (OcenaRuchu + OcenaRuchuSigma * GaussB()), k = m.CelKursDeg * Jedn.Deg;
        y.CelownikBlad = new W3(nx * wzdl - nz * bok + Math.Sin(k) * ruch, 0, nz * wzdl + nx * bok - Math.Cos(k) * ruch);
        mojCel = true; podanoCzas = false; bombPrzed = y.Bomby; mowaZa = 4; ostatniaKomenda = 99;
    }

    void Naprowadzaj(Samolot s, Systemy y, Action<string> mel)
    {
        double t = y.CelownikT;
        s.Q.Katy(out _, out _, out double prze);
        if (t is > 0 and < 2.5 && (Math.Abs(y.CelownikBok) > MaxBokM || Math.Abs(prze) > MaxPrzechylDeg * Jedn.Deg))
        {
            y.UstawCelownik(-1, s);
            mojCel = false; czekaPrzelotu = true;
            mel(Math.Abs(y.CelownikBok) > MaxBokM ? $"nie zrzucam, cel {Math.Abs(y.CelownikBok):F0} m {(y.CelownikBok > 0 ? "na prawo" : "na lewo")} od toru." : "nie zrzucam, za duży przechył.");
            return;
        }
        if (Pilot.Steruje) return;                                    // 2. pilot-bot leci wg P.D.I., bez gadania
        if (t is > 0 and < 10 && !podanoCzas) { podanoCzas = true; mowaZa = 5; mel("dziesięć sekund, trzymaj prosto i poziomo."); return; }
        if (mowaZa > 0 || t < 4) return;
        double a = y.Pdi * 0.3 / Jedn.Deg;
        int komenda = Math.Abs(a) < 2 ? 0 : Math.Sign(a);
        if (komenda == 0 && ostatniaKomenda == 0) return;
        ostatniaKomenda = komenda; mowaZa = 6;
        mel(komenda == 0 ? "tak trzymać." : $"{Math.Abs(a):F0}° w {(a > 0 ? "prawo" : "lewo")}.");
    }

    /// <summary>Człowiek siadł za bota: celownik śledzi okręt dokładnie, jak po zaznaczeniu przez gracza.</summary>
    void BombardierOddaje(Systemy y)
    {
        if (mojCel) y.CelownikBlad = W3.Zero;
        mojCel = czekaPrzelotu = false; reakcjaBom = -1;
    }

    // ---------------- 2. pilot-bot: podejście do ataku ----------------
    bool odejscie, torpTura; double kursOdejscia, torpOdl, torpKat, torpMn, torpKurs;
    double torpZrzut = -1;                    // chwila zrzutu pierwszej torpedy; ≥ 0 = są przełączniki do cofnięcia na SAFE

    bool BombyDoUzycia(Systemy y) => y.Bomby > 0 && (Ma("bombardier") ? !BombyWstrzymane : Czlowiek?.Invoke("bombardier") != null);
    static int NastepnaTorpeda(Systemy y) => y.Torpedy[0].Stan == 1 ? 0 : y.Torpedy[1].Stan == 1 ? 1 : -1;
    static bool TorpedaBiegnie(Systemy y) => Array.Exists(y.Torpedy, t => t.Stan is 2 or 3);
    /// <summary>2. pilot-bot prowadzi atak: ma stery i rozkaz „Atakuj okręt” albo leci wg nawigatora-bota, a baza kazała atakować.</summary>
    bool PilotAtakuje(Systemy y) => Pilot.Steruje && y.Misja.AtakTrwa && (Pilot.Tryb == TrybPilota.Atak || Pilot.Tryb == TrybPilota.Nawigator && Ma("navigator"));

    static bool SlabeSkrzydlo(Samolot s) => s.WytrzymaloscSkrzydla(0) < 0.75 || s.WytrzymaloscSkrzydla(1) < 0.75;   // jak ostrzeżenie „mocno postrzelane”
    bool mimoDziur;                           // rozkaz ataku wydany już po takim trafieniu: idzie mimo to
    /// <summary>Kurs, wysokość i prędkość podejścia; null = nie ma ataku albo nie wiadomo, gdzie okręt.</summary>
    (double KursDeg, double WysM, double IasKt)? Podejscie(Samolot s, Systemy y)
    {
        var m = y.Misja;
        if (Pilot.Tryb == TrybPilota.Atak && m.Atak != StanAtaku.Trwa && Pilot.Steruje)
        {
            bool nav = Ma("navigator");
            Pilot.UstawTryb(nav ? TrybPilota.Nawigator : TrybPilota.Kurs, s);
            y.Meldunki.Add("Drugi pilot: koniec ataku, " + (nav ? "lecę wg nawigatora." : "trzymam kurs."));
        }
        if (!PilotAtakuje(y) || s.NaWodzie) { odejscie = torpTura = false; return null; }
        if (!y.Dziala[0] || !y.Dziala[1] || y.PozarSilnika[0] > 0 || y.PozarSilnika[1] > 0 || y.PozarSkrzydla[0] > 0 || y.PozarSkrzydla[1] > 0 || SlabeSkrzydlo(s) && !mimoDziur)
        {   // z takim uszkodzeniem drugi raz pod działa nie idzie; po odlocie 11 Mm misja zamyka atak
            odejscie = torpTura = false;
            Pilot.UstawTryb(TrybPilota.Baza, s);
            y.Meldunki.Add("Drugi pilot: dostaliśmy za mocno, przerywam atak i lecę do bazy.");
            return null;
        }
        double odl = m.OdlCelu(s.Poz), namiar = NamiarOkretu(s, m);
        if (Pilot.Tryb == TrybPilota.Nawigator && odl > Misja.ZasiegWzroku) { odejscie = false; return null; }   // dolot prowadzi nawigator
        if (!Ma("navigator") && !y.CelNaRadarze(s) && !WidacOkret(s, y)) return null;
        bool bomby = BombyDoUzycia(y); int torp = NastepnaTorpeda(y);
        double wys = bomby || torp < 0 ? AtakWys : TorpWys;
        (double, double, double) Do(double tor) => (KursZWiatrem(tor, s.TasKt, s.Wiatr.ZKierunku, s.Wiatr.NaWysokosciKt(s.Poz.Y)), wys, AtakKt);
        // pod ogniem, dopóki nie celujemy: wężykiem w bok i w górę–dół (profil „Uniki” z testu `obrona`)
        (double, double, double) Unik((double K, double W, double V) c) => !y.Obrona.Strzela || y.CelownikMaCel ? c
            : (c.K + UnikKat * Math.Sign(Math.Sin(2 * Math.PI * s.Czas / 14)), c.W + UnikWys * Math.Sin(2 * Math.PI * s.Czas / 11), c.V);
        void Odejdz(double kurs) { odejscie = true; torpTura = false; kursOdejscia = kurs; }
        if (odejscie && odl > OdejscieM) odejscie = false;
        if (!odejscie && !bomby && (torp < 0 || y.BombyLeca || TorpedaBiegnie(y)))
        {   // czeka na wynik z dala od dział
            if (torp < 0 && !TorpedaBiegnie(y) && !y.BombyLeca) return null;
            if (!torpTura) Odejdz(s.KursDeg);
        }
        if (odejscie) return Unik((kursOdejscia, wys, AtakKt));
        if (bomby)
        {
            if (odl < ZaBliskoBomby || Ma("bombardier") && czekaPrzelotu) { Odejdz(s.KursDeg); return Unik((kursOdejscia, wys, AtakKt)); }
            return odl > CelowanieOd ? Unik(Do(namiar)) : Do(namiar);   // bliżej prosto: bombardier celuje
        }

        // ---- torpeda: z burty okrętu, z wyprzedzeniem ----
        if (!torpTura)
        {
            if (Math.Abs(Math.Sin((m.CelKursDeg - namiar) * Jedn.Deg)) < 0.5 && odl > 3000)
            {   // za bardzo od dziobu albo rufy: najpierw na trawers, po stronie, po której jesteśmy
                double k = m.CelKursDeg * Jedn.Deg, nx = Math.Cos(k), nz = Math.Sin(k);
                double str = (s.Poz.X - m.CelX) * nx + (s.Poz.Z - m.CelZ) * nz >= 0 ? 5000 : -5000;
                return Unik(Do(Math.Atan2(m.CelX + nx * str - s.Poz.X, -(m.CelZ + nz * str - s.Poz.Z)) / Jedn.Deg));
            }
            if (odl > 5000) return Unik(Do(namiar));
            torpTura = true;
            double g = Emocje.Kto("copilot").Rozrzut;
            torpOdl = 1200 + 300 * losB.NextDouble(); torpKat = BladTorpedyDeg * g * GaussB();
            torpMn = Math.Max(0, 1 + BladPredkosci * g * GaussB()); torpKurs = BladKursuDeg * g * GaussB();
            y.Meldunki.Add($"Drugi pilot: podchodzę do zrzutu torped.");
        }
        double vg = Math.Sqrt(s.V.X * s.V.X + s.V.Z * s.V.Z);
        double cel = namiar + torpKat + Systemy.WyprzedzenieTorpedy(m.CelKursDeg + torpKurs, m.CelKt * torpMn, namiar, odl, vg, s.Poz.Y);
        if (odl < ZaBliskoTorpeda)
        {
            y.Meldunki.Add("Drugi pilot: nie zdążyłem ustawić się do zrzutu, zawracam na nowe podejście.");
            Odejdz(s.KursDeg); return (kursOdejscia, wys, AtakKt);
        }
        s.Q.Katy(out _, out _, out double prze);
        double tor = Math.Atan2(s.V.X, -s.V.Z) / Jedn.Deg;
        if (torp == 1 && torpZrzut >= 0 && s.Czas - torpZrzut < DrugaTorpedaPo) return Do(tor);
        if (odl < torpOdl && Math.Abs(Kat180(cel - tor)) < 2.5 && s.Poz.Y < Prowadzenie.MaxFt * Jedn.Ft && s.IasKt < Prowadzenie.MaxKt && Math.Abs(prze) < 10 * Jedn.Deg
            && Emocje.Kto("copilot").Zastygl <= 0 && TorpedaGotowa(y, torp))
        {
            int i = Kabina.I($"TORP_{torp + 1}");
            y.K.Ustaw(i, 1); Ruchy?.Invoke("copilot", i); torpZrzut = s.Czas;
            if (NastepnaTorpeda(y) == 0 && y.Torpedy[1].Stan == 1) return Do(cel);   // obie w jednym podejściu: druga chwilę później
            Odejdz(s.KursDeg + (Kat180(m.CelKursDeg - namiar) > 0 ? -100 : 100));   // odskok za rufę okrętu
            return (kursOdejscia, wys, AtakKt);
        }
        return (s.KursDeg + 1.5 * Kat180(cel - tor), wys, AtakKt);   // prowadzi tor nad wodą, nie dziób: wiatr sam się znosi
    }

    static bool TorpedaGotowa(Systemy y, int i) => y.K.Wl(Kabina.I("KLUCZ_TORP")) && y.K.Wl(Kabina.I("BEZP_TORP")) && y.K.Wl(Kabina.I("RYGIEL_TORP")) && y.K.Wl(Kabina.I($"TORP_OSL_{i + 1}")) && !y.K.Wl(Kabina.I($"TORP_{i + 1}"));

    /// <summary>Przełączniki 2. pilota do ataku. Blokady wyrzutników (tablica 18) zwalnia tylko wtedy, gdy sam prowadzi atak: pilot mógł je zostawić celowo.</summary>
    bool PilotPrzygotujAtak(Systemy y)
    {
        bool Na(string id, float v) { int i = Kabina.I(id); return y.K.W[i] != v && y.K.Ustaw(i, v); }
        if (torpZrzut >= 0)
        {
            for (int i = 0; i < 2; i++) if (y.Torpedy[i].Stan != 1 && (Na($"TORP_{i + 1}", 0) || Na($"TORP_OSL_{i + 1}", 0))) return true;
            if (NastepnaTorpeda(y) < 0) torpZrzut = -1;
        }
        if (!PilotAtakuje(y)) return false;
        if (y.Bomby > 0 && Na("RYGIEL_BOMB", 1)) return true;
        if (BombyDoUzycia(y) || NastepnaTorpeda(y) < 0) return false;
        if (Na("KLUCZ_TORP", 1) || Na("BEZP_TORP", 1) || Na("RYGIEL_TORP", 1)) return true;
        for (int i = 0; i < 2; i++) if (y.Torpedy[i].Stan == 1 && Na($"TORP_OSL_{i + 1}", 1)) return true;
        return false;
    }

    string RaportBombardiera(Samolot? s, Systemy y)
    {
        if (y.Bomby == 0) return "Bombardier: komory puste.";
        if (BombyWstrzymane) return $"Bombardier: bomb {y.Bomby}, zrzut wstrzymany na rozkaz.";
        if (y.Misja.AtakTrwa && ProsbaBombardiera(y) is { Length: > 0 } p) return $"Bombardier: bomb {y.Bomby}, czekam: {p}.";
        if (!y.Misja.AtakTrwa) return $"Bombardier: bomb {y.Bomby}, czekam na rozkaz ataku.";
        return $"Bombardier: bomb {y.Bomby}, " + (y.CelownikMaCel ? "cel w celowniku, piloci wg P.D.I." : s != null && WidacOkret(s, y) ? $"okręt {Strona(Kat180(NamiarOkretu(s, y.Misja) - s.KursDeg))}, naprowadź na niego dziób." : "okrętu nie widzę.");
    }
}
