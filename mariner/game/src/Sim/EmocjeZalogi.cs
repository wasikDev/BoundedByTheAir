// Emocje i morale naszej załogi (prośba użytkownika 2026-12-26: „skoro piloci Zero mają morale, to nasza załoga też musi reagować w różny sposób”).
// Liczy host. Każdy bot ma:
//   - strach 0..1: skacze od zdarzeń (trafienie obok, rana kolegi) i dąży do poziomu zagrożenia (Zero, okręt, pożar, woda, burza); w spokoju opada w ok. pół minuty;
//   - morale 0..1: zmienia się powoli; rośnie po zestrzeleniu, zatopieniu okrętu, ugaszeniu pożaru, kawie i dobrym słowie, spada po trafieniach, pudłach i rannych;
//   - odwagę i charakter, losowane na lot: opanowany trzyma się, nerwowy strzela długimi seriami i bywa, że zastyga, zapalczywy wpada w złość i strzela za wcześnie.
// Skutki: rozrzut, refleks i długość serii strzelców, tempo ruchów przy pulpitach i napraw. Sterów samolotu strach 2. pilota nie rusza (żeby nie rozbijał lotu).
// Strach się udziela; człowiek stojący obok uspokaja, tak samo rozkaz „Uspokój załogę” z kartki pod Tab.
// Gracz ma tylko strach, i to bez wpływu na sterowanie: słychać serce i oddech, lekko drżą ręce (Gra/Emocje.cs).
// Wszystkie liczby są zgadnięte (C); wpływ na walkę pilnuje test boty_celnosc, przebieg emocji test emocje.
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public enum Nastroj { Spokojny, Spiety, Zdenerwowany, Przerazony, Zaciety, Przybity }
public enum Charakter { Opanowany, Nerwowy, Zapalczywy }

/// <summary>Stan jednego człowieka.</summary>
public class Emocje
{
    public static readonly string[] Nazwy = { "spokojny", "spięty", "zdenerwowany", "przerażony", "zacięty", "przybity" };
    public double Strach, Morale = 0.65, Odwaga = 0.6;
    public Charakter Charakter;
    /// <summary>s do odzyskania głowy: siedzi i nic nie robi.</summary>
    public double Zastygl;
    public double BezZastygania;          // s, zanim może zastygnąć znowu
    public double Cel;                    // poziom, do którego dąży strach

    public Emocje() { }
    public Emocje(Random los)
    {
        Odwaga = 0.3 + 0.6 * los.NextDouble();
        double u = los.NextDouble();
        Charakter = u < 0.4 ? Charakter.Opanowany : u < 0.7 ? Charakter.Nerwowy : Charakter.Zapalczywy;
        Morale = 0.55 + 0.2 * los.NextDouble();
    }

    public Nastroj Nastroj => Strach > 0.45 && Charakter == Charakter.Zapalczywy && Morale > 0.35 ? Nastroj.Zaciety
        : Strach > 0.72 ? Nastroj.Przerazony : Strach > 0.45 ? Nastroj.Zdenerwowany : Strach > 0.2 ? Nastroj.Spiety
        : Morale < 0.35 ? Nastroj.Przybity : Nastroj.Spokojny;

    double Nad => Math.Max(0, Strach - 0.35);                         // do 0,35 strach tylko wyostrza uwagę
    bool Ostry => Strach is > 0.12 and < 0.35;
    double Nerwowosc => Charakter switch { Charakter.Opanowany => 0.6, Charakter.Nerwowy => 1.2, _ => 1 };

