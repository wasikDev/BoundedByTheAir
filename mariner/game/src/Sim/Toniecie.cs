// Tonięcie samolotu (od 2026-12-27). Zalany albo rozbity kadłub osiada, aż oprze się na skrzydłach: puste zbiorniki i szczelne kesony
// trzymają samolot na powierzchni jeszcze kilka minut. Potem powietrze uchodzi, samolot przechyla się na dziób albo na ogon (tam, gdzie
// jest więcej wody) i idzie pod wodę. Do 2026-12-27 rozbity kadłub spadał pod wodę po minucie i leciał w głąb bez końca, a po komunikacie
// „zatonął” samolot z przeciekiem dalej pływał.
// ZGADNIĘTE: wypór skrzydeł (objętość z powierzchni 130,8 m² i średniej grubości 0,45 m), tempo zalewania, przegłębienie i prędkość opadania.
using System;

namespace Mariner.Sim;

public partial class Samolot
{
    public double WyporSkrzydel = 1;               // 1 = szczelne; po „zatonięciu” maleje do 0
    public bool Tonie;                             // idzie pod wodę (Systemy.KrokToniecia)
    public double TonieNaOgon;                     // −1 dziobem w dół … +1 ogonem w dół
    public const double GruboscSkrzydla = 0.45, GlebokoscKoncowa = -60;   // m; m nad poziomem morza (głębiej nic już nie widać)
    const double PochylenieToniecia = 34, OporToniecia = 260000;          // °; N/(m/s)²

    void TonieSily(ref W3 F, ref W3 M)
    {
        if (WyporKadluba >= 1 && !Tonie) return;   // skrzydło sięga wody dopiero, gdy kadłub jest zalany
        foreach (var p in Pasy)
        {
            if (!p.Aktywny || WyporSkrzydel <= 0) continue;
            var pw = Poz + Q.Obroc(p.Poz);
            double d = Ocean.Wysokosc(pw.X, pw.Z, Czas) - pw.Y + GruboscSkrzydla / 2;
            if (d <= 0) continue;
            var f = Q.OdwrocObroc(new W3(0, Ocean.RhoWody * Jedn.G * p.S * Math.Min(d, GruboscSkrzydla) * WyporSkrzydel, 0));
            var v = V + Q.Obroc(W3.Cross(Om, p.Poz));
            f += Q.OdwrocObroc(new W3(0, -v.Y * 2500 * p.S * Math.Min(1, d), 0));   // płat stawia w wodzie duży opór w pionie
            F += f; M += W3.Cross(p.Poz, f);
        }
        if (!Tonie) return;
        F += Q.OdwrocObroc(V * (-OporToniecia * V.Dl));
        Q.Katy(out _, out double poch, out double prze);
        var i = Inercja;
        double cel = TonieNaOgon * PochylenieToniecia * Jedn.Deg;
        M += new W3(i.X * (0.22 * (cel - poch) - 0.6 * Om.X), -i.Y * 0.3 * Om.Y, -i.Z * 0.3 * Om.Z);
    }

    bool NaDnie() => Tonie && Poz.Y < GlebokoscKoncowa;
}

public partial class Systemy
{
    double czasZalania;   // s: od rozbicia kadłuba (poza misją awaryjną Misja nie liczy zatonięcia)

    /// <summary>Wypór kadłuba i skrzydeł: rozbity kadłub osiada na skrzydłach, po upływie Misja.CzasDoZatoniecia samolot idzie pod wodę.</summary>
    void KrokToniecia(double dt, Samolot s)
    {
        czasZalania = KadlubRozbity && s.NaWodzie ? czasZalania + dt : 0;
        if (!s.Tonie && s.NaWodzie && (Misja.Zatonal || czasZalania > Misja.CzasDoZatoniecia))
        {
            s.Tonie = true; s.KotwicaOp = false;
            s.TonieNaOgon = s.KatTrymu > 0 ? 1 : -1;   // tam, gdzie jest więcej wody
        }
        if (s.Tonie)
        {
            s.WyporKadluba = Jedn.Ku(s.WyporKadluba, 0.05, dt / 25);
            s.WyporSkrzydel = Jedn.Ku(s.WyporSkrzydel, 0, dt / 45);
            if (Ponton.Ludzie > 0 && Ponton.ZalogaNaPontonie == 0) OpuscicTonacy = true;
        }
        else s.WyporKadluba = KadlubRozbity ? Jedn.Ku(s.WyporKadluba, 0.3, dt / 90) : 1;
    }

    /// <summary>Samolot idzie na dno, a w tratwie siedzi tylko część załogi: host dosadza resztę i odcina linę (Gra/GraTratwa.cs).</summary>
    public bool OpuscicTonacy;
}
