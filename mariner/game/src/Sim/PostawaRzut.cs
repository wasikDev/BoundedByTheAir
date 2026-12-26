// Rzucanie załogą (2026-12-26, uwaga usera „póki co to tylko momentalne położenie gracza na podłodze i tyle”): kto traci równowagę,
// nie kładzie się w miejscu, tylko leci — szarpnięcie podcina mu nogi i nadaje prędkość, ciało obraca się w powietrzu, odbija od podłogi,
// burt i mebli, turla się, dopiero potem nieruchomieje, podnosi się na kolana i wstaje.
// Środek ciała liczy dalej KrokLotu (kula R, te same kolizje i progi upadku). Tu jest obrót: ciało to pręt od środka (biodra) do głowy,
// głowa ma własne kolizje, więc kamera nie wychodzi przez poszycie. Sieć bez zmian: rzucony to zwykły Stan.Leci, u innych rusza ragdoll.
// Wszystkie liczby w tym pliku zgadnięte (C), do strojenia po ocenie w grze.
using System;

namespace Mariner.Sim;

public partial class PostawaZalogi
{
    public const double Biodra = 0.9;            // m nad stopami: środek ciała stojącego
    public const double DoGlowy = 0.67;          // m od środka ciała do oczu
    public const double RGlowy = 0.13;           // m, promień kolizji głowy
    const double RzutZSzarpniecia = 1.5;         // ile razy prędkość wybicia z równowagi (vRown) przechodzi na lecące ciało
    const double RzutZPrzechylu = 1.2;           // m/s w stronę, w którą ciągnie g
    const double RzutMax = 3.5;                  // m/s w poziomie
    const double Podbicie = 0.5;                 // m/s w górę: nogi wybite spod ciała
    const double ObrotZRzutu = 1.6, ObrotMin = 1.5, ObrotMax = 7;   // rad na metr prędkości rzutu, rad/s
    const double TarcieTurlania = 0.30;          // turlające się ciało hamuje słabiej niż ślizgające się
    const double Amortyzacja = 0.8;              // m/s: tyle upadku na podłogę bierze na ręce (tylko pierwsze uderzenie, bez tego burza raniła 4× częściej niż dotąd)
    const double PromienTurlania = 0.50;         // m, droga na radian obrotu
    const double ZPodlogiW = 1.5;                // m/s: leżący, który tak szybko zjeżdża po podłodze, znowu się turla i odbija

    /// <summary>Obrót ciała w układzie kadłuba (I = wyprostowany, głową w górę); bez kierunku patrzenia.</summary>
    public Kw Cialo = Kw.I;
    /// <summary>Prędkość kątowa ciała względem kadłuba, rad/s.</summary>
    public W3 ObrotV;
    /// <summary>0 = leży, 1 = na kolanach i zaraz wstanie.</summary>
    public double Podnoszenie;
    double glowaOd = DoGlowy, urazUpadku;
    W3 glowaWzgl = new(0, DoGlowy, 0);           // oczy względem środka ciała, po kolizjach
    W3 podparcie;                                // normalna powierzchni, o którą oparło się ciało w tym kroku

    /// <summary>Uderzenie do dźwięku i szarpnięcia kamerą (biodra albo głowa), m/s, najmocniejsze od ostatniego odczytu. Rany liczy osobno OstatnieUderzenie.</summary>
    public double Lomot;
    /// <summary>Normalna powierzchni, o którą uderzył.</summary>
    public W3 LomotOd;
    double lomotCisza;

    /// <summary>Całe ciało uderzyło z prędkością v o powierzchnię n: rany (host) i łomot.</summary>
    void Uderzyl(double v, W3 n)
    {
        if (v > MaxUderzenie) MaxUderzenie = v;
        Lomotnij(v, n);
        if (urazUpadku > 0 && v > 1 && n.Y > 0.7) { Uraz(Math.Max(urazUpadku, v - Amortyzacja)); chlodzenie = 0.3; urazUpadku = 0; }   // pierwsze uderzenie po upadku z nóg
        else if (v > ProgUrazu && chlodzenie <= 0) { OstatnieUderzenie = Math.Max(OstatnieUderzenie, v); chlodzenie = 0.3; }
    }