    /// <summary>Rozrzut strzelca.</summary>
    public double Rozrzut => (Ostry ? 0.93 : 1 + 0.5 * Nad * Nerwowosc) * (1.12 - 0.18 * Morale);
    /// <summary>Czas reakcji i każdego ruchu przy pulpicie. Zapalczywy przyspiesza, przybity zwalnia.</summary>
    public double Zwloka => (Ostry ? 0.9 : Charakter == Charakter.Zapalczywy ? 1 - 0.2 * Nad : 1 + 0.8 * Nad * Nerwowosc) * (Morale < 0.35 ? 1.2 : 1);
    /// <summary>Długość serii: wystraszony i rozzłoszczony nie puszczają spustu.</summary>
    public double Seria => 1 + Nad * Charakter switch { Charakter.Opanowany => 0.3, Charakter.Nerwowy => 1.4, _ => 1.1 };
    /// <summary>Z jakiej odległości otwiera ogień.</summary>
    public double Zasieg => 1 + Nad * Charakter switch { Charakter.Opanowany => 0, Charakter.Nerwowy => 0.5, _ => 0.4 };
    /// <summary>Czas naprawy: trzęsą się ręce.</summary>
    public double Naprawa => 1 + 0.5 * Nad * Nerwowosc;

    /// <summary>Jak mocno charakter przeżywa zagrożenie.</summary>
    public double Czuly => Charakter switch { Charakter.Opanowany => 0.85, Charakter.Nerwowy => 1.25, _ => 1 };

    public void Przestrasz(double ile) => Strach = Math.Min(1, Strach + ile * Czuly * (1.35 - 0.8 * Odwaga) * (1.2 - 0.4 * Morale));
    public void Duch(double ile) => Morale = Math.Clamp(Morale + ile, 0, 1);

    public void Krok(double dt, bool ktosObok)
    {
        double tau = Cel > Strach ? 4 : (ktosObok ? 14 : 28) * (1.3 - 0.6 * Odwaga);
        Strach = Math.Clamp(Strach + (Cel - Strach) * Math.Min(1, dt / tau), 0, 1);
        if (Strach < 0.2) Morale += (0.65 - Morale) * dt / 600;      // spokój: duch powoli wraca do zwykłego
        Zastygl = Math.Max(0, Zastygl - dt); BezZastygania = Math.Max(0, BezZastygania - dt);
    }

    /// <summary>Bajt do sieci: nastrój (3 bity; 6 = zastygł) i strach (0..31).</summary>
    public byte Pakuj() => (byte)((Zastygl > 0 ? 6 : (int)Nastroj) | (int)Math.Round(Strach * 31) << 3);
    public static (Nastroj Nastroj, double Strach) Rozpakuj(byte b) => ((b & 7) < 6 ? (Nastroj)(b & 7) : Nastroj.Przerazony, (b >> 3) / 31.0);
    public static bool CzyZastygl(byte b) => (b & 7) == 6;
}

/// <summary>Emocje całej załogi: zdarzenia z Systemy, udzielanie się strachu i to, co ludzie mówią przez interkom.</summary>
public partial class EmocjeZalogi
{
    public readonly Dictionary<string, Emocje> Boty = new();
    /// <summary>Ludzie: klucz = numer gracza; tylko strach.</summary>
    public readonly Dictionary<long, Emocje> Gracze = new();
    /// <summary>Miejsce stanowiska albo chodzącego bota (układ modelu); ustawia Gra, null = nieznane.</summary>
    public Func<string, W3?>? Miejsce;
    public Func<long, W3?>? MiejsceGracza;
    /// <summary>Człowiek stoi albo siedzi tuż obok.</summary>
    public Func<string, bool>? KtosObok;
    /// <summary>Ilu ludzi jest rannych (co najmniej lekko), nieprzytomnych i zabitych.</summary>
    public Func<(int Ranni, int Nieprzytomni, int Zabici)>? StanLudzi;
    /// <summary>Rozkaz „Tylko meldunki”: bez rozmów o nastroju.</summary>
    public bool Cisza;
    public const double PrzerwaMowy = 14, PrzerwaOsoby = 45, PrzerwaUspokajania = 90;   // s

