// Odpowiedzi botów na pytania i rozkazy z kartki pod Tab (prośba użytkownika 2026-12-25: „dodaj nawigatorowi prośbę o kierunek do bazy, pilotowi to samo”).
// Liczby pochodzą ze stanu symulacji. Nawigator ma ten sam błąd zliczenia, co w meldunkach, więc kurs na żądanie zgadza się z podawanym w locie;
// radio pyta bazę prawdziwą depeszą, więc trwa to tyle, co nadanie, odpowiedź i zasięg nadajnika.
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public partial class BotyZalogi
{
    /// <summary>Nick człowieka na stanowisku (klucz fotela) albo null; ustawia Gra.</summary>
    public Func<string, string?>? Czlowiek;
    /// <summary>Naboje i zapasowe skrzynki km stanowiska; ustawia Gra.</summary>
    public Func<string, (int Naboje, int Skrzynki)?>? Naboje;
    /// <summary>Zgłoszenie kontaktu jak klawiszem B przy radarze (punkt na arkuszu nawigatora); ustawia Gra.</summary>
    public Action? PrzekazKontakt;

    /// <summary>Nawigator prowadzi do bazy niezależnie od etapu misji.</summary>
    public bool NawDoBazy { get; private set; }
    int radarTryb; EtapMisji radarTrybEtap;   // 0 wg misji, 1 BEACON (baza), 2 SEARCH (okręt)
    int najpierw;                             // co mechanik naprawia najpierw: 0 bez wyboru, 1 stery, 2 paliwo, 3 prąd

    static readonly string[] nazwyKm = { "burtowy L", "burtowy P", "dziób", "grzbiet", "ogon" }, stanKm = { "waist_L", "waist_P", "turret_bow", "turret_dorsal", "turret_tail" };

    /// <summary>Czy wykona to bot. Jeśli nie, człowiek na stanowisku dostaje prośbę na kartce, a przy pustym pytający dowiaduje się, że nikogo tam nie ma.</summary>
    bool JestKtoOdpowie(int nr, Systemy y, bool strzelcyBoty)
    {
        var r = BotyRozkazy.Wszystkie[nr];
        if (r.Rola == BotyRozkazy.RZaloga) return true;
        string st = BotyRozkazy.Stanowiska[r.Rola];
        if (st == "" ? strzelcyBoty : Ma(st)) return true;
        var ludzie = new List<string>();
        foreach (var s in st == "" ? stanKm : new[] { st }) if (Czlowiek?.Invoke(s) is string n && !ludzie.Contains(n)) ludzie.Add(n);
        string co = r.Nazwa + (BotyRozkazy.Pyta(nr) ? "?" : ".");
        y.Meldunki.Add(ludzie.Count > 0 ? $"Prośba do {BotyRozkazy.RoleDo[r.Rola]} ({string.Join(", ", ludzie)}): {co}"
                                        : $"Prośba: „{r.Nazwa}” — nikt nie odpowiada, stanowisko {BotyRozkazy.RoleDo[r.Rola]} jest puste.");
        return false;
    }

    // ---------------- wspólne obliczenia ----------------
    static double Obetnij(double deg) => (Math.Round(deg) % 360 + 360) % 360;

    /// <summary>Kurs z poprawką na wiatr, odległość [Mm] i czas lotu [min] do punktu.</summary>
    static (double Kurs, double Mm, double Min) Dolot(Samolot s, double x, double z)
    {
        double dx = x - s.Poz.X, dz = z - s.Poz.Z, droga = Math.Atan2(dx, -dz) / Jedn.Deg, mm = Math.Sqrt(dx * dx + dz * dz) / 1852;
        double tas = s.NaWodzie ? 140 : Math.Max(110, s.TasKt), w = s.Wiatr.NaWysokosciKt(s.NaWodzie ? 450 : s.Poz.Y);
        double kurs = KursZWiatrem(droga, tas, s.Wiatr.ZKierunku, w);
        double gs = tas * Math.Cos((kurs - droga) * Jedn.Deg) - w * Math.Cos((s.Wiatr.ZKierunku - droga) * Jedn.Deg);
        return (kurs, mm, mm / Math.Max(40, gs) * 60);
    }

    (double KursDeg, double OdlM, bool Okret)? KursDoBazy(Samolot s, Systemy y)
    {
        if (y.Misja.Awaryjne) return null;
        var (k, mm, _) = Dolot(s, Misja.PozTenderaX, Misja.PozTenderaZ);
        return (k + (Ma("navigator") ? nawBlad : 0), mm * 1852, false);
    }

    static string Czas(double min) => min < 90 ? $"{Math.Max(1, min):F0} min" : $"{(int)min / 60} h {(int)min % 60:00} min";

    /// <summary>„kurs 274°, skręt 40° w lewo, 55 Mm, ok. 24 min”.</summary>
    string Droga(Samolot s, double x, double z, double blad)
    {
        var (k, mm, min) = Dolot(s, x, z);
        double kurs = Obetnij(k + blad), skret = Math.IEEERemainder(kurs - s.KursDeg, 360);
        string gdzie = s.NaWodzie ? "" : Math.Abs(skret) < 5 ? ", lecimy dobrze" : $", skręt {Math.Abs(skret):F0}° w {(skret > 0 ? "prawo" : "lewo")}";
        return $"kurs {kurs:000}°{gdzie}, {(mm < 10 ? $"{mm:F1}" : $"{mm:F0}")} Mm, ok. {Czas(min)}";
    }

    string DoBazy(Samolot s, double blad)
    {
        double dx = Misja.PozTenderaX - s.Poz.X, dz = Misja.PozTenderaZ - s.Poz.Z;
        return Math.Sqrt(dx * dx + dz * dz) < 2000 ? "jesteśmy przy bazie." : "do bazy " + Droga(s, Misja.PozTenderaX, Misja.PozTenderaZ, blad) + ".";
    }

    static double PaliwoGal(Systemy y) => y.SumaPaliwaKg / Systemy.KgNaGal;
    static double ZuzycieGal(Systemy y) => (y.Przeplyw[0] + y.Przeplyw[1]) * Jedn.Lb / Systemy.KgNaGal;   // gal/h z przepływomierzy (lb/h)

    static bool Grupa(Instalacja i, int g) => g switch { 1 => i.Id.StartsWith("LINKA"), 2 => i.Id.StartsWith("PALIWO"), 3 => i.Id.StartsWith("WIAZKA") || i.Id.StartsWith("KABEL"), _ => false };
    int Pilnosc(Instalacja i) => (Grupa(i, najpierw) ? 2 : 0) + (i.Stan == StanInstalacji.Przerwana ? 1 : 0);

    // ---------------- odpowiedzi ----------------
    void Odpowiedz(int nr, Samolot s, Systemy y)
    {
        var m = y.Misja;
        void Mel(string t) => y.Meldunki.Add(t);
        switch (nr)
        {
            // nawigator
            case BotyRozkazy.NawKursBaza: Mel("Nawigator: " + DoBazy(s, nawBlad)); break;
            case BotyRozkazy.NawKursSektor:
            {
                double nam = m.SektorNamiarDeg * Jedn.Deg, odl = m.SektorOdlKm * 1000, sx = Math.Sin(nam) * odl, sz = -Math.Cos(nam) * odl;
                Mel((sx - s.Poz.X) * (sx - s.Poz.X) + (sz - s.Poz.Z) * (sz - s.Poz.Z) < 4000 * 4000 ? "Nawigator: jesteśmy w środku sektora patrolu." : "Nawigator: do sektora patrolu " + Droga(s, sx, sz, nawBlad) + ".");
                break;
            }
            case BotyRozkazy.NawKursOkret:
                Mel(m.Etap is EtapMisji.Odprawa or EtapMisji.Patrol ? "Nawigator: okrętu jeszcze nie wykryliśmy, nie mam jego pozycji."
                    : y.CelTonie >= 1 ? "Nawigator: okręt zatonął." : "Nawigator: do okrętu " + Droga(s, m.CelX, m.CelZ, nawBlad) + ".");
                break;
            case BotyRozkazy.NawPozycja: Mel("Nawigator: " + Pozycja(s)); break;
            case BotyRozkazy.NawWiatr:
            {
                double w = s.Wiatr.NaWysokosciKt(s.NaWodzie ? 10 : s.Poz.Y);
                string t = w < 1 ? "Nawigator: cisza, prawie nie wieje" : $"Nawigator: wiatr z {Obetnij(s.Wiatr.ZKierunku):000}°, {w:F0} kt";
                if (!s.NaWodzie)
                {   // znos = różnica między kursem a torem nad wodą
                    double znos = Math.IEEERemainder(Math.Atan2(s.V.X, -s.V.Z) / Jedn.Deg - s.KursDeg, 360), gs = Math.Sqrt(s.V.X * s.V.X + s.V.Z * s.V.Z) / Jedn.Kt;
                    t += (Math.Abs(znos) < 1 ? ", prawie nas nie znosi" : $", znosi nas {Math.Abs(znos):F0}° w {(znos > 0 ? "prawo" : "lewo")}") + $", nad wodą {gs:F0} kt";
                }
                Mel(t + "."); break;
            }
            case BotyRozkazy.NawPaliwo:
            {
                double zuz = ZuzycieGal(y), gal = PaliwoGal(y);
                if (zuz < 5) { Mel($"Nawigator: mamy {gal:F0} gal, silniki nie pracują, więc zapasu na powrót nie policzę."); break; }
                double lot = gal / zuz * 60, min = Dolot(s, Misja.PozTenderaX, Misja.PozTenderaZ).Min, zapas = lot - min;
                Mel(zapas < 0 ? $"Nawigator: paliwa nie starczy do bazy! Lotu zostało {Czas(lot)}, a do bazy {Czas(min)}. Zmniejszcie moc."
                    : $"Nawigator: do bazy ok. {Czas(min)}, paliwa na {Czas(lot)}, zapas {Czas(zapas)}" + (zapas < 45 ? " — czas wracać." : "."));   // (zgadnięte) 45 min
                break;
            }
            case BotyRozkazy.NawProwadzBaza: ProwadzDoBazy(); Mel("Nawigator: prowadzę do bazy; " + DoBazy(s, nawBlad)); break;
            case BotyRozkazy.NawProwadzMisja: NawDoBazy = false; OdNowaKurs(); Mel("Nawigator: wracam do kursów z misji."); break;

            // drugi pilot
            case BotyRozkazy.PilotGdzieBaza: Mel("Drugi pilot: " + DoBazy(s, Ma("navigator") ? nawBlad : 0)); break;
            case BotyRozkazy.PilotPrzyrzady:
                Mel(s.NaWodzie ? $"Drugi pilot: na wodzie, {s.PoWodzieKt:F0} kt, kurs {Obetnij(s.KursDeg):000}°."
                    : $"Drugi pilot: {s.IasKt:F0} kt, {Math.Round(s.Poz.Y / Jedn.Ft / 50) * 50:F0} ft, "
                      + (Math.Abs(s.Vy) < 0.5 ? "lot poziomy" : $"{(s.Vy > 0 ? "wznoszenie" : "opadanie")} {Math.Round(Math.Abs(s.Vy) / Jedn.Ft * 60 / 50) * 50:F0} ft/min") + $", kurs {Obetnij(s.KursDeg):000}°.");
                break;
            case BotyRozkazy.PilotDoBazy: Pilot.UstawTryb(TrybPilota.Baza, s); ProwadzOdpowiedz(y, "lecę do bazy"); break;
            case BotyRozkazy.PilotWyzej: ZmienLot(0, 500); break;
            case BotyRozkazy.PilotNizej: ZmienLot(0, -500); break;
            case BotyRozkazy.PilotWLewo: ZmienLot(-30, 0); break;
            case BotyRozkazy.PilotWPrawo: ZmienLot(30, 0); break;

            // mechanik
            case BotyRozkazy.MechPaliwo:
            {
                double gal = PaliwoGal(y), zuz = ZuzycieGal(y);
                bool cieknie = y.Awarie.Contains(Awaria.WyciekPaliwa) || !y.PrzewodPaliwaCaly(0) || !y.PrzewodPaliwaCaly(1);
                Mel($"Mechanik: paliwo {gal:F0} gal (skrzydła {y.ZbiornikGal[0]:F0} i {y.ZbiornikGal[1]:F0}, kadłub {y.ZbiornikGal[2] + y.ZbiornikGal[3] + y.ZbiornikGal[4]:F0})"
                    + (zuz < 5 ? ", silniki nie biorą paliwa" : $", zużycie {zuz:F0} gal/h, starczy na {Czas(gal / zuz * 60)}") + (cieknie ? ". Paliwo cieknie!" : "."));
                break;
            }
            case BotyRozkazy.MechSilniki: Mel($"Mechanik: lewy {Silnik(0)}; prawy {Silnik(1)}."); break;
            case BotyRozkazy.MechUsterki: Mel("Mechanik: " + Usterki(y)); break;
            case BotyRozkazy.MechStery: Najpierw(1, "stery"); break;
            case BotyRozkazy.MechPaliwoOlej: Najpierw(2, "przewody paliwa"); break;
            case BotyRozkazy.MechPrad: Najpierw(3, "wiązki elektryczne"); break;

            // radio
            case BotyRozkazy.RadioKursBaza: Zlec("LOST REQUEST HOMING", "pytam bazę o kurs"); break;
            case BotyRozkazy.RadioPozycja: Zlec("QTH? REQUEST POSITION FIX", "pytam bazę o naszą pozycję"); break;
            case BotyRozkazy.RadioPogoda: Zlec("WEATHER REPORT REQUEST", "pytam bazę o pogodę"); break;
            case BotyRozkazy.RadioWracamy: Zlec("RETURNING TO BASE", "zgłaszam powrót"); break;
            case BotyRozkazy.RadioAtak: Zlec("UNDER ATTACK BY FIGHTERS", "zgłaszam atak myśliwców"); break;

            // radar
            case BotyRozkazy.RadarEkran: Mel("Radar: " + Ekran(s, y)); break;
            case BotyRozkazy.RadarKontakt: if (PrzekazKontakt != null) PrzekazKontakt(); else Mel(y.ZglosKontakt(s).Meldunek); break;
            case BotyRozkazy.RadarBaza: radarTryb = 1; radarTrybEtap = m.Etap; radarCzas = -999; Mel("Radar: przełączam na BEACON, szukam radiolatarni bazy."); break;
            case BotyRozkazy.RadarOkret: radarTryb = 2; radarTrybEtap = m.Etap; radarCzas = -999; Mel("Radar: przełączam na SEARCH, szukam okrętu."); break;

            // strzelcy
            case BotyRozkazy.StrzelcyWrog: Mel("Strzelcy: " + Wrog(s, y)); break;
            case BotyRozkazy.StrzelcyAmunicja:
            {
                var l = new List<string>();
                for (int i = 0; i < stanKm.Length; i++) if (Ma(stanKm[i]) && Naboje?.Invoke(stanKm[i]) is var (n, sk)) l.Add($"{nazwyKm[i]} {n}" + (sk > 0 ? $" i {sk} {(sk == 1 ? "skrzynka" : sk < 5 ? "skrzynki" : "skrzynek")}" : ", bez zapasu"));
                Mel(l.Count == 0 ? "Strzelcy: nie wiem, ile zostało." : "Strzelcy: naboje w km: " + string.Join("; ", l) + "."); break;
            }

            // cała załoga
            case BotyRozkazy.ZalogaWracamy:
                Mel("Załoga: wracamy do bazy.");
                ProwadzDoBazy();   // człowiek-nawigator ma własny arkusz; bot, gdy wróci na stanowisko, podaje kursy do bazy
                Pilot.UstawTryb(TrybPilota.Baza, s);
                radarTryb = 1; radarTrybEtap = m.Etap; radarCzas = -999;
                if (Ma("navigator")) Mel("Nawigator: " + DoBazy(s, nawBlad)); else if (Ma("copilot")) Mel("Drugi pilot: " + DoBazy(s, 0));
                if (Ma("radio") && !CiszaRadio) Zlec("RETURNING TO BASE", "zgłaszam powrót");
                break;
        }

        void ProwadzDoBazy() { NawDoBazy = true; OdNowaKurs(); nawEtap = m.Etap; nawAtak = m.AtakTrwa; nawKurs = Obetnij(Dolot(s, Misja.PozTenderaX, Misja.PozTenderaZ).Kurs + nawBlad); nawCzas = m.Czas; }   // kurs już podany w odpowiedzi
        void OdNowaKurs() { nawEtap = (EtapMisji)(-1); nawKurs = -999; }
        void ZmienLot(double skret, double ft) =>
            Mel(!Pilot.Steruje ? "Drugi pilot: stery masz ty, zmienię lot dopiero, gdy je zostawisz." : "Drugi pilot: rozumiem, " + Pilot.Zmien(skret, ft, s) + ".");
        void Najpierw(int g, string co)
        {
            najpierw = g; MechanikPrzyPulpicie = false;
            if (naprawa >= 0 && naprawaT == 0 && !Grupa(y.Instalacje[naprawa], g) && Array.Exists(y.Instalacje, i => Grupa(i, g) && i.Stan != StanInstalacji.Sprawna && i.CzasNaprawy > 0 && i.MiejscePracy() != null)) naprawa = -1;   // jeszcze idzie: zawraca
            bool jest = Array.Exists(y.Instalacje, i => Grupa(i, g) && i.Stan != StanInstalacji.Sprawna);
            Mel($"Mechanik: najpierw {co}" + (jest ? naprawa >= 0 && naprawaT > 0 ? ", tylko skończę tę naprawę." : ", już idę." : ", na razie są całe."));
        }
        void Zlec(string tresc, string co)
        {
            if (CiszaRadio) { Mel("Radio: mam ciszę radiową, nie nadaję. Odwołasz ją rozkazem „Radio normalnie”."); return; }
            if (radioZlecenie >= 0) { Mel("Radio: jeszcze załatwiam poprzednią depeszę."); return; }
            radioZlecenie = RadioDepesze.Lista.FindIndex(d => d.Tresc == tresc); radioFaza = 0; radioOd = m.Czas; radioCzekaPodane = false;
            Mel($"Radio: {co}.");
        }
        string Silnik(int i) => !y.Dziala[i] ? s.Silniki[i].Zatarty ? "zatarty" : "stoi"
            : $"{Math.Round(s.Silniki[i].ObrotySilnika / 10) * 10:F0} obr./min, głowice {y.TempGlowic[i]:F0}°C{(y.TempGlowic[i] > Granice.GlowiceUwaga ? " (za gorące)" : "")}, olej {y.CisnOleju[i]:F0} psi{(y.PozarSilnika[i] > 0 ? ", PALI SIĘ" : "")}";
    }

    string Pozycja(Samolot s)
    {   // pozycja zliczona: namiar od bazy z błędem nawigatora
        double dx = s.Poz.X - Misja.PozTenderaX, dz = s.Poz.Z - Misja.PozTenderaZ, odl = Math.Sqrt(dx * dx + dz * dz);
        double nam = Math.Atan2(dx, -dz) + nawBlad * Jedn.Deg, x = Misja.PozTenderaX + Math.Sin(nam) * odl, z = Misja.PozTenderaZ - Math.Cos(nam) * odl;
        var (lat, lon) = Atole.NaGeo(x, z);
        static string Geo(double v, string p, string m) { int min = (int)Math.Round(Math.Abs(v) * 60); return $"{min / 60}°{min % 60:00}′{(v >= 0 ? p : m)}"; }
        string t = odl < 2000 ? "jesteśmy przy bazie" : $"jesteśmy {odl / 1852:F0} Mm od bazy, w namiarze {Obetnij(nam / Jedn.Deg):000}° ({Geo(lat, "N", "S")}, {Geo(lon, "E", "W")})";
        if (Atole.Najblizszy(x, z) is ({ } a, var d) && d < 60 * 1852)
            t += d < a.Promien ? $", nad atolem {a.Nazwa}" : $"; najbliższy atol {a.Nazwa}, {d / 1852:F0} Mm {Strona(Wzgledny(s, a.X, a.Z))}";
        return t + ".";
    }

    static double Wzgledny(Samolot s, double x, double z) => Math.IEEERemainder(Math.Atan2(x - s.Poz.X, -(z - s.Poz.Z)) / Jedn.Deg - s.KursDeg, 360);

    static string Usterki(Systemy y)
    {
        var l = new List<string>();
        for (int p = 0; p < 2; p++) if (y.PozarSilnika[p] > 0) l.Add($"POŻAR {(p == 0 ? "lewego" : "prawego")} silnika");
        for (int p = 0; p < 2; p++) if (y.PozarSkrzydla[p] > 0) l.Add($"POŻAR zbiornika w {(p == 0 ? "lewym" : "prawym")} skrzydle");
        if (y.PozarMiejsce >= 0) l.Add($"POŻAR: {Systemy.MiejscaPozaru[y.PozarMiejsce]}");
        foreach (var i in y.Instalacje) if (i.Stan != StanInstalacji.Sprawna) l.Add($"{i.Nazwa} ({(i.Stan == StanInstalacji.Przerwana ? "przerwana" : "uszkodzona")}{(i.CzasNaprawy <= 0 ? ", w locie nie naprawię" : "")})");
        foreach (var a in y.Awarie) if (a is not (Awaria.PozarSilnikaL or Awaria.PozarSilnikaP or Awaria.PozarKadluba or Awaria.PozarZbiornikaL or Awaria.PozarZbiornikaP)) l.Add(DziennikLotu.Nazwa(a).ToLowerInvariant());
        double woda = 0; foreach (var w in y.Woda) woda += w;
        if (woda > 0.05) l.Add($"woda w kadłubie {woda * 1000:F0} l");
        return l.Count == 0 ? "wszystko sprawne." : string.Join("; ", l.GetRange(0, Math.Min(5, l.Count))) + (l.Count > 5 ? $" i jeszcze {l.Count - 5}." : ".");
    }

    string Ekran(Samolot s, Systemy y)
    {
        if (!y.RadarNadaje) return "radar jeszcze nie pracuje.";
        double zakres = Kabina.ZakresyRadaru[y.K.Poz(Kabina.I("RADAR_ZAKRES"))] * 1852;
        if (y.RadarBeacon)
            return y.BazaOdlM < zakres && y.BazaOdlM > 3000 ? $"BEACON, radiolatarnia bazy {Strona(y.BazaNamiarDeg)}, {y.BazaOdlM / 1852:F0} Mm."
                : y.BazaOdlM <= 3000 ? "BEACON, baza tuż pod nami." : "BEACON, radiolatarni bazy nie ma w zakresie.";
        var l = new List<string>();
        if (y.CelNaRadarze(s)) l.Add($"okręt {Strona(y.CelNamiarDeg)}, {y.CelOdlM / 1852:F0} Mm");
        if (Atole.Najblizszy(s.Poz.X, s.Poz.Z) is ({ } a, var d) && d < Math.Min(zakres, Systemy.ZasiegEcha(s.Poz.Y) * y.RadarJakosc))
        {
            double w = Wzgledny(s, a.X, a.Z), pol = Kabina.PolSektoraRadaru(y.K.Wart(Kabina.I("RADAR_POKR_10"))) / Jedn.Deg;
            if (d < a.Promien) l.Add($"ląd dookoła, jesteśmy nad atolem {a.Nazwa}"); else if (Math.Abs(w) <= pol) l.Add($"ląd {Strona(w)}, {d / 1852:F0} Mm ({a.Nazwa})");
        }
        return "SEARCH, " + (l.Count == 0 ? "czysta woda, żadnego echa." : string.Join("; ", l) + ".");
    }

    static string Wrog(Samolot s, Systemy y)
    {
        var l = new List<string>();
        double widac = Pogoda.ZasiegObserwacji(s.Poz, s.Czas, y.Zegar, 8000);   // (zgadnięte) myśliwiec widać najdalej z 8 km
        foreach (var w in y.Wrogowie)
        {
            var d = w.P - s.Poz;
            if (!w.Jest || w.Etap == EtapWroga.Spada || d.Dl > widac) continue;
            int godz = ((int)Math.Round(Wzgledny(s, w.P.X, w.P.Z) / 30) % 12 + 12) % 12;
            l.Add($"Zero na godzinie {(godz == 0 ? 12 : godz)}, {(d.Y > 150 ? "wyżej" : d.Y < -150 ? "niżej" : "na naszej wysokości")}, {d.Dl / 1000:F1} km{(w.Pali ? ", pali się" : w.Etap == EtapWroga.Ucieczka ? ", odchodzi" : "")}");
        }
        return l.Count == 0 ? "nikogo nie widać." : string.Join("; ", l) + ".";
    }

    // ---------------- depesza na rozkaz ----------------
    int radioZlecenie = -1, radioFaza;   // numer depeszy; 0 nastawia i nadaje, 1 nadaje i czeka na odpowiedź, 2 odbiera odpowiedź
    double radioOd; bool radioCzekaPodane;

    bool RadioZlecenie(Systemy y, ListaRozruchu.Wsk w, string czekaRozruch)
    {
        var m = y.Misja;
        if (radioFaza == 0)
        {
            var rn = ListaRozruchu.RuchNadajnika(y.K, w);
            string czeka = czekaRozruch != "" ? czekaRozruch : rn.Czeka;
            if (czekaRozruch == "" && Ustaw(y, rn)) return true;
            if (czeka != "")
            {
                if (!radioCzekaPodane) { radioCzekaPodane = true; y.Meldunki.Add($"Radio: nadajnik jeszcze niegotowy ({czeka}), nadam, jak będzie można."); }
                if (m.Czas - radioOd > 180) { radioZlecenie = -1; y.Meldunki.Add("Radio: nadajnik dalej nie działa, odkładam depeszę."); }   // (zgadnięte) 3 min
                return false;
            }
            if (y.NadajeAutomat || y.OdpowiedzZa > 0 || y.BazaOdpowiada) return false;
            y.NadajDepesze(radioZlecenie);
            if (!y.NadajeAutomat) return false;   // GO-9 odmówił: spróbuje znów za chwilę
            radioFaza = 1; radioOd = m.Czas;
            return true;
        }
        if (y.NadajeAutomat) { radioOd = m.Czas; return false; }
        if (radioFaza == 1)
        {
            if (y.BazaOdpowiada) radioFaza = 2;
            else if (y.OdpowiedzZa <= 0 && m.Czas - radioOd > 15) { radioZlecenie = -1; y.Meldunki.Add("Radio: nadałem, baza nie odpowiada (za słaby sygnał albo za daleko)."); }   // (zgadnięte) 15 s ciszy
            return false;
        }
        if (y.BazaOdpowiada) return false;   // odbiera do końca
        radioZlecenie = -1;
        y.Meldunki.Add("Radio: " + PoPolsku(y));
        return false;
    }

    /// <summary>Odpowiedź bazy po polsku: tylko to, co naprawdę było w depeszy.</summary>
    static string PoPolsku(Systemy y)
    {
        int id = y.BazaOdpId;
        if (Array.IndexOf(RadioDepesze.Nierozpoznana, id) >= 0) return "baza nie zrozumiała depeszy, prosi o powtórzenie.";
        string t = RadioDepesze.Odpowiedzi[id]; var l = new List<string>();
        void Gdy(string znak, string co) { if (t.Contains(znak)) l.Add(RadioDepesze.Wypelnij(co, y.OdpParam)); }
        Gdy("{QDM}", "kurs do bazy {QDM}°"); Gdy("{QTE}", "jesteśmy w namiarze {QTE}° od bazy"); Gdy("{NM}", "odległość {NM} Mm");
        if (t.Contains("{WX}")) l.Add("pogoda: " + Pogoda.NazwyKrotkie[(int)Pogoda.Rodzaj]);
        if (t.Contains("{WIND}") || t.Contains("{WDIR}")) l.Add(RadioDepesze.Wypelnij("wiatr z {WDIR}°, {WKT} kt", y.OdpParam));
        Gdy("{SEA}", "stan morza {SEA}"); Gdy("{VIS}", "widzialność {VIS} Mm"); Gdy("{ETA}", "przylot ok. {ETA}");
        return l.Count == 0 ? $"baza potwierdza odbiór („{RadioDepesze.Wypelnij(t, y.OdpParam)}”)." : "baza podaje: " + string.Join(", ", l) + ".";
    }
}