    void Lomotnij(double v, W3 n)
    {
        if (v < 0.9 || lomotCisza > 0 || v <= Lomot) return;
        Lomot = v; LomotOd = n; lomotCisza = 0.12;
    }

    /// <summary>Oczy leżącego, wstającego i rzuconego; stopy i oczyStojac (m nad stopami) jak dla stojącego.</summary>
    public W3 OczyRzuconego(W3 stopy, double oczyStojac)
    {
        if (S == Stan.Leci) return Srodek + glowaWzgl;
        var stoi = stopy + new W3(0, Math.Max(0.3, oczyStojac - ObnizenieOczu), 0);
        if (S != Stan.Upadl) return stoi;
        double w = Jedn.Smooth(0, 1, Podnoszenie);
        return (stopy + new W3(0, R, 0) + glowaWzgl) * (1 - w) + stoi * w;
    }

    /// <summary>Stojący traci równowagę: leci w stronę szarpnięcia i przechyłu, głową naprzód.</summary>
    void Rzuc(W3 stopy, double uraz, Wnetrze wn)
    {
        var v = new W3(VX + vRown.X * RzutZSzarpniecia, 0, VS + vRown.Z * RzutZSzarpniecia);
        v += new W3(KierBokX, 0, KierBokS) * (RzutZPrzechylu * Math.Min(1, Bok / ProgUpadku));
        if (v.Dl > RzutMax) v = v * (RzutMax / v.Dl);
        var kier = v.Dl > 0.05 ? v.Norm() : new W3(0, 0, 1);
        double srodek = Math.Max(R + 0.02, Biodra - 0.5 * ObnizenieOczu);
        S = Stan.Leci; Spokoj = 0; Podnoszenie = 0; bezruch = ladowanie = 0; zsuwaDo = null;
        Srodek = stopy + new W3(0, srodek, 0);
        V = v + new W3(0, Podbicie + Math.Clamp(vRown.Y, 0, 1.5), 0);
        VX = VS = 0; urazUpadku = uraz;
        double glowa = 1.62 - ObnizenieOczu - srodek;          // pod niskim dachem stał schylony
        while (glowa > 0.12 && (wn.PolSzer(stopy.Z, Srodek.Y + glowa + RGlowy) < Math.Abs(stopy.X) + RGlowy || wn.Strop(stopy.X, stopy.Z, stopy.Y) is double st && Srodek.Y + glowa + RGlowy > st)) glowa -= 0.05;
        Wyprostowany(glowa);
        ObrotV = W3.Cross(new W3(0, 1, 0), kier) * Math.Min(ObrotMax, ObrotMin + ObrotZRzutu * v.Dl);
    }

    void Wyprostowany(double doGlowy)
    {
        Cialo = Kw.I; ObrotV = W3.Zero; Podnoszenie = 0;
        glowaOd = Math.Clamp(doGlowy, 0.12, DoGlowy); glowaWzgl = new W3(0, glowaOd, 0);
    }

    /// <summary>Puścił się albo wyrwało go z rąk: obrót zaczyna się od powierzchni, na której stał.</summary>
    void ObrotOdPow(int pow, bool stal)
    {
        double od = OczyNad;
        Wyprostowany(stal ? od : 0.12);
        if (!stal || pow <= 0) return;
        var gora = -Osie[pow];
        Cialo = pow == 1 ? Kw.Os(new W3(0, 0, 1), Math.PI) : Kw.Os(W3.Cross(new W3(0, 1, 0), gora), Math.PI / 2);
        glowaWzgl = gora * glowaOd;
    }

    /// <summary>Kontakt kuli ciała: tarcie rozkręca toczenie, a nieruchome ciało wyhamowuje.</summary>
    void Tocz(W3 n, W3 vt, double uderz, double h)
    {
        podparcie = n;
        double k = Math.Min(1, 1 - Math.Exp(-4 * h) + Math.Min(0.6, 0.15 * uderz));
        ObrotV += (W3.Cross(n, vt) / PromienTurlania - ObrotV) * k;
    }

