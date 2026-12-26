// Naprawa uszkodzonego odcinka krok po kroku (2026-12-26, user: „naprawa niech będzie ciekawsza”). Do tego dnia trzymało się J przez 20–40 s.
// Bez Godota: gra podaje położenie kursora na płaszczyźnie odcinka i wciśnięty przycisk, ta klasa liczy etapy i jakość.
// Układ: metry, środek uszkodzenia (0, 0), x w prawo wzdłuż kabla albo rury, y w górę, patrząc na ścianę.
//   Przewody: zdjąć spaloną izolację → połączyć żyły o tych samych numerach → owinąć taśmą.
//   Linka steru: zaczepić końce o napinacz → napiąć do zielonego pola → skręcić zaciski.
//   Przewód paliwa: wytrzeć → nałożyć łatę → skręcić opaski. Przy otwartym zaworze paliwo dalej leci: wolniej i gorzej.
// Kroki i czasy są zgadnięte (instrukcja samolotu nie opisuje napraw w locie). Błędy obniżają jakość, a ta ustala, ile naprawa wytrzyma.
using System;

namespace Mariner.Sim;

public enum CoNaprawiam { Przewody, Linka, Rura }
public enum ZdarzenieNaprawy { Nic, Klik, Dalej, Iskra, Zgrzyt, Gotowe }

public sealed class NaprawaReczna
{
    public const int Etapow = 3;
    public const double KoniecZyly = 0.045, OdstepZyl = 0.030, Oko = 0.055, ZaciskLinki = 0.115, OpaskaRury = 0.042;
    public const double NapiecieOd = 0.85, NapiecieDo = 1.05, NapiecieZle = 1.25;
    public const double DokrecOd = 0.85, DokrecDo = 1.10, DokrecZle = 1.25;
    public const double LataX = 0.17, LataY = -0.10;      // gdzie leży łata
    public const double PolowaTasmy = 0.085;              // owinięty odcinek: ±x

    public readonly CoNaprawiam Rodzaj;
    public readonly bool Przerwana;
    public int Etap { get; private set; }
    public bool Gotowa => Etap >= Etapow;
    public int Bledy { get; private set; }
    /// <summary>Życie instalacji po naprawie: bez błędów 0,95, każdy błąd −0,05, najmniej 0,75 (tyle co dawna naprawa i naprawa bota).</summary>
    public double Jakosc => Math.Max(0.75, 0.95 - 0.05 * Bledy);
    /// <summary>Paliwo leci (zawór silnika otwarty); gra ustawia co klatkę.</summary>
    public bool PodCisnieniem;

    // przewody: żyła i ma lewy koniec na wysokości i, prawy na wysokości Prawy[i]
    public readonly int Zyl;
    public readonly int[] Prawy;
    public readonly bool[] Cala, Polaczona;
    public readonly double[,] Obrane;        // [żyła, strona 0 lewa / 1 prawa] 0..1
    public double Tasma { get; private set; }
    // linka i łata
    public readonly bool[] Zaczepiona = new bool[2];
    public readonly double[] KX = new double[2], KY = new double[2];   // końce linki
    public double Napiecie { get; private set; }
    public readonly double[] Skret = new double[2];
    public readonly bool[] Skrecony = new bool[2];
    // rura
    public double Wytarte { get; private set; }
    public bool Lata { get; private set; }
    // chwyt
    public int Chwyt { get; private set; } = -1;      // żyła, koniec linki, łata (0) albo zacisk
    public int ChwytStrona { get; private set; }
    public double X { get; private set; }
    public double Y { get; private set; }

    double px, py, spokoj; bool plpm, zaMocno, cisnienieLiczone;

    public NaprawaReczna(CoNaprawiam co, bool przerwana, int ziarno)
    {
        Rodzaj = co; Przerwana = przerwana;
        Zyl = co == CoNaprawiam.Przewody ? 5 : 0;
        Prawy = new int[Zyl]; Cala = new bool[Zyl]; Polaczona = new bool[Zyl]; Obrane = new double[Zyl, 2];
        var los = new Random(ziarno);
        for (int i = 0; i < Zyl; i++) Prawy[i] = i;
        if (Zyl > 0)
        {   // uszkodzona wiązka: dwie żyły z pięciu; przerwana: wszystkie. Pęknięte końce po prawej są pomieszane
            int a = los.Next(Zyl), b = (a + 1 + los.Next(Zyl - 1)) % Zyl;
            for (int i = 0; i < Zyl; i++) Cala[i] = Polaczona[i] = !przerwana && i != a && i != b;
            if (przerwana)
            {   // żadna nie trafia na wprost
                do for (int i = Zyl - 1; i > 0; i--) { int k = los.Next(i + 1); (Prawy[i], Prawy[k]) = (Prawy[k], Prawy[i]); }
                while (Array.Exists(Prawy, p => Prawy[p] == p));
            }
            else (Prawy[a], Prawy[b]) = (Prawy[b], Prawy[a]);
        }
        Luzno(0); Luzno(1);
        if (co == CoNaprawiam.Linka && !przerwana) { Zaczepiona[0] = true; Luzno(0); }   // nadpruta: jeden koniec jeszcze siedzi w napinaczu
    }

