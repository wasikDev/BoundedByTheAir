// Stany alarmowe dla ikon na ekranie (Gra/IkonyAlarmow.cs) i kontrolek przy wskaźnikach (Gra/KokpitKontrolki.cs). Bez Godota.
// To ułatwienie gry: AN 01-35ED-1 podaje u mechanika tylko lampki FUEL TRANSFER (28-33), POWER-ON (28-28) i niskiego poziomu
// paliwa (27-12); lampek temperatury, oleju ani ciśnienia paliwa nie wymienia. Progi poniżej = progi uszkodzeń w symulacji
// albo granice z instrukcji; „żółte” wyprzedzenie jest dobrane do gry.
using System;

namespace Mariner.Sim;

public enum Alarm
{
    PozarL, PozarP, PozarKadluba, Woda, Zaloga,
    GlowiceL, GlowiceP, OlejCisnL, OlejCisnP, OlejTempL, OlejTempP, PaliwoCisnL, PaliwoCisnP, LadowanieL, LadowanieP, ObrotyL, ObrotyP,
    PaliwoMalo, PompaL, PompaP, Prad, PradnicaL, PradnicaP, Oblodzenie, Predkosc, Podcisnienie,
    KmZaciety, KmPusty, RadioOdbior, RadarSlaby,
}

public enum PoziomAlarmu { Brak, Info, Uwaga, Alarm }

/// <summary>Wielkości, z których liczą się alarmy (gra bierze je z telemetrii, więc klienci widzą to samo co host).</summary>
public struct WejscieAlarmow
{
    public double[] Cht, OlejCisn, OlejTemp, PaliwoCisn, Mp, Obroty, Pozar, PradGen;   // po 2 (lewy, prawy)
    public bool[] Dziala, PompaSucha;
    public double Napiecie, PozarKadluba, Woda, Lod, Ias, Klapy, Podcisnienie, RadarJakosc;
    public bool PaliwoMalo, OdbiorBazy, KmZaciety, KmPusty, Ranny, Nieprzytomny;
}

public sealed class Alarmy
{
    public static readonly int Ile = Enum.GetValues<Alarm>().Length;
    readonly PoziomAlarmu[] stan = new PoziomAlarmu[Ile];
    readonly double[] od = new double[Ile], czeka = new double[Ile];
    const double Zwloka = 0.8;   // s: chwilowe przekroczenie nie mruga

    public PoziomAlarmu this[Alarm a] => stan[(int)a];
    /// <summary>Od ilu sekund trwa obecny poziom.</summary>
    public double Trwa(Alarm a) => od[(int)a];

    public void Krok(in WejscieAlarmow w, double dt)
    {
        for (int i = 0; i < 2; i++)
        {
            Alarm S(Alarm lewy) => lewy + i;
            bool pr = w.Dziala[i];
            double obr = w.Obroty[i];
            Ustaw(S(Alarm.PozarL), w.Pozar[i] > 0.05 ? PoziomAlarmu.Alarm : PoziomAlarmu.Brak, dt, 0);
            Prog(S(Alarm.GlowiceL), pr, w.Cht[i], 250, 260, 4, dt);          // > 260 °C zużywa silnik (SystemyMechanik.cs)
            Prog(S(Alarm.OlejTempL), pr, w.OlejTemp[i], 95, 110, 3, dt);     // instrukcja: praca 60–85 °C
            Prog(S(Alarm.OlejCisnL), pr && obr > 1000, -w.OlejCisn[i], -45, -25, 3, dt);   // < 25 psi zaciera silnik (Systemy.cs)
            Prog(S(Alarm.PaliwoCisnL), pr, -w.PaliwoCisn[i], -13, -10, 0.5, dt);   // norma 17 psi, poniżej 12 silnik się dławi
            Prog(S(Alarm.LadowanieL), pr, w.Mp[i], 54, 56, 0.5, dt);         // start 52,5 inHg, detonacja od 56
            Prog(S(Alarm.ObrotyL), pr, obr, 2880, 2950, 30, dt);             // start 2800, komunikat o regulatorze od 2950
            Ustaw(S(Alarm.PompaL), w.PompaSucha[i] ? PoziomAlarmu.Uwaga : PoziomAlarmu.Brak, dt);
            Ustaw(S(Alarm.PradnicaL), pr && obr > 1400 && w.PradGen[i] < 1 && w.PradGen[1 - i] > 20 ? PoziomAlarmu.Uwaga : PoziomAlarmu.Brak, dt, 5);
        }
        bool leci = w.Dziala[0] || w.Dziala[1], szybko = w.Obroty[0] > 1400 && w.Dziala[0] || w.Obroty[1] > 1400 && w.Dziala[1];
        Ustaw(Alarm.PozarKadluba, w.PozarKadluba > 0.05 ? PoziomAlarmu.Alarm : PoziomAlarmu.Brak, dt, 0);
        Prog(Alarm.Woda, true, w.Woda, 0.05, 0.6, 0.02, dt);
        Ustaw(Alarm.Zaloga, w.Nieprzytomny ? PoziomAlarmu.Alarm : w.Ranny ? PoziomAlarmu.Uwaga : PoziomAlarmu.Brak, dt, 0);
        Ustaw(Alarm.PaliwoMalo, w.PaliwoMalo ? PoziomAlarmu.Uwaga : PoziomAlarmu.Brak, dt);
        // na zimnym samolocie brak prądu to stan normalny, więc alarm dopiero przy pracującym silniku
        Ustaw(Alarm.Prad, leci && w.Napiecie < 18 ? PoziomAlarmu.Alarm : szybko && w.Napiecie < 26 ? PoziomAlarmu.Uwaga : PoziomAlarmu.Brak, dt, 5);
        Prog(Alarm.Oblodzenie, true, w.Lod, 0.1, 0.4, 0.03, dt);
        double nadKlapy = w.Klapy > 0.05 ? w.Ias - 108 : -999;   // klapy ≤ 108 kt, Vne 210 kt
        Prog(Alarm.Predkosc, true, Math.Max(nadKlapy, w.Ias - 210), -5, 0, 2, dt);
        Ustaw(Alarm.Podcisnienie, szybko && w.Podcisnienie < 3.5 ? PoziomAlarmu.Uwaga : PoziomAlarmu.Brak, dt, 5);
        Ustaw(Alarm.KmZaciety, w.KmZaciety ? PoziomAlarmu.Alarm : PoziomAlarmu.Brak, dt, 0);
        Ustaw(Alarm.KmPusty, w.KmPusty ? PoziomAlarmu.Uwaga : PoziomAlarmu.Brak, dt, 0);
        Ustaw(Alarm.RadioOdbior, w.OdbiorBazy ? PoziomAlarmu.Info : PoziomAlarmu.Brak, dt, 0);
        Ustaw(Alarm.RadarSlaby, w.RadarJakosc is > 0 and < 0.9 ? PoziomAlarmu.Uwaga : PoziomAlarmu.Brak, dt);
    }