    readonly Random los;
    Misja? misja;
    double czas, mowaOd = -99, uspokojOd = -999, pogawedka;
    readonly Dictionary<string, double> mowilOd = new();
    readonly Dictionary<string, Nastroj> powiedziane = new();
    // poprzedni stan, do wykrywania zdarzeń
    int zestrzelone, bomby; bool pozar, wrogBlisko; StanAtaku atak; bool tonie; double kawa; (int R, int N, int Z) ludzie;
    readonly EtapWroga[] etapy = new EtapWroga[2];

    public EmocjeZalogi(int ziarno) { los = new Random(ziarno); }

    public Emocje Kto(string st)
    {
        if (!Boty.TryGetValue(st, out var e)) Boty[st] = e = new Emocje(los);
        return e;
    }

    void OdNowa(Systemy y)
    {
        misja = y.Misja; Boty.Clear(); Gracze.Clear(); dostal.Clear(); powiedziane.Clear(); mowilOd.Clear();
        czas = 0; mowaOd = -99; uspokojOd = -999; pogawedka = 240 + 240 * los.NextDouble();
        Pamietaj(y);
    }

    void Pamietaj(Systemy y)
    {
        zestrzelone = y.Zestrzelone; pozar = Pozar(y); atak = y.Misja.Atak; tonie = y.CelTonie > 0; kawa = y.KawaCzas; bomby = y.TrafieniaWOkret;
        ludzie = StanLudzi?.Invoke() ?? default; wrogBlisko = Wrog(y);
        for (int i = 0; i < 2; i++) etapy[i] = y.Wrogowie[i].Etap;
        y.Huki.Clear();
    }

    static bool Pozar(Systemy y) => y.PozarMiejsce >= 0 || y.PozarSilnika[0] > 0 || y.PozarSilnika[1] > 0 || y.PozarSkrzydla[0] > 0 || y.PozarSkrzydla[1] > 0;
    static bool Wrog(Systemy y) { foreach (var w in y.Wrogowie) if (w.Walczy) return true; return false; }
    static W3 MiejscePozaru(int i) => new(Systemy.PozycjePozaru[i][0], Systemy.PozycjePozaru[i][1], Systemy.PozycjePozaru[i][2]);

    /// <summary>Zagrożenie odczuwane w miejscu p, 0..1: kilka naraz się składa, ale nie przekracza 1.</summary>
    double Zagrozenie(W3? p, Samolot s, Systemy y)
    {
        double spokoj = 1;
        void Z(double ile) => spokoj *= 1 - Math.Clamp(ile, 0, 0.95);
        foreach (var w in y.Wrogowie) if (w.Walczy) Z(w.Etap == EtapWroga.Atak ? 0.24 : 0.12);
        if (y.OkretStrzela(s)) Z(0.3);
        if (y.PozarMiejsce >= 0) Z(0.35 + (p is W3 q ? 0.35 * Math.Exp(-(MiejscePozaru(y.PozarMiejsce) - q).Dl / 4) : 0));
        for (int i = 0; i < 2; i++)
        {
            if (y.PozarSilnika[i] > 0 || y.PozarSkrzydla[i] > 0) Z(0.4);
            if (!s.NaWodzie && !y.Dziala[i]) Z(0.25);
            if (s.Urwane[i] || s.StatecznikUrwany[i]) Z(0.9);
        }
        double woda = 0; foreach (var w in y.Woda) woda += w;
        if (s.NaWodzie) Z(Math.Min(0.6, woda * 0.12));
        if (y.Misja.Awaryjne && y.Misja.Etap != EtapMisji.Koniec) Z(0.2);
        if (!s.NaWodzie)
        {
            Z(0.3 * Math.Clamp((Pogoda.Turb - 1.5) / 3, 0, 1));
            if (s.Vy < -10) Z(0.45 * Math.Clamp((-s.Vy - 10) / 15, 0, 1));
        }
        Z(0.12 * ludzie.N + 0.06 * ludzie.R);
        return 1 - spokoj;
    }