    public double YLewy(int zyla) => (zyla - (Zyl - 1) / 2.0) * -OdstepZyl;
    public double YPrawy(int zyla) => YLewy(Prawy[zyla]);
    void Luzno(int k) { double z = k == 0 ? -1 : 1; KX[k] = Zaczepiona[k] ? z * Oko : z * 0.135; KY[k] = Zaczepiona[k] ? 0 : k == 0 ? -0.075 : -0.09; }

    public string Polecenie => Rodzaj switch
    {
        CoNaprawiam.Przewody => Etap switch
        {
            0 => "Zdrap spaloną izolację: trzymaj lewy przycisk i pocieraj o czarne końce żył",
            1 => Chwyt >= 0 ? $"Dociągnij do końca z numerem {Numer(Chwyt)}" : "Złap koniec żyły i dociągnij do końca z tym samym numerem",
            2 => "Owiń taśmą: trzymaj lewy przycisk i ruszaj myszą w górę i w dół przy końcu taśmy",
            _ => "Gotowe",
        },
        CoNaprawiam.Linka => Etap switch
        {
            0 => "Złap koniec linki i zaczep o ucho napinacza (ciągnie, więc prowadź powoli)",
            1 => Napiecie > NapiecieDo ? "Za mocno — odkręć w lewo i puść w zielonym polu" : "Napnij: trzymaj lewy przycisk i kręć myszą wokół napinacza w prawo, puść w zielonym polu",
            2 => "Skręć oba zaciski: trzymaj lewy przycisk na zacisku, puść w zielonym polu",
            _ => "Gotowe",
        },
        _ => Etap switch
        {
            0 => PodCisnieniem ? "Paliwo leci pod ciśnieniem! Niech mechanik zakręci zawór silnika (OFF) — albo wycieraj mimo to, wolniej i gorzej" : "Wytrzyj przewód do sucha: trzymaj lewy przycisk i pocieraj",
            1 => "Złap gumową łatę i nałóż na dziurę",
            2 => "Skręć obie opaski: trzymaj lewy przycisk i kręć myszą w prawo, puść w zielonym polu",
            _ => "Gotowe",
        },
    };

    public static int Numer(int zyla) => 31 + zyla;

    /// <summary>Skala do pokazania: (wartość, zielone od, do, maks) albo null.</summary>
    public (double V, double Od, double Do, double Max)? Skala =>
        Rodzaj == CoNaprawiam.Linka && Etap == 1 ? (Napiecie, NapiecieOd, NapiecieDo, 1.4)
        : Etap == 2 && Rodzaj != CoNaprawiam.Przewody && Chwyt >= 0 ? (Skret[Chwyt], DokrecOd, DokrecDo, 1.4) : null;

