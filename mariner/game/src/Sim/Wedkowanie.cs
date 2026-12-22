// Łowienie ryb linką ręczną (od 2026-12-22). Sprzęt: zestaw wędkarski z tratwy ratunkowej — bawełniana linka nawinięta na
// drewnianą listewkę, haczyki, przynęty z piór i suszona przynęta (Australian National Maritime Museum, obiekt 192968).
// Gatunki: ryby rafowe Wysp Marshalla z listy podejrzanych o ciguaterę (Hawaii Sea Grant / PCN); masy, szanse branek,
// siła i wytrzymałość linki to założenia gry (C). Bez Godota (testy: testy/WedkowanieTest.cs).
using System;

namespace Mariner.Sim;

/// <summary>Gatunek: Waga = względna częstość branek w dzień / w nocy; Trujaca = znana z ciguatery, załoga jej nie je.</summary>
public record Ryba(string Nazwa, string Lacina, double MinKg, double MaxKg, double Dzien, double Noc, bool Trujaca);

public class Wedkowanie
{
    public static readonly Ryba[] Ryby =
    {
        new("lucjan czerwony", "Lutjanus bohar", 0.8, 9, 1.0, 1.0, true),
        new("lucjan garbaty", "Lutjanus gibbus", 0.4, 2, 1.0, 1.4, false),
        new("karanks błękitnopłetwy", "Caranx melampygus", 0.8, 7, 1.3, 0.6, false),
        new("granik pawi", "Cephalopholis argus", 0.4, 3, 1.2, 0.4, true),
        new("letrinus długopyski", "Lethrinus olivaceus", 1, 8, 0.8, 0.8, false),
        new("letrinus wielkooki", "Monotaxis grandoculis", 0.4, 3, 0.4, 1.6, false),
        new("barakuda wielka", "Sphyraena barracuda", 2, 15, 0.4, 0.3, true),
    };

    public enum Etap { Brak, Gotowa, Leci, Czeka, Branie, Hol }
    public enum Zdarzenie { Nic, Zarzut, Plusk, Branie, Zaciecie, Uciekla, Zerwana, Spadla, Zlowiona }

    public const double LinkaMax = 35;                    // m
    public const double RzutMin = 4, RzutMax = 16;        // m
    public const double OknoBrania = 1.6;                 // s na zacięcie
    public const double Pekniecie = 0.4, Luz = 3.0;       // s przeciążenia do zerwania, s luzu do spadnięcia ryby

    public Etap E = Etap.Brak;
    public W3 Haczyk;            // świat; w wodzie = gdzie linka wchodzi w wodę
    public double Napiecie;      // 0…1, powyżej 1 pęka
    public double Zamach;        // 0…1
    public double Szarpniecie;   // 0…1, drganie linki przy braniu i holu (obraz)
    public bool RybaIdzie;       // ryba odjeżdża — popuść
    public Ryba? Ryba; public double Kg;
    public double Odleglosc;     // m od ręki w poziomie
    public int Zlowione;

    readonly Random los; double t, okno, przeciaz, luz, zmiana, sily, nekanie; bool poprz; W3 vRzutu;
    public Wedkowanie(Random los) { this.los = los; }

    public bool WWodzie => E is Etap.Czeka or Etap.Branie or Etap.Hol;

    /// <summary>R: wyjmij linkę / zwiń z wody / schowaj.</summary>
    public void Przelacz() { E = E switch { Etap.Brak => Etap.Gotowa, Etap.Gotowa => Etap.Brak, _ => Etap.Gotowa }; Czysc(); }
    public void Schowaj() { E = Etap.Brak; Czysc(); }
    void Czysc() { Zamach = Napiecie = Szarpniecie = 0; Ryba = null; RybaIdzie = false; t = przeciaz = luz = nekanie = 0; }

    /// <summary>Średni czas do brania (s): najlepiej o świcie i zmierzchu.</summary>
    public static double SredniCzas(double godz) => godz is >= 5.5 and < 7.5 or >= 17.5 and < 19.5 ? 18 : Noc(godz) ? 28 : 35;
    static bool Noc(double godz) => godz is < 6 or >= 18.5;

    void Losuj(double godz)
    {
        bool noc = Noc(godz); double s = 0;
        foreach (var r in Ryby) s += noc ? r.Noc : r.Dzien;
        double u = los.NextDouble() * s; Ryba = Ryby[^1];
        foreach (var r in Ryby) { u -= noc ? r.Noc : r.Dzien; if (u <= 0) { Ryba = r; break; } }
        Kg = Ryba.MinKg + (Ryba.MaxKg - Ryba.MinKg) * Math.Pow(los.NextDouble(), 2.5);   // dużych sztuk mało
    }

    public static double Sila(double kg) => Math.Min(1, 0.3 * Math.Pow(kg, 0.4));