    /// <summary>Krok hosta, przed Systemy.Krok; aktywne = stanowiska obsadzone przez boty.</summary>
    public void Krok(double dt, Samolot s, Systemy y, HashSet<string> aktywne, IEnumerable<long>? gracze = null)
    {
        if (misja != y.Misja) OdNowa(y);
        czas += dt;
        foreach (var st in aktywne) Kto(st);
        var ob = new List<string>(aktywne);
        if (gracze != null) foreach (var g in gracze) if (!Gracze.ContainsKey(g)) Gracze[g] = new Emocje();

        // ---- zdarzenia ----
        foreach (var h in y.Huki)
        {
            foreach (var st in ob) { var e = Boty[st]; e.Przestrasz(Huk(Miejsce?.Invoke(st), h)); e.Duch(-0.0015); }
            foreach (var (g, e) in Gracze) e.Przestrasz(Huk(MiejsceGracza?.Invoke(g), h));
        }
        y.Huki.Clear();
        void Wszyscy(double strach, double duch)
        {
            foreach (var st in ob) { var e = Boty[st]; if (strach > 0) e.Przestrasz(strach); else e.Strach = Math.Max(0, e.Strach + strach); e.Duch(duch); }
            foreach (var e in Gracze.Values) if (strach > 0) e.Przestrasz(strach); else e.Strach = Math.Max(0, e.Strach + strach);
        }
        for (int i = 0; i < 2; i++)
        {
            var w = y.Wrogowie[i];
            if (w.Etap == EtapWroga.Atak && etapy[i] != EtapWroga.Atak) Wszyscy(0.05, 0);
            if (w.Etap == EtapWroga.Ucieczka && etapy[i] is EtapWroga.Atak or EtapWroga.Odejscie or EtapWroga.Ustawienie) Wszyscy(-0.05, 0.04);
        }
        (int R, int N, int Z) l = StanLudzi?.Invoke() ?? default;
        if (l.Z > ludzie.Z) { Wszyscy(0.35, -0.22); Powiedz(ob, y, Okazja.Strata); }
        else if (l.N > ludzie.N) { Wszyscy(0.2, -0.08); Powiedz(ob, y, Okazja.Strata); }
        else if (l.R > ludzie.R) Wszyscy(0.1, -0.03);
        if (y.Zestrzelone > zestrzelone) { Wszyscy(-0.15, 0.15); Powiedz(ob, y, Okazja.Zestrzelony); }
        if (y.TrafieniaWOkret > bomby) Wszyscy(-0.03, 0.08);
        if (y.CelTonie > 0 && !tonie) { Wszyscy(-0.15, 0.2); Powiedz(ob, y, Okazja.Zatopiony); }
        if (y.Misja.Atak == StanAtaku.Chybiony && atak != StanAtaku.Chybiony) { Wszyscy(0, -0.08); Powiedz(ob, y, Okazja.Pudlo); }
        if (pozar && !Pozar(y)) { Wszyscy(-0.1, 0.06); Powiedz(ob, y, Okazja.Ulga); }
        if (y.KawaCzas > kawa) { Wszyscy(-0.05, 0.08); Powiedz(ob, y, Okazja.Kawa); }
        if (wrogBlisko && !y.WrogJest && y.CelTonie <= 0) { Powiedz(ob, y, Okazja.Ulga); wrogBlisko = false; }
        bool byl = wrogBlisko; Pamietaj(y); wrogBlisko |= byl && y.WrogJest;

        // ---- strach dąży do zagrożenia; trochę udziela się od reszty ----
        double sr = 0; foreach (var st in ob) sr += Boty[st].Strach; sr /= Math.Max(1, ob.Count);
        foreach (var st in ob)
        {
            var e = Boty[st];
            e.Cel = Math.Clamp((Zagrozenie(Miejsce?.Invoke(st), s, y) + 0.12 * sr) * e.Czuly * (1.35 - 0.7 * e.Odwaga) * (1.2 - 0.4 * e.Morale), 0, 1);
            e.Krok(dt, KtosObok?.Invoke(st) ?? false);
            // zastyga najwyżej na kilka sekund: nerwowy albo ktoś, komu duch siadł
            if (e.Strach > 0.65 && e.BezZastygania <= 0 && (e.Charakter == Charakter.Nerwowy || e.Morale < 0.3) && los.NextDouble() < 0.25 * dt)
            {
                e.Zastygl = 4 + 4 * los.NextDouble(); e.BezZastygania = 75;
                Powiedz(new() { st }, y, Okazja.Zastygl, true);
            }
        }
        foreach (var (g, e) in Gracze) { e.Cel = Zagrozenie(MiejsceGracza?.Invoke(g), s, y); e.Krok(dt, false); }
        Mowa(ob, y, s);
    }