    public ZdarzenieNaprawy Krok(double x, double y, bool lpm, double dt)
    {
        if (Gotowa) return ZdarzenieNaprawy.Nic;
        bool wcisniety = lpm && !plpm, puszczony = !lpm && plpm;
        if (!plpm && !lpm) { px = x; py = y; }
        double droga = lpm && !wcisniety ? Math.Min(Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py)), 0.06) : 0;   // większy skok w jednej klatce to nie pocieranie
        X = x; Y = y;
        var z = Rodzaj switch
        {
            CoNaprawiam.Przewody => Przewody(x, y, lpm, wcisniety, puszczony, droga),
            CoNaprawiam.Linka => Linka(x, y, lpm, wcisniety, puszczony, dt),
            _ => Rura(x, y, lpm, wcisniety, puszczony, droga, dt),
        };
        px = x; py = y; plpm = lpm;
        return z;
    }

    ZdarzenieNaprawy Dalej()
    {
        Etap++; Chwyt = -1; spokoj = 0; zaMocno = false;
        return Gotowa ? ZdarzenieNaprawy.Gotowe : ZdarzenieNaprawy.Dalej;
    }

    /// <summary>Do zrzutów: stan w połowie roboty (wcześniejsze etapy zrobione, bieżący zaawansowany w części ile).</summary>
    public void Przeskocz(int etap, double ile)
    {
        Etap = etap;
        for (int i = 0; i < Zyl; i++) { if (etap > 1 || etap == 1 && i < ile * Zyl) Polaczona[i] = true; for (int k = 0; k < 2; k++) Obrane[i, k] = etap > 0 || i < ile * Zyl ? 1 : Obrane[i, k]; }
        if (etap == 2) { Tasma = ile; Skret[0] = Math.Min(1, ile * 2); Skret[1] = Math.Max(0, ile * 2 - 1); Napiecie = 0.95; Lata = true; }
        if (etap == 1) Napiecie = ile;
        if (etap > 0) { Wytarte = 1; Zaczepiona[0] = Zaczepiona[1] = true; Luzno(0); Luzno(1); }
    }

    static bool Blisko(double x, double y, double a, double b, double r) => (x - a) * (x - a) + (y - b) * (y - b) < r * r;

    ZdarzenieNaprawy Przewody(double x, double y, bool lpm, bool wcisniety, bool puszczony, double droga)
    {
        if (Etap == 0)
        {
            bool wszystkie = true;
            for (int i = 0; i < Zyl; i++)
                for (int k = 0; k < 2; k++)
                {
                    if (Cala[i]) continue;
                    if (droga > 0 && Blisko(x, y, k == 0 ? -KoniecZyly - 0.012 : KoniecZyly + 0.012, k == 0 ? YLewy(i) : YPrawy(i), 0.026)) Obrane[i, k] = Math.Min(1, Obrane[i, k] + droga / 0.16);
                    wszystkie &= Obrane[i, k] >= 1;
                }
            return wszystkie ? Dalej() : ZdarzenieNaprawy.Nic;
        }
        if (Etap == 1)
        {
            if (wcisniety)
                for (int i = 0; i < Zyl; i++)
                    for (int k = 0; k < 2; k++)
                        if (!Polaczona[i] && Blisko(x, y, k == 0 ? -KoniecZyly : KoniecZyly, k == 0 ? YLewy(i) : YPrawy(i), 0.018)) { Chwyt = i; ChwytStrona = k; }
            if (!puszczony || Chwyt < 0) return ZdarzenieNaprawy.Nic;
            int c = Chwyt; Chwyt = -1;
            for (int i = 0; i < Zyl; i++)
            {
                if (Polaczona[i] || !Blisko(x, y, ChwytStrona == 0 ? KoniecZyly : -KoniecZyly, ChwytStrona == 0 ? YPrawy(i) : YLewy(i), 0.020)) continue;
                if (i != c) { Bledy++; return ZdarzenieNaprawy.Iskra; }   // nie ten numer: zwarcie
                Polaczona[i] = true;
                return Array.TrueForAll(Polaczona, p => p) ? Dalej() : ZdarzenieNaprawy.Klik;
            }
            return ZdarzenieNaprawy.Nic;
        }
        double czolo = -PolowaTasmy + 2 * PolowaTasmy * Tasma;
        if (lpm && droga > 0 && Math.Abs(x - czolo) < 0.045 && Math.Abs(y) < 0.13) Tasma = Math.Min(1, Tasma + Math.Abs(y - py) / 1.3);
        return Tasma >= 1 ? Dalej() : ZdarzenieNaprawy.Nic;
    }

    ZdarzenieNaprawy Linka(double x, double y, bool lpm, bool wcisniety, bool puszczony, double dt)
    {
        if (Etap == 0)
        {
            if (wcisniety) for (int k = 0; k < 2; k++) if (!Zaczepiona[k] && Blisko(x, y, KX[k], KY[k], 0.03)) Chwyt = k;
            if (Chwyt < 0) return ZdarzenieNaprawy.Nic;
            int c = Chwyt; double zn = c == 0 ? -1 : 1;
            if (puszczony) { Chwyt = -1; Luzno(c); return ZdarzenieNaprawy.Nic; }
            // sztywna linka idzie za ręką z opóźnieniem; szarpnięta (kursor daleko) wyślizguje się
            double dx = x - KX[c], dy = y - KY[c], d = Math.Sqrt(dx * dx + dy * dy), krok = Math.Min(d, 0.16 * dt);
            if (d > 0.09) { Chwyt = -1; Luzno(c); Bledy++; return ZdarzenieNaprawy.Zgrzyt; }
            if (d > 1e-6) { KX[c] += dx / d * krok; KY[c] += dy / d * krok; }
            if (!Blisko(KX[c], KY[c], zn * Oko, 0, 0.012)) return ZdarzenieNaprawy.Nic;
            Zaczepiona[c] = true; Chwyt = -1; Luzno(c);
            return Zaczepiona[0] && Zaczepiona[1] ? Dalej() : ZdarzenieNaprawy.Klik;
        }
        if (Etap == 1)
        {
            if (lpm && !wcisniety) Napiecie = Math.Clamp(Napiecie + Obrot(x, y, 0, 0) / (Math.Tau * 5), 0, 1.4);
            spokoj = !lpm && Napiecie is >= NapiecieOd and <= NapiecieDo ? spokoj + dt : 0;
            if (Napiecie > NapiecieZle && !zaMocno) { zaMocno = true; Bledy++; return ZdarzenieNaprawy.Zgrzyt; }
            if (Napiecie < NapiecieDo) zaMocno = false;
            return spokoj > 0.35 ? Dalej() : ZdarzenieNaprawy.Nic;
        }
        return Zaciski(x, y, lpm, wcisniety, puszczony, ZaciskLinki, c => dt / 1.5);
    }

    ZdarzenieNaprawy Rura(double x, double y, bool lpm, bool wcisniety, bool puszczony, double droga, double dt)
    {
        if (Etap == 0)
        {
            if (droga > 0 && Math.Abs(x) < 0.12 && Math.Abs(y) < 0.06) Wytarte = Math.Min(1, Wytarte + droga / (PodCisnieniem ? 2.4 : 1.1));
            else if (PodCisnieniem) Wytarte = Math.Max(0, Wytarte - 0.1 * dt);   // dalej cieknie
            if (Wytarte < 1) return ZdarzenieNaprawy.Nic;
            if (PodCisnieniem) Mokro();
            return Dalej();
        }
        if (Etap == 1)
        {
            if (wcisniety && Blisko(x, y, LataX, LataY, 0.035)) Chwyt = 0;
            if (!puszczony || Chwyt < 0) return ZdarzenieNaprawy.Nic;
            Chwyt = -1;
            if (!Blisko(x, y, 0, 0, 0.022)) return ZdarzenieNaprawy.Nic;
            Lata = true;
            return Dalej();
        }
        if (PodCisnieniem) Mokro();
        return Zaciski(x, y, lpm, wcisniety, puszczony, OpaskaRury, c => Math.Max(0, Obrot(x, y, c == 0 ? -OpaskaRury : OpaskaRury, 0)) / (Math.Tau * 2.5));
    }

    /// <summary>Łata na mokrym przewodzie trzyma gorzej: dwa błędy, raz na naprawę.</summary>
    void Mokro() { if (!cisnienieLiczone) { cisnienieLiczone = true; Bledy += 2; } }

    ZdarzenieNaprawy Zaciski(double x, double y, bool lpm, bool wcisniety, bool puszczony, double gdzie, Func<int, double> przyrost)
    {
        if (wcisniety) for (int k = 0; k < 2; k++) if (!Skrecony[k] && Blisko(x, y, k == 0 ? -gdzie : gdzie, 0, 0.04) && (Chwyt < 0 || Math.Abs(x - (k == 0 ? -gdzie : gdzie)) < Math.Abs(x + (k == 0 ? -gdzie : gdzie)))) Chwyt = k;
        if (Chwyt < 0) return ZdarzenieNaprawy.Nic;
        int c = Chwyt;
        if (lpm && !wcisniety) Skret[c] += przyrost(c);
        if (Skret[c] > DokrecZle) { Skret[c] = 0.4; Chwyt = -1; Bledy++; return ZdarzenieNaprawy.Zgrzyt; }   // zerwany gwint: od nowa
        if (!puszczony) return ZdarzenieNaprawy.Nic;
        Chwyt = -1;
        if (Skret[c] < DokrecOd) return ZdarzenieNaprawy.Nic;
        if (Skret[c] > DokrecDo) Bledy++;
        Skrecony[c] = true;
        return Skrecony[0] && Skrecony[1] ? Dalej() : ZdarzenieNaprawy.Klik;
    }

    /// <summary>Kąt obrotu kursora wokół (cx, cy) od poprzedniego kroku, dodatni w prawo (jak wskazówki zegara).</summary>
    double Obrot(double x, double y, double cx, double cy)
    {
        if (Blisko(x, y, cx, cy, 0.008) || Blisko(px, py, cx, cy, 0.008)) return 0;
        double d = Math.Atan2(py - cy, px - cx) - Math.Atan2(y - cy, x - cx);
        if (d > Math.PI) d -= Math.Tau; else if (d < -Math.PI) d += Math.Tau;
        return Math.Clamp(d, -0.8, 0.8);
    }
}
