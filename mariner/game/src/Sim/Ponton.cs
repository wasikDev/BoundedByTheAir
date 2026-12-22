// Pontony ratunkowe (nadmuchiwana tratwa na 6–8 osób, w PBM-3D dwie w kadłubie): rzut przez prawy luk burtowy, lina do kadłuba,
// odczepienie, zebranie z powrotem. Tratwa dryfuje z wiatrem (powierzchnia nawiewu ok. 3,5 % prędkości wiatru) i faluje z morzem.
// Liczby są założeniem gry (C): położenie luku, długość liny 12 m, dryf 3,5 %, zasięg zebrania 15 m.
using System;

namespace Mariner.Sim;

public enum StanPontonu { Schowany = 0, Przy = 1, Dryfuje = 2, Zgubiony = 3 }

public class Ponton
{
    public StanPontonu Stan = StanPontonu.Schowany;
    public double X, Z, Kurs;                     // świat [m], kurs tratwy [rad]
    public const double Lina = 12, ZasiegZebrania = 15, Dryf = 0.035;
    public static readonly W3 Luk = new(1.3, 2.4, 6.0);   // prawa burta za skrzydłem (model; przypuszczalne)
    public int ZalogaNaPontonie;                   // wypełnia lądowanie awaryjne (opuszczenie samolotu)

    W3 LukSwiat(Samolot s) => s.Poz + s.Q.Obroc(Luk - s.SrodekMasyModelu);

    /// <summary>Rzut / zebranie (klawisz). Zwraca komunikat dla załogi.</summary>
    public string Przelacz(Samolot s)
    {
        switch (Stan)
        {
            case StanPontonu.Schowany:
                if (!s.NaWodzie) return "Pontonu nie rzucimy poza wodą.";
                if (s.V.Dl > 6 * Jedn.Kt) return "Za duża prędkość na rzut pontonu (poniżej 6 kt).";
                var l = LukSwiat(s);
                s.Q.Katy(out double kurs, out _, out _);
                X = l.X + 4 * Math.Cos(kurs); Z = l.Z + 4 * Math.Sin(kurs); Kurs = kurs; Stan = StanPontonu.Przy;
                return "Ponton nadmuchany i rzucony prawą burtą (lina 12 m). Odczepić: klawisz 6 (Delete); zebrać: 5 (End).";
            case StanPontonu.Przy:
                Stan = StanPontonu.Schowany; ZalogaNaPontonie = 0;
                return "Ponton wciągnięty i spuszczony z powietrza.";
            case StanPontonu.Dryfuje:
                if (Odleglosc(s) > ZasiegZebrania) return "Ponton dryfuje poza zasięgiem (15 m) — podejść bliżej.";
                Stan = StanPontonu.Schowany; ZalogaNaPontonie = 0;
                return "Ponton zebrany z wody.";
            default: return "Ponton stracony.";
        }
    }

    /// <summary>Opuszczenie samolotu: cała załoga przechodzi do pontonu (musi być przy burcie, w zasięgu 15 m); lina odcięta, żeby tonący kadłub nie ściągnął tratwy.</summary>
    public string Opusc(Samolot s, int zaloga)
    {
        if (Stan is not (StanPontonu.Przy or StanPontonu.Dryfuje)) return "Brak pontonu — najpierw rzucić (5 lub End).";
        if (Odleglosc(s) > ZasiegZebrania) return "Ponton za daleko od samolotu.";
        ZalogaNaPontonie = Math.Max(1, zaloga); Stan = StanPontonu.Dryfuje;
        return $"Załoga ({ZalogaNaPontonie}) opuściła samolot i wsiadła do pontonu; lina odcięta.";
    }

    public void Reset() { Stan = StanPontonu.Schowany; ZalogaNaPontonie = 0; }

    public string Odczep()
    {
        if (Stan != StanPontonu.Przy) return Stan == StanPontonu.Dryfuje ? "Ponton już jest odczepiony." : "Brak pontonu przy samolocie.";
        Stan = StanPontonu.Dryfuje;
        return "Lina odcięta — ponton dryfuje z wiatrem.";
    }

    public double Odleglosc(Samolot s) { var l = LukSwiat(s); return Math.Sqrt((X - l.X) * (X - l.X) + (Z - l.Z) * (Z - l.Z)); }

    /// <summary>Krok. Zwraca meldunek (np. zerwanie liny przy ruszeniu) albo null.</summary>
    public string? Krok(double dt, Samolot s)
    {
        if (Stan is StanPontonu.Schowany or StanPontonu.Zgubiony) return null;
        var w = s.Wiatr.Wektor(1, s.Czas, new W3(X, 0, Z));   // wektor ruchu powietrza
        X += w.X * Dryf * dt; Z += w.Z * Dryf * dt;
        Kurs += 0.02 * Math.Sin(s.Czas * 0.31) * dt;
        if (Stan != StanPontonu.Przy) return null;
        if (s.V.Dl > 8 * Jedn.Kt || !s.NaWodzie && s.Poz.Y > 8)
        { Stan = StanPontonu.Zgubiony; ZalogaNaPontonie = 0; return "Lina pontonu zerwana — ponton stracony (ruszyliście z pontonem na holu)."; }
        var l = LukSwiat(s);
        double dx = X - l.X, dz = Z - l.Z, d = Math.Sqrt(dx * dx + dz * dz);
        if (d > Lina) { X = l.X + dx / d * Lina; Z = l.Z + dz / d * Lina; }   // lina napięta: ponton na końcu
        return null;
    }
}
