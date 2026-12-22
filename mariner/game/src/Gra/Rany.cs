// Rany załogi w grze (od 2026-12-15). Host: każde przebicie poszycia (Systemy.NoweTrafienia) sprawdza ciała graczy
// (Sim/RanyZalogi.cs), stopień rany idzie w liście graczy (Siec.WyslijListe) do wszystkich. Naprawa wszystkiego (F8, nowa misja) leczy.
// Skutki u siebie: ranny chodzi wolniej i ręce mu drżą (wzrok/kursor się kołysze), ranny pilot słabiej steruje (Siec.ZlozStery);
// zabity nie chodzi, nie klika, nie steruje i nie strzela — zostaje mu patrzenie.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    readonly Random losRan = new(4242);
    float drzenieYaw, drzeniePitch;

    int MojaRana() => siec.Gracze.TryGetValue(siec.MojeId, out var g) ? g.Rana : 0;

    /// <summary>Host: jedno przebicie poszycia (układ modelu) — czy kogoś trafiło.</summary>
    void RanyHost(W3 wlot, W3 kier, RodzajBroni r)
    {
        bool zmiana = false;
        foreach (var g in siec.Gracze.Values)
        {
            if (g.Rana >= RanyZalogi.Zabity) continue;
            var (dol, gora) = g.Fotel >= 0 && g.Fotel < Fotele.Count
                ? RanyZalogi.CialoSiedzacy(new W3(Fotele[g.Fotel].X, Fotele[g.Fotel].Y, Fotele[g.Fotel].Z))
                : RanyZalogi.Cialo(W(g.Poz), W(g.Srodek), (PostawaZalogi.Stan)g.Postawa, g.Yaw);
            int sk = RanyZalogi.Skutek(wlot, kier, r, dol, gora, losRan);
            if (sk == 0) continue;
            int nowa = RanyZalogi.Dodaj(g.Rana, sk);
            if (nowa == g.Rana) continue;
            g.Rana = nowa; zmiana = true;
            siec.WyslijMeldunek(nowa == RanyZalogi.Zabity ? $"{g.Nazwa} nie żyje!" : $"{g.Nazwa} — {RanyZalogi.Stopnie[nowa]}!");
        }
        if (zmiana) siec.WyslijListe();
    }

    /// <summary>Host: gracz uderzył ciałem o wnętrze kadłuba z prędkością v (m/s) — może być ranny (RanyZalogi.Uderzenie).</summary>
    void RanyUderzenie(long kto, double v)
    {
        if (!siec.Gracze.TryGetValue(kto, out var g) || g.Rana >= RanyZalogi.Zabity) return;
        int sk = RanyZalogi.Uderzenie(v, losRan);
        if (sk == 0) return;
        int nowa = RanyZalogi.Dodaj(g.Rana, sk);
        if (nowa == g.Rana) return;
        g.Rana = nowa;
        siec.WyslijMeldunek(nowa == RanyZalogi.Zabity ? $"{g.Nazwa} zginął, rzucony o kadłub!" : $"{g.Nazwa} uderzył o kadłub — {RanyZalogi.Stopnie[nowa]}!");
        siec.WyslijListe();
    }

    /// <summary>Host: gracz kto ściąga zabitego z fotela f (2026-12-22; dotąd ciało blokowało stanowisko do końca lotu).</summary>
    void ZdejmijZabitego(long kto, int f)
    {
        if (f < 0 || f >= Fotele.Count || !siec.Gracze.TryGetValue(kto, out var g) || g.Rana >= RanyZalogi.Zabity || g.Fotel >= 0) return;
        if (new Vector2(g.Poz.X - Fotele[f].X, g.Poz.Z - Fotele[f].Z).Length() > 1.3f || wn.Jest && !wn.FotelDostepny(g.Poz.Y, Fotele[f].X, Fotele[f].Y, Fotele[f].Z)) return;
        foreach (var z in siec.Gracze.Values)
        {
            if (z.Fotel != f || z.Rana < RanyZalogi.Zabity) continue;
            siec.ZwolnijFotel(z.Id);
            siec.WyslijMeldunek($"{g.Nazwa} ściąga {z.Nazwa} z fotela ({NazwyFoteli[f]}). Stanowisko wolne.");
            return;
        }
    }

    /// <summary>Host: naprawa wszystkiego / nowa misja — wszyscy zdrowi.</summary>
    void RanyLecz()
    {
        bool zmiana = false;
        foreach (var g in siec.Gracze.Values) if (g.Rana != 0) { g.Rana = 0; zmiana = true; }
        siec.LeczRezerwacje();
        if (zmiana) siec.WyslijListe();
    }

    /// <summary>Mnożnik prędkości chodu dla rany.</summary>
    static float ChodRany(int rana) => rana switch { 1 => 0.65f, 2 => 0.35f, >= 3 => 0f, _ => 1f };

    /// <summary>Mój mnożnik chodu: rana i niesiona skrzynka amunicji.</summary>
    float MojChod() => ChodRany(MojaRana()) * (NioseSkrzynke() ? ChodZeSkrzynka : 1f);

    /// <summary>Drżenie rąk rannego: wolne kołysanie wzroku (i promienia klikania), ciężko ranny mocniej.</summary>
    void DrzenieRany(double czas)
    {
        int rana = MojaRana();
        float a = rana == 1 ? 0.006f : rana == 2 ? 0.016f : 0f;
        float ny = a * (Mathf.Sin((float)czas * 1.7f) * 0.6f + Mathf.Sin((float)czas * 4.3f) * 0.4f);
        float np = a * (Mathf.Sin((float)czas * 1.3f + 1f) * 0.6f + Mathf.Sin((float)czas * 3.7f) * 0.4f);
        ja.Yaw += ny - drzenieYaw; ja.Pitch += np - drzeniePitch;
        drzenieYaw = ny; drzeniePitch = np;
    }

    string KomunikatRany() => MojaRana() switch
    {
        1 => "Jesteś RANNY — chodzisz wolniej, ręce drżą.",
        2 => "Jesteś CIĘŻKO RANNY — ledwo chodzisz, ręce mocno drżą, stery słabo.",
        >= 3 => "ZGINĄŁEŚ — możesz tylko patrzeć (F8 / nowa misja przywraca załogę).",
        _ => "",
    };
}
