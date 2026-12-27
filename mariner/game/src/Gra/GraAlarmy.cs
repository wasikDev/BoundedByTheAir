// Alarmy z telemetrii: ikony w rogu i kontrolki przy wskaźnikach. Liczy je każdy gracz u siebie, z tych samych danych co przyrządy.
using System;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    const int MaksKomunikatow = 12;   // pamięć komunikatów; ile z nich widać, decyduje PanelMeldunkow
    readonly Alarmy alarmy = new();
    string mojeStanowisko = "";       // klucz fotela; po wstaniu zostaje ostatni (mechanik idący do naprawy dalej jest mechanikiem)
    string[] alarmyTest = Array.Empty<string>(), meldunkiTest = Array.Empty<string>();

    void AlarmyKrok(float[] t, double dt)
    {
        int f = MojFotel();
        if (f >= 0 && f < KluczeFoteli.Count) mojeStanowisko = KluczeFoteli[f];
        if (meldunkiTest.Length > 0 && czasGry > Math.Max(1, czekaj - 1)) { foreach (var m in meldunkiTest) siec.WyslijMeldunek(m); meldunkiTest = Array.Empty<string>(); }
        if (t.Length < Tel.Ile) { hud.PokazAlarmy(null, "", false); return; }
        double[] D(int i) => new double[] { t[i], t[i + 1] };
        int lm = (int)t[Tel.LampkiMech];
        double woda = 0; for (int i = 0; i < 5; i++) woda += t[Tel.Woda0 + i];
        bool ranny = false, nieprz = false;
        foreach (var g in siec.Gracze.Values) { ranny |= g.Zdr.Krwawiacy; nieprz |= !g.Sprawny && !g.Zdr.Zabity; }
        var w = new WejscieAlarmow
        {
            Cht = D(Tel.Cht0), OlejCisn = D(Tel.CisnOl0), OlejTemp = D(Tel.TempOl0), PaliwoCisn = D(Tel.CisnPal0), Mp = D(Tel.Mp0), Obroty = D(Tel.Obr0),
            Pozar = new double[] { Math.Max(t[Tel.PozarL], t[Tel.PozarSkL]), Math.Max(t[Tel.PozarP], t[Tel.PozarSkP]) },   // silnik albo zbiornik tego skrzydła
            PradGen = D(Tel.PradGen0), Dziala = new[] { t[Tel.Dziala0] > 0.5f, t[Tel.Dziala1] > 0.5f },
            PompaSucha = new[] { (lm & 2) != 0, (lm & 4) != 0 }, PaliwoMalo = (lm & 8) != 0 && !sys.K.Wl(Kabina.I("FE_TEST_PAL")),
            Napiecie = t[Tel.Napiecie], PozarKadluba = t[Tel.PozarKad], Woda = woda, Lod = Math.Max(t[Tel.Lod], t[Tel.LodSmig]), Ias = t[Tel.Ias], Klapy = t[Tel.KlapyKat],
            Podcisnienie = t[Tel.Podcisnienie], RadarJakosc = t[Tel.RadarJakosc], OdbiorBazy = t[Tel.RadioOdpT] >= 0, Ranny = ranny, Nieprzytomny = nieprz,
        };
        foreach (var (_, s) in strz.St)
            if (s.Moja && !s.Bot) { w.KmZaciety = s.Km.Stan == StanKm.Zaciety; w.KmPusty = s.Km.Stan == StanKm.Pusty || s.Km.Amunicja == 0; }
        foreach (var a in alarmyTest) if (Enum.TryParse<Alarm>(a, out var al)) Wymus(ref w, al);
        alarmy.Krok(w, dt);
        hud.PokazAlarmy(alarmy, mojeStanowisko, Pogoda.Ciemno(t[Tel.Zegar]));
        kokpit.PokazKontrolki(Ustawienia.D.Kontrolki && !hud.Czysty ? alarmy : null, t[Tel.Napiecie] > 18, czasGry);
    }

    static void Wymus(ref WejscieAlarmow w, Alarm a)
    {
        int i = a.ToString().EndsWith("P") ? 1 : 0;
        switch (a)
        {
            case Alarm.GlowiceL or Alarm.GlowiceP: w.Cht[i] = 275; break;
            case Alarm.OlejTempL or Alarm.OlejTempP: w.OlejTemp[i] = 100; break;
            case Alarm.OlejCisnL or Alarm.OlejCisnP: w.OlejCisn[i] = 20; break;
            case Alarm.PaliwoCisnL or Alarm.PaliwoCisnP: w.PaliwoCisn[i] = 8; break;
            case Alarm.LadowanieL or Alarm.LadowanieP: w.Mp[i] = 57; break;
            case Alarm.ObrotyL or Alarm.ObrotyP: w.Obroty[i] = 2900; break;
            case Alarm.PompaL or Alarm.PompaP: w.PompaSucha[i] = true; break;
            case Alarm.PradnicaL or Alarm.PradnicaP: w.PradGen[i] = 0; w.PradGen[1 - i] = 90; break;
            case Alarm.PozarL or Alarm.PozarP: w.Pozar[i] = 1; break;
            case Alarm.PozarKadluba: w.PozarKadluba = 1; break;
            case Alarm.Woda: w.Woda = 0.3; break;
            case Alarm.Zaloga: w.Ranny = true; break;
            case Alarm.PaliwoMalo: w.PaliwoMalo = true; break;
            case Alarm.Prad: w.Napiecie = 25; break;
            case Alarm.Oblodzenie: w.Lod = 0.3; break;
            case Alarm.Predkosc: w.Ias = 215; break;
            case Alarm.Podcisnienie: w.Podcisnienie = 0; break;
            case Alarm.KmZaciety: w.KmZaciety = true; break;
            case Alarm.KmPusty: w.KmPusty = true; break;
            case Alarm.RadioOdbior: w.OdbiorBazy = true; break;
            case Alarm.RadarSlaby: w.RadarJakosc = 0.5; break;
        }
    }
}