    /// <summary>Huk trafienia: najmocniej straszy tego, obok kogo pocisk wpadł.</summary>
    static double Huk(W3? p, W3 h) => p is W3 q ? 0.006 + 0.10 * Math.Exp(-(q - h).Dl / 2.5) : 0.015;

    // ---------------- rozkazy ----------------
    /// <summary>„Uspokój załogę”: działa raz na 1,5 minuty, częściej prawie wcale. Zwraca odpowiedź załogi.</summary>
    public string Uspokoj(HashSet<string> aktywne)
    {
        if (aktywne.Count == 0) return "Załoga: nikt nie odpowiada.";
        double sila = czas - uspokojOd >= PrzerwaUspokajania ? 1 : 0.15; uspokojOd = czas;
        string kto = ""; double max = -1;
        foreach (var st in aktywne) { var e = Kto(st); if (e.Strach > max) { max = e.Strach; kto = st; } }
        foreach (var st in aktywne)
        {
            var e = Kto(st);
            e.Strach *= 1 - 0.45 * sila; e.Duch(0.06 * sila);
            if (sila == 1) e.Zastygl = 0;
        }
        return sila < 1 ? "Załoga: słyszeliśmy, trzymamy się."
            : max > 0.72 ? $"{Mowca(kto)}: dobra… dobra, już. Jestem z wami."
            : max > 0.4 ? $"{Mowca(kto)}: rozumiem. Robimy swoje."
            : "Załoga: u nas spokój, dziękujemy.";
    }

    /// <summary>„Jak się trzymacie?”: kto w jakim jest nastroju i jaki duch.</summary>
    public string Opis(HashSet<string> aktywne)
    {
        if (aktywne.Count == 0) return "Załoga: nikt nie odpowiada.";
        var l = new List<string>(); double m = 0; int spokojni = 0;
        foreach (var st in BotyZalogi.Stanowiska)
        {
            if (!aktywne.Contains(st)) continue;
            var e = Kto(st); m += e.Morale;
            if (e.Nastroj == Nastroj.Spokojny) spokojni++; else l.Add($"{Mowca(st).ToLowerInvariant()} {Emocje.Nazwy[(int)e.Nastroj]}");
        }
        m /= aktywne.Count;
        string duch = m > 0.75 ? "duch bojowy" : m > 0.5 ? "duch dobry" : m > 0.35 ? "duch słaby" : "ludzie mają dość";
        return $"Załoga: {(l.Count == 0 ? "wszyscy spokojni" : string.Join(", ", l) + (spokojni > 0 ? ", reszta spokojna" : ""))}; {duch}.";
    }

    /// <summary>Jak stanowisko przedstawia się w interkomie.</summary>
    public static string Mowca(string st) => st switch
    {
        "copilot" => "Drugi pilot", "engineer" => "Mechanik", "radio" => "Radio", "radar" => "Radar", "navigator" => "Nawigator", "bombardier" => "Bombardier",
        "waist_L" => "Burtowy lewy", "waist_P" => "Burtowy prawy", "turret_bow" => "Strzelec dziobowy", "turret_dorsal" => "Strzelec grzbietowy", _ => "Strzelec ogonowy",
    };
}
