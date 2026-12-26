// Co daje kawa, gulasz i czekolada (od 2026-12-26). Człowieka gorące rozgrzewa (temperatura ciała, ZimnoZalogi.cs), botowi dodatkowo poprawia ducha
// (EmocjeZalogi.cs). To samo podane drugi raz w krótkim czasie już nic nie daje. Wszystkie liczby to założenia gry (C).
using System;

namespace Mariner.Sim;

public enum Prowiant : byte { Nic, Kawa, Gulasz, Czekolada }

public static class ProwiantOpis
{
    public const int NaRaz = 2;                      // tyle porcji mieści się w rękach
    public const double Przerwa = 900;               // s: tyle działa jedna porcja danego rodzaju
    public static readonly string[] Co = { "", "kawę", "gulasz", "czekoladę" };
    public static readonly string[] Rzecz = { "", "kubek kawy", "menażka gulaszu", "tabliczka czekolady" };
    /// <summary>Ile dodaje ducha i zabiera strachu.</summary>
    public static readonly double[] Duch = { 0, 0.10, 0.14, 0.05 }, Strach = { 0, 0.08, 0.08, 0.04 };
    /// <summary>Ile sekund gorące grzeje od środka.</summary>
    public static readonly double[] Grzeje = { 0, 240, 420, 0 };
}

public partial class ZdrowieZalogi
{
    public const double GrzanieOdSrodka = 9;         // °C dodane do odczuwalnej
    /// <summary>Tylko u hosta: ile sekund jeszcze grzeje gorąca kawa albo jedzenie.</summary>
    public double Rozgrzany;
    readonly double[] zjadl = { -1e9, -1e9, -1e9, -1e9 };

    /// <summary>Host: zjada albo wypija porcję. False = niedawno już to dostał.</summary>
    public bool Zjedz(Prowiant p, bool gorace, double zegar)
    {
        int i = (int)p;
        if (zegar >= zjadl[i] && zegar - zjadl[i] < ProwiantOpis.Przerwa) return false;
        zjadl[i] = zegar;
        if (gorace) Rozgrzany = Math.Max(Rozgrzany, ProwiantOpis.Grzeje[i]);
        return true;
    }
}

public partial class EmocjeZalogi
{
    readonly System.Collections.Generic.Dictionary<(string, Prowiant), double> dostal = new();

    /// <summary>Bot dostał coś z kuchni. Zwraca, co powie; null = niedawno już dostał i odmawia.</summary>
    public string? Poczestuj(string st, Prowiant p, bool gorace)
    {
        if (dostal.TryGetValue((st, p), out var kiedy) && czas >= kiedy && czas - kiedy < ProwiantOpis.Przerwa) return null;
        dostal[(st, p)] = czas;
        var e = Kto(st); double sila = gorace || p == Prowiant.Czekolada ? 1 : 0.4; int i = (int)p;
        e.Duch(ProwiantOpis.Duch[i] * sila); e.Strach = Math.Max(0, e.Strach - ProwiantOpis.Strach[i] * sila);
        return (sila < 1 ? "dzięki, choć już wystygło." : p switch
        {
            Prowiant.Kawa => e.Strach > 0.5 ? "dzięki… ręce mi się trochę mniej trzęsą." : "dzięki, tego mi było trzeba.",
            Prowiant.Gulasz => "gorące jedzenie! Jesteś wielki.",
            _ => "o, czekolada. Dzięki.",
        });
    }

    /// <summary>Człowiek zjadł albo wypił: trochę spokojniejszy.</summary>
    public void Pokrzep(long gracz, Prowiant p) { if (Gracze.TryGetValue(gracz, out var e)) e.Strach = Math.Max(0, e.Strach - ProwiantOpis.Strach[(int)p]); }
}