    /// <summary>Obrót ciała przez h: srodek = środek ciała teraz, przed = krok wcześniej, g = odczuwane, n = podparcie (zero = w powietrzu).</summary>
    void KrokObrotu(double h, W3 g, W3 eps, W3 srodek, W3 przed, W3 n, Wnetrze? wn)
    {
        if (glowaOd < DoGlowy) glowaOd = Math.Min(DoGlowy, glowaOd + 1.5 * h);
        var os = Cialo.Obroc(new W3(0, 1, 0));
        ObrotV -= eps * h;                                     // samolot obraca się pod ciałem, które nadal leci prosto
        bool oparty = n.Dl2 > 0 && W3.Dot(g, n) < 0;
        if (oparty) ObrotV += W3.Cross(os, g) * (1.2 / DoGlowy * h);   // podparte w biodrach przewraca się głową w stronę g
        ObrotV = ObrotV * Math.Exp(-(oparty ? 1.5 : 0.3) * h);
        if (ObrotV.Dl > ObrotMax) ObrotV = ObrotV * (ObrotMax / ObrotV.Dl);
        if (ObrotV.Dl > 1e-6) Cialo = (Kw.Os(ObrotV, ObrotV.Dl * h) * Cialo).Norm();

        os = Cialo.Obroc(new W3(0, 1, 0));
        var gPrzed = przed + glowaWzgl; var gl = srodek + os * glowaOd; var nowa = gl;
        var styk = W3.Zero;
        if (n.Y > 0.7 && nowa.Y < srodek.Y - R + RGlowy) { nowa.Y = srodek.Y - R + RGlowy; styk = new W3(0, 1, 0); }   // leży na podłodze: głowa nie zwisa w otwór
        if (wn != null) Zderz(wn, ref nowa, gPrzed, RGlowy, k => styk = k);
        else if (nowa.Y < srodek.Y - R + RGlowy) { nowa.Y = srodek.Y - R + RGlowy; styk = new W3(0, 1, 0); }
        var wzgl = nowa - srodek;
        if (wzgl.Dl > DoGlowy) wzgl = wzgl * (DoGlowy / wzgl.Dl);
        if (styk.Dl2 > 0 && wzgl.Dl > 0.05)
        {
            glowaOd = Math.Max(0.12, wzgl.Dl);                 // zgięty wpół: bez tego głowa w następnym kroku wbijała się przez podłogę
            var osN = wzgl.Norm(); var obr = W3.Cross(os, osN);
            if (obr.Dl > 1e-6) Cialo = (Kw.Os(obr, Math.Atan2(obr.Dl, W3.Dot(os, osN))) * Cialo).Norm();
            double vn = W3.Dot(W3.Cross(ObrotV, os * glowaOd) + V, styk);
            if (vn < 0)
            {
                Lomotnij(-vn, styk);
                var u = styk - os * W3.Dot(styk, os);          // część normalnej w poprzek ciała: tylko ona zmienia obrót
                double odb = -vn > 0.8 ? 1.25 : 1;
                ObrotV += W3.Cross(os, u) * (-vn * odb / (glowaOd * Math.Max(0.25, u.Dl2)));
                if (u.Dl2 < 0.25 && S == Stan.Leci) { Uderzyl(-vn, styk); V += styk * (-vn * 0.5); }     // głową prosto w ścianę: hamuje całe ciało i rani jak uderzenie tułowiem
            }
        }
        glowaWzgl = wzgl;
    }

    /// <summary>Leżący: głowa opada do końca, potem (Spokoj) podnosi się na kolana i prostuje.</summary>
    void KrokLezenia(double dt, double doWstania, W3 stopy, Wnetrze? wn)
    {
        double od = 0.4 * doWstania;
        Podnoszenie = Math.Clamp(Podnoszenie + (Spokoj > od ? dt / (doWstania - od) : -dt / 0.25), 0, 1);
        var srodek = stopy + new W3(0, R, 0);
        if (Podnoszenie > 0)
        {   // sam się prostuje
            ObrotV = W3.Zero;
            var os = Cialo.Obroc(new W3(0, 1, 0)); var ku = W3.Cross(os, new W3(0, 1, 0)); double kat = Math.Atan2(ku.Dl, os.Y);
            if (ku.Dl > 1e-6) Cialo = (Kw.Os(ku, kat * Math.Min(1, 4 * dt)) * Cialo).Norm();
        }
        ObrotV = ObrotV * Math.Exp(-3 * dt);
        KrokObrotu(dt, Podnoszenie > 0 ? W3.Zero : G, W3.Zero, srodek, srodek, new W3(0, 1, 0), wn);
    }
}
