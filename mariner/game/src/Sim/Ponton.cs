// Pontony ratunkowe (nadmuchiwana tratwa na 6–8 osób, w PBM-3D dwie w kadłubie): rzut przez prawy luk burtowy, lina do kadłuba,
// odczepienie, zebranie z powrotem. Tratwa dryfuje z wiatrem (powierzchnia nawiewu ok. 3,5 % prędkości wiatru) i faluje z morzem.
// Instrukcja PBM-3D (AN 01-35EE-1, wyposażenie ratunkowe): trzy tratwy leżą w przedziale agregatu za skrzydłem, więc idą przez prawy
// właz burtowy obok. W grze dwie, związane burtami, żeby zmieściła się cała załoga (11). Wsiadanie: Gra/GraTratwa.cs.
// Liczby są założeniem gry (C): długość liny 12 m, dryf 3,5 %, zasięg zebrania 15 m, wymiary i miejsca w tratwie, tempo wiosłowania.
using System;

namespace Mariner.Sim;

public enum StanPontonu { Schowany = 0, Przy = 1, Dryfuje = 2, Zgubiony = 3 }

public class Ponton
{
    public StanPontonu Stan = StanPontonu.Schowany;
    public double X, Z, Kurs;                     // świat [m], kurs tratwy [rad]
    public const double Lina = 12, ZasiegZebrania = 15, Dryf = 0.035;
    public static readonly W3 Luk = new(1.12, 2.18, 13.95);   // prawy właz burtowy (WLAZ_H03_P)
    public int ZalogaNaPontonie;                   // ilu ludzi (z botami) po opuszczeniu samolotu; 0 = samolot nieopuszczony
    public int Ludzie;                             // gracze i boty, którzy siedzą w tratwie (ustala host)

    // tratwa siedmioosobowa: burta z rury Ø 38 cm, dwie obok siebie; miejsca na burtach, ostatnie na rufie
    public const double Dlugosc = 3.6, Szerokosc = 1.75, Rura = 0.38, Siedzenie = 0.40;   // m; siedzenie = biodra nad wodą
    public const double OdstepTratw = 1.80;        // m między osiami związanych tratw
    public const int WJednej = 7, Miejsc = 2 * WJednej, Zaloga = 11;
    const double Wioslowanie = 0.45, Bezpiecznie = 40;   // m/s i m: po opuszczeniu odchodzą od tonącego kadłuba
    const double ObokKadluba = 2.6;                // m od osi kadłuba do osi najbliższej tratwy

    /// <summary>Miejsce nr i w układzie tratw (x w prawo, z do tyłu, środek pierwszej w zerze): biodra i kierunek ciała (yaw, 0 = do przodu).</summary>
    public static (W3 Biodra, double Yaw) Miejsce(int i)
    {
        i = Math.Clamp(i, 0, Miejsc - 1);
        int n = i % WJednej; double x0 = i / WJednej * OdstepTratw, bok = Szerokosc / 2 - Rura / 2;
        if (n == WJednej - 1) return (new W3(x0, Siedzenie, Dlugosc / 2 - Rura / 2), 0);
        double zn = n % 2 == 0 ? -1 : 1;           // lewa i prawa burta na zmianę, nogi do środka
        return (new W3(x0 + zn * bok, Siedzenie, -0.95 + 0.72 * (n / 2) + (zn > 0 ? 0.30 : 0)), zn > 0 ? Math.PI / 2 : -Math.PI / 2);
    }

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
                X = l.X + 3 * Math.Cos(kurs); Z = l.Z + 3 * Math.Sin(kurs); Kurs = kurs; Stan = StanPontonu.Przy;
                return "Ponton nadmuchany i rzucony prawą burtą (lina 12 m). Odczepić: klawisz 6 (Delete); zebrać: 5 (End).";
            case StanPontonu.Przy or StanPontonu.Dryfuje when Ludzie > 0 || ZalogaNaPontonie > 0:
                return "W tratwie są ludzie, nie można jej zwinąć.";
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
    public string Opusc(Samolot s, int zaloga, bool zawsze = false)
    {
        if (Stan is not (StanPontonu.Przy or StanPontonu.Dryfuje)) return "Brak pontonu — najpierw rzucić (5 lub End).";
        if (!zawsze && Odleglosc(s) > ZasiegZebrania) return "Ponton za daleko od samolotu.";
        if (ZalogaNaPontonie > 0) return "Załoga jest już w pontonie.";
        ZalogaNaPontonie = Math.Max(1, zaloga); Stan = StanPontonu.Dryfuje;
        return $"Załoga ({ZalogaNaPontonie}) opuściła samolot i wsiadła do pontonu; lina odcięta.";
    }

    public void Reset() { Stan = StanPontonu.Schowany; ZalogaNaPontonie = Ludzie = 0; }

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
        if (ZalogaNaPontonie > 0)
        {   // wiosłują od samolotu, zanim pójdzie na dno; póki pływa, trzymają się w pobliżu (łatwiej ich znaleźć)
            double ox = X - s.Poz.X, oz = Z - s.Poz.Z, o = Math.Sqrt(ox * ox + oz * oz);
            if (o < Bezpiecznie && o > 0.1) { X += ox / o * Wioslowanie * dt; Z += oz / o * Wioslowanie * dt; }
            else if (o is > Bezpiecznie + 15 and < 400 && !s.Tonie) { X -= ox / o * Wioslowanie * dt; Z -= oz / o * Wioslowanie * dt; }
        }
        ObokBurty(s);
        Kurs += 0.02 * Math.Sin(s.Czas * 0.31) * dt;
        if (Stan != StanPontonu.Przy) return null;
        if (s.V.Dl > 8 * Jedn.Kt || !s.NaWodzie && s.Poz.Y > 8)
        {
            if (Ludzie > 0) { Stan = StanPontonu.Dryfuje; return "Lina pontonu zerwana — ludzie w pontonie zostali na wodzie!"; }
            Stan = StanPontonu.Zgubiony; ZalogaNaPontonie = 0; return "Lina pontonu zerwana — ponton stracony (ruszyliście z pontonem na holu).";
        }
        var l = LukSwiat(s);
        double dx = X - l.X, dz = Z - l.Z, d = Math.Sqrt(dx * dx + dz * dz);
        if (d > Lina) { X = l.X + dx / d * Lina; Z = l.Z + dz / d * Lina; ObokBurty(s); }   // lina napięta: ponton na końcu
        return null;
    }

    /// <summary>Tratwa nie wchodzi w kadłub: odbija się od burty, przy której jest.</summary>
    void ObokBurty(Samolot s)
    {
        if (s.Poz.Y < -4) return;   // kadłub już pod wodą
        s.Q.Katy(out double k, out _, out _); double c = Math.Cos(k), si = Math.Sin(k), dx = X - s.Poz.X, dz = Z - s.Poz.Z;
        double bok = dx * c + dz * si, tyl = -dx * si + dz * c, ost = bok + OdstepTratw;   // druga tratwa jest po prawej stronie pierwszej
        if (tyl + s.SrodekMasyModelu.Z < -Dlugosc / 2 || tyl + s.SrodekMasyModelu.Z > s.Geo.Kadlub.Dlugosc + Dlugosc / 2) return;
        double brak = bok >= -OdstepTratw / 2 ? Math.Max(0, ObokKadluba - bok) : Math.Min(0, -ObokKadluba - ost);
        X += c * brak; Z += si * brak;
    }
}