    /// <summary>Krok: reka = dłoń w świecie, kier = poziomy kierunek patrzenia, ciagnie = trzymany LPM.</summary>
    public Zdarzenie Krok(double dt, W3 reka, W3 kier, bool ciagnie, double godz, Func<double, double, double> woda)
    {
        bool klik = ciagnie && !poprz, pusc = !ciagnie && poprz; poprz = ciagnie;
        Szarpniecie *= Math.Exp(-dt / 0.15);
        double dx = Haczyk.X - reka.X, dz = Haczyk.Z - reka.Z; Odleglosc = Math.Sqrt(dx * dx + dz * dz);
        t += dt;
        switch (E)
        {
            case Etap.Gotowa:
                Haczyk = reka + new W3(0, -0.5, 0);
                if (ciagnie) Zamach = Math.Min(1, Zamach + dt / 1.2);
                else if (pusc && Zamach > 0.05)
                {   // rzut pod 40°, tak żeby spadł w odległości d przy ręce ~h nad wodą
                    double d = RzutMin + (RzutMax - RzutMin) * Zamach, h = Math.Max(0, reka.Y - woda(reka.X, reka.Z)), a = 40 * Jedn.Deg;
                    double v = Math.Sqrt(Jedn.G * d * d / (2 * Math.Cos(a) * Math.Cos(a) * (d * Math.Tan(a) + h)));
                    vRzutu = kier * (v * Math.Cos(a)) + new W3(0, v * Math.Sin(a), 0); Haczyk = reka;
                    E = Etap.Leci; t = 0; Zamach = 0; return Zdarzenie.Zarzut;
                }
                else Zamach = 0;
                break;
            case Etap.Leci:
                vRzutu += new W3(0, -Jedn.G * dt, 0); Haczyk += vRzutu * dt;
                double eta = woda(Haczyk.X, Haczyk.Z);
                if (Haczyk.Y <= eta) { Haczyk = new W3(Haczyk.X, eta, Haczyk.Z); E = Etap.Czeka; t = 0; nekanie = 0; return Zdarzenie.Plusk; }
                if (t > 6) { E = Etap.Gotowa; Czysc(); }
                break;
            case Etap.Czeka:
                Haczyk = new W3(Haczyk.X, woda(Haczyk.X, Haczyk.Z), Haczyk.Z);
                if (Odleglosc > LinkaMax) { E = Etap.Gotowa; Czysc(); break; }   // samolot odpłynął na linie
                Napiecie = ciagnie ? 0.12 : 0.04;
                if (klik) { nekanie = 6; Szarpniecie = 0.3; }                    // podciągnięcie przynęty wabi
                nekanie -= dt;
                if (t > 6 && los.NextDouble() < dt / (SredniCzas(godz) * (nekanie > 0 ? 0.6 : 1)))
                { Losuj(godz); E = Etap.Branie; okno = OknoBrania; zmiana = 0; return Zdarzenie.Branie; }
                break;
            case Etap.Branie:
                Haczyk = new W3(Haczyk.X, woda(Haczyk.X, Haczyk.Z), Haczyk.Z);
                okno -= dt; zmiana -= dt;
                if (zmiana <= 0) { Szarpniecie = 1; zmiana = 0.25 + 0.3 * los.NextDouble(); }
                Napiecie = 0.1 + 0.3 * Szarpniecie;
                if (klik) { E = Etap.Hol; t = 0; sily = 1; przeciaz = luz = 0; zmiana = 0.8; RybaIdzie = false; Napiecie = 0.4; return Zdarzenie.Zaciecie; }
                if (okno <= 0) { E = Etap.Czeka; Czysc(); return Zdarzenie.Uciekla; }
                break;
            case Etap.Hol:
                double s = Sila(Kg) * (0.35 + 0.65 * sily);
                zmiana -= dt;
                if (zmiana <= 0) { RybaIdzie = !RybaIdzie; zmiana = RybaIdzie ? 0.8 + 2.0 * los.NextDouble() * (0.4 + sily) : 1.5 + 2.0 * los.NextDouble(); }
                sily = Math.Max(0, sily - dt / (12 + 5 * Kg) * (ciagnie || RybaIdzie ? 1.3 : 0.5));
                double cel = ciagnie ? 0.45 + s * (RybaIdzie ? 1.35 : 0.35) : RybaIdzie ? 0.1 + 0.4 * s : 0.02;
                Napiecie += (cel - Napiecie) * Math.Min(1, dt / 0.35);
                if (RybaIdzie) Szarpniecie = Math.Max(Szarpniecie, 0.4);
                double vd = (ciagnie ? -1.0 * (1 - 0.7 * s) * (RybaIdzie ? 0.15 : 1) : 0) + (RybaIdzie && !ciagnie ? 1.3 * s : 0);
                double nd = Math.Max(0, Odleglosc + vd * dt), bok = Math.Sin(t * 0.7) * s * 0.5 * dt;   // ryba kręci na boki
                if (nd >= LinkaMax) { nd = LinkaMax; if (RybaIdzie) Napiecie += dt * 2; }
                double kx = Odleglosc > 1e-6 ? dx / Odleglosc : kier.X, kz = Odleglosc > 1e-6 ? dz / Odleglosc : kier.Z;
                Haczyk = new W3(reka.X + kx * nd - kz * bok, 0, reka.Z + kz * nd + kx * bok);
                Haczyk = new W3(Haczyk.X, woda(Haczyk.X, Haczyk.Z), Haczyk.Z);
                przeciaz = Napiecie > 1 ? przeciaz + dt : Math.Max(0, przeciaz - dt);
                luz = Napiecie < 0.06 ? luz + dt : 0;
                if (przeciaz > Pekniecie) { E = Etap.Gotowa; Czysc(); return Zdarzenie.Zerwana; }
                if (luz > Luz) { E = Etap.Czeka; Czysc(); return Zdarzenie.Spadla; }
                if (nd < 1.5) { Zlowione++; E = Etap.Gotowa; Zamach = Napiecie = Szarpniecie = 0; RybaIdzie = false; return Zdarzenie.Zlowiona; }   // Ryba i Kg zostają
                break;
        }
        return Zdarzenie.Nic;
    }
}