    /// <summary>Próg z histerezą: raz zapalony alarm gaśnie dopiero o „hist” niżej, żeby nie migał na granicy.</summary>
    void Prog(Alarm a, bool czynny, double v, double uwaga, double alarm, double hist, double dt)
    {
        var s = stan[(int)a];
        double hu = s >= PoziomAlarmu.Uwaga ? hist : 0, ha = s == PoziomAlarmu.Alarm ? hist : 0;
        Ustaw(a, !czynny ? PoziomAlarmu.Brak : v > alarm - ha ? PoziomAlarmu.Alarm : v > uwaga - hu ? PoziomAlarmu.Uwaga : PoziomAlarmu.Brak, dt);
    }

    void Ustaw(Alarm a, PoziomAlarmu p, double dt, double zwloka = Zwloka)
    {
        int i = (int)a;
        if (p == stan[i]) { od[i] += dt; czeka[i] = 0; return; }
        czeka[i] += dt;
        if (czeka[i] < zwloka) { od[i] += dt; return; }
        stan[i] = p; od[i] = 0; czeka[i] = 0;
    }

    static readonly string[] Mechanik = { "engineer" }, Piloci = { "pilot", "copilot" }, PilociMech = { "engineer", "pilot", "copilot" }, Wszyscy = Array.Empty<string>();
    static readonly string[] Strzelcy = { "waist_L", "waist_P", "turret_bow", "turret_dorsal", "turret_tail" };

    /// <summary>Stanowiska, których alarm dotyczy (pusta = cała załoga).</summary>
    public static string[] Stanowiska(Alarm a) => a switch
    {
        Alarm.PozarL or Alarm.PozarP or Alarm.PozarKadluba or Alarm.Woda or Alarm.Zaloga => Wszyscy,
        Alarm.LadowanieL or Alarm.LadowanieP or Alarm.ObrotyL or Alarm.ObrotyP or Alarm.Oblodzenie => PilociMech,
        Alarm.Predkosc or Alarm.Podcisnienie => Piloci,
        Alarm.KmZaciety or Alarm.KmPusty => Strzelcy,
        Alarm.RadioOdbior => new[] { "radio" },
        Alarm.RadarSlaby => new[] { "radar" },
        _ => Mechanik,
    };

    public static bool Moj(Alarm a, string stanowisko) => Stanowiska(a) is var s && (s.Length == 0 || Array.IndexOf(s, stanowisko) >= 0);

    public static string Podpis(Alarm a) => a switch
    {
        Alarm.PozarL => "POŻAR L", Alarm.PozarP => "POŻAR P", Alarm.PozarKadluba => "POŻAR", Alarm.Woda => "WODA", Alarm.Zaloga => "RANNY",
        Alarm.GlowiceL => "GŁOWICE L", Alarm.GlowiceP => "GŁOWICE P", Alarm.OlejCisnL => "CIŚN. OLEJU L", Alarm.OlejCisnP => "CIŚN. OLEJU P",
        Alarm.OlejTempL => "TEMP. OLEJU L", Alarm.OlejTempP => "TEMP. OLEJU P", Alarm.PaliwoCisnL => "CIŚN. PALIWA L", Alarm.PaliwoCisnP => "CIŚN. PALIWA P",
        Alarm.LadowanieL => "ŁADOWANIE L", Alarm.LadowanieP => "ŁADOWANIE P", Alarm.ObrotyL => "OBROTY L", Alarm.ObrotyP => "OBROTY P",
        Alarm.PaliwoMalo => "MAŁO PALIWA", Alarm.PompaL => "POMPA L", Alarm.PompaP => "POMPA P", Alarm.Prad => "PRĄD",
        Alarm.PradnicaL => "PRĄDNICA L", Alarm.PradnicaP => "PRĄDNICA P", Alarm.Oblodzenie => "LÓD", Alarm.Predkosc => "PRĘDKOŚĆ",
        Alarm.Podcisnienie => "PODCIŚNIENIE", Alarm.KmZaciety => "ZACIĘCIE", Alarm.KmPusty => "AMUNICJA", Alarm.RadioOdbior => "BAZA NADAJE",
        Alarm.RadarSlaby => "RADAR", _ => "",
    };
}
