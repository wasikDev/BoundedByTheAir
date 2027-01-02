// Kuchnia, część gracza (od 2026-12-26): klik w pusty imbryk nalewa wodę i sypie kawę, w pusty garnek otwiera puszki, pokrętłem włącza się palnik,
// a gdy gotowe, klik nalewa kubek (najwyżej dwa naraz). R podaje temu, na kogo się patrzy, a gdy nikogo nie ma obok, zjada się samemu.
// Naczynia liczy host (Sim/Kuchnia.cs), skutki są w Sim/Prowiant.cs, kto co niesie, idzie w liście graczy. Zgadnięte: zasięgi i dyżur bota.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    const int PolZjedz = 10, PolCzestujBota = 1000;      // argument PolKuchnia; 0–2 = klik (imbryk, garnek, racje), ujemny = numer częstowanego gracza
    const float ZasiegPodania = 1.7f;
    const double GoraceWReku = 240, DyzurPierwszy = 480, DyzurCo = 2400;   // s
    static readonly Vector3 SrodekKuchni = new(0.3f, 0.75f, 4.6f);
    static readonly string[] ElKuchni = { "KU_IMBRYK", "KU_GARNEK", "KU_RACJE" };

    int kuchniaTest;
    double dyzurCzas, dyzurOstatnio = -DyzurCo; bool dyzurParzy;
    Node3D? prowiantWRekach; Prowiant prowiantPokazany; double pijeO = -10;

    int MojePorcje() => siec.Gracze.TryGetValue(siec.MojeId, out var g) ? g.Porcji : 0;
    Prowiant MojProwiant() => siec.Gracze.TryGetValue(siec.MojeId, out var g) && g.Porcji > 0 ? g.WReku : Prowiant.Nic;

    static bool WKuchni(Vector3 p, float luz) => p.Y is > 0.2f and < 1.6f && Mathf.Abs(p.X - SrodekKuchni.X) < 1.6f + luz && Mathf.Abs(p.Z - SrodekKuchni.Z) < 1.6f + luz;

    // ---------------- u siebie ----------------
    /// <summary>Dopisek w dymku nad kursorem: co jest w naczyniu.</summary>
    string OpisKuchni(int el)
    {
        if (el < 0 || ostatniaTel is not { } t || t.Length < Tel.Ile) return "";
        int i = Array.IndexOf(ElKuchni, Kabina.Def[el].Id);
        return i < 0 ? "" : i == 2 ? t[Tel.KuRacje] > 0 ? $"zostało {t[Tel.KuRacje]:F0} — kliknij: weź" : "pusto" : Kuchnia.Opis(i, t[Tel.KuStan0 + i], t[Tel.KuTemp0 + i]);
    }

    /// <summary>Klik w naczynie albo racje. True = to był element kuchni i sprawa załatwiona.</summary>
    bool KlikKuchni(string id, MouseButton guzik)
    {
        int i = Array.IndexOf(ElKuchni, id);
        if (i < 0) return false;
        if (guzik != MouseButton.Left || ostatniaTel is not { } t || t.Length < Tel.Ile) return true;
        bool bierze = i == 2 ? t[Tel.KuRacje] > 0 : Kuchnia.Rozpakuj(t[Tel.KuStan0 + i]).Stan == StanGarnka.Gotowe;
        if (i == 2 && !bierze) return true;
        if (bierze && NioseSkrzynke()) { meldunki.Add(("Masz w rękach skrzynkę amunicji.", czasGry)); return true; }
        if (bierze && MojePorcje() > 0 && ((int)MojProwiant() != i + 1 || MojePorcje() >= ProwiantOpis.NaRaz)) { meldunki.Add(("Masz pełne ręce. Podaj komuś albo zjedz (R).", czasGry)); return true; }
        siec.WyslijPolecenie(Siec.PolKuchnia, i);
        if (i == 0 && bierze || i < 2 && Kuchnia.Rozpakuj(t[Tel.KuStan0 + i]).Stan == StanGarnka.Pusty) dzwiek.Efekt("kuchnia_nalewanie", 0.6);
        return true;
    }

    /// <summary>Kogo mogę poczęstować: najbliższy środka spojrzenia, człowiek albo bot.</summary>
    InfoGracza? DoPoczestowania()
    {
        InfoGracza? cel = null; float naj = 0.55f;
        var patrze = new Vector3(-Mathf.Sin((float)ja.Yaw), 0, -Mathf.Cos((float)ja.Yaw));
        void Sprawdz(InfoGracza g)
        {
            if (g.Id == siec.MojeId || !g.Zdr.Sprawny || g.Fotel < 0 && g.Postawa != 0) return;
            var d = Tulow(g) - ja.Poz;
            if (d.Y is < -0.6f or > 1.8f) return;
            d.Y = 0;
            if (d.Length() > ZasiegPodania) return;
            float k = d.Length() < 0.3f ? 1 : d.Normalized().Dot(patrze);
            if (k > naj) { naj = k; cel = g; }
        }
        foreach (var g in siec.Gracze.Values) Sprawdz(g);
        foreach (var b in siec.Boty.Values) if (b.Sprawny) Sprawdz(b);
        return cel;
    }

    /// <summary>Każdy u siebie, w kroku fizyki, po AmunicjaLokalna: R z kubkiem w ręku.</summary>
    void KuchniaLokalna()
    {
        var p = MojProwiant();
        if (p == Prowiant.Nic || MojFotel() >= 0 || Zewnatrz || !Sprawny() || postawa.S != PostawaZalogi.Stan.Stoi) return;
        var komu = DoPoczestowania();
        string ile = $"{MojePorcje()} × {ProwiantOpis.Rzecz[(int)p]}";
        hud.AmunicjaOpis = komu != null ? $"R — podaj {ProwiantOpis.Co[(int)p]}: {KtoTo(komu)}   ·   niesiesz {ile}" : $"R — {(p == Prowiant.Kawa ? "wypij" : "zjedz")}   ·   niesiesz {ile}, podejdź do kogoś, żeby podać";
        if (hud.Pisze || hud.MenuWidoczne || !Input.IsActionJustPressed("km_obsluga")) return;
        if (komu == null) pijeO = czasGry;
        siec.WyslijPolecenie(Siec.PolKuchnia, komu == null ? PolZjedz : komu.Id < 0 ? PolCzestujBota + komu.Fotel : -(int)komu.Id);
    }

    static string KtoTo(InfoGracza g) => g.Id < 0 && g.Fotel >= 0 && g.Fotel < NazwyFoteli.Count ? NazwyFoteli[g.Fotel] : g.Nazwa;

    // ---------------- host ----------------
    void PolecenieKuchni(long kto, int arg)
    {
        if (!siec.Gracze.TryGetValue(kto, out var g) || !g.Sprawny || g.Fotel >= 0) return;
        var ku = sys.Kuchnia;
        if (arg is >= 0 and <= 2)
        {
            if (!WKuchni(g.Poz, 0.5f)) return;
            if (arg < 2 && ku.Naczynia[arg] is var n && n.Stan is StanGarnka.Pusty or StanGarnka.Przypalone)
            {
                if (n.Stan == StanGarnka.Przypalone) n.Oproznij(); else n.Nastaw(Math.Min(sys.TempKabiny, 20));
                return;
            }
            var p = (Prowiant)(arg + 1);
            if (g.Niesie || g.Porcji > 0 && (g.WReku != p || g.Porcji >= ProwiantOpis.NaRaz)) return;
            bool gorace = arg < 2 && ku.Naczynia[arg].Temp > Kuchnia.Goraca;
            if (arg == 2) { if (ku.Racje <= 0) return; ku.Racje--; }
            else if (!ku.Nalej(arg)) return;
            g.WReku = p; g.Porcji++; g.NalaneO = gorace ? sys.Zegar : double.NegativeInfinity;
        }
        else
        {
            if (g.Porcji == 0) return;
            bool gorace = Math.Abs(sys.Zegar - g.NalaneO) < GoraceWReku; var p = g.WReku;
            if (arg == PolZjedz) Zjada(g, p, gorace);
            else if (arg >= PolCzestujBota)
            {
                if (!siec.Boty.TryGetValue(arg - PolCzestujBota, out var b) || !b.Sprawny || !Dosiega(g, b)) return;
                string? mowi = boty.Emocje.Poczestuj(KluczeFoteli[arg - PolCzestujBota], p, gorace);
                siec.WyslijMeldunek($"{EmocjeZalogi.Mowca(KluczeFoteli[arg - PolCzestujBota])}: {mowi ?? "dzięki, już mam dość."}");
                if (mowi == null) return;
            }
            else
            {
                if (!siec.Gracze.TryGetValue(-(long)arg, out var b) || b.Id == kto || !b.Zdr.Sprawny || !Dosiega(g, b)) return;
                Zjada(b, p, gorace);
                siec.WyslijMeldunek($"{g.Nazwa} podaje {ProwiantOpis.Co[(int)p]}: {b.Nazwa}.");
            }
            g.Porcji--;
        }
        siec.WyslijListe();
    }

    void Zjada(InfoGracza g, Prowiant p, bool gorace) { if (g.Zdr.Zjedz(p, gorace, sys.Zegar)) boty.Emocje.Pokrzep(g.Id, p); }

    /// <summary>Host, co krok: kto siada z kubkiem, wypija; kto upada, rozlewa. Gdy załoga ma boty, a w kuchni nie ma ludzi, bot co jakiś czas parzy kawę.</summary>
    void KuchniaHost(double dt)
    {
        bool zmiana = false, ktosWKuchni = false;
        foreach (var g in siec.Gracze.Values)
        {
            if (g.Fotel < 0 && g.Postawa == 0 && WKuchni(g.Poz, 0)) ktosWKuchni = true;
            if (g.Porcji == 0) continue;
            if (g.Zdr.Sprawny && g.Fotel >= 0) Zjada(g, g.WReku, Math.Abs(sys.Zegar - g.NalaneO) < GoraceWReku);
            else if (g.Zdr.Sprawny && g.Postawa == 0) continue;
            else if (g.WReku != Prowiant.Czekolada) siec.WyslijMeldunek($"{g.Nazwa} — {(g.WReku == Prowiant.Kawa ? "kawa rozlana" : "gulasz na podłodze")}.");
            else if (g.Zdr.Sprawny) continue;
            g.Porcji = 0; zmiana = true;
        }
        if (zmiana) siec.WyslijListe();
        if (kuchniaTest > 0)
        {
            for (int i = 0; i < 2; i++)
            {
                var g = sys.Kuchnia.Naczynia[i]; sys.Kuchnia.Zar[i] = i == 0 ? 1 : 0.6; sys.K.Ustaw(Kabina.I($"KU_PALNIK_{i + 1}"), 3 - i);
                if (g.Stan == StanGarnka.Pusty) { g.Nastaw(99); g.Stan = StanGarnka.Gotowe; }
            }
            if (kuchniaTest > 1 && siec.Gracze.TryGetValue(siec.MojeId, out var ja_)) { ja_.WReku = (Prowiant)(kuchniaTest - 1); ja_.Porcji = 1; }
        }

        dyzurCzas += dt;
        var n = sys.Kuchnia.Naczynia[Kuchnia.Imbryk]; int palnik = Kabina.I("KU_PALNIK_1");
        if (ktosWKuchni) { dyzurParzy = false; return; }
        if (dyzurParzy)
        {
            if (n.Stan == StanGarnka.Grzeje) return;
            sys.K.Ustaw(palnik, n.Stan == StanGarnka.Gotowe ? 1 : 0); dyzurParzy = false;
        }
        else if (boty.Aktywne.Count > 0 && n.Stan == StanGarnka.Pusty && sys.K.Poz(palnik) == 0 && dyzurCzas > DyzurPierwszy && dyzurCzas - dyzurOstatnio > DyzurCo)
        {
            dyzurOstatnio = dyzurCzas; dyzurParzy = true;
            n.Nastaw(Math.Min(sys.TempKabiny, 20)); sys.K.Ustaw(palnik, 2);
        }
    }

    /// <summary>Nowy lot (u każdego): nikt nic nie niesie; kuchnię czyści Systemy.</summary>
    void ResetKuchni()
    {
        foreach (var g in siec.Gracze.Values) g.Porcji = 0;
        dyzurCzas = 0; dyzurOstatnio = -DyzurCo; dyzurParzy = false;
    }

    // ---------------- wygląd ----------------
    /// <summary>Co klatkę: kubek w prawej dłoni gracza i postaci; przy piciu podnosi się do ust.</summary>
    void KuchniaWidok()
    {
        var moj = MojFotel() < 0 && !Zewnatrz ? MojProwiant() : Prowiant.Nic;
        double pije = czasGry - pijeO; bool lyk = pije is >= 0 and < 1.6;
        if (moj == Prowiant.Nic && lyk) moj = prowiantPokazany;      // ostatnia porcja znika z listy, zanim ręka ją opuści
        if (moj != prowiantPokazany)
        {
            prowiantWRekach?.QueueFree(); prowiantWRekach = null; prowiantPokazany = moj;
            if (moj != Prowiant.Nic && (prowiantWRekach = Kokpit.NowyProwiant(moj)) != null) kamera.AddChild(prowiantWRekach);
        }
        if (prowiantWRekach != null)
        {
            float k = lyk ? Mathf.Sin(Mathf.Pi * (float)(pije / 1.6)) : 0; k = Mathf.SmoothStep(0, 0.7f, k);
            float krok = 0.006f * Mathf.Sin((float)czasGry * 1.7f);
            prowiantWRekach.Position = new Vector3(0.20f, -0.25f + krok, -0.42f).Lerp(new Vector3(0.02f, -0.15f, -0.20f), k);
            prowiantWRekach.Rotation = new Vector3(0.9f * k, moj == Prowiant.Kawa ? -0.9f : 0.2f, 0);
        }
        foreach (var (id, a) in awatary) ProwiantAwatara(a, siec.Gracze.TryGetValue(id, out var g) && g.Porcji > 0 && g.Fotel < 0 ? g.WReku : Prowiant.Nic);
    }

    static void ProwiantAwatara(Node3D a, Prowiant p)
    {
        if (a.GetNodeOrNull<Node3D>("Biodra") is not { } bi) return;
        var n = bi.GetNodeOrNull<Node3D>("Prowiant");
        if (n != null && (p == Prowiant.Nic || (int)n.GetMeta("co") != (int)p)) { bi.RemoveChild(n); n.QueueFree(); n = null; }
        if (p == Prowiant.Nic) return;
        if (n == null)
        {
            if (Kokpit.NowyProwiant(p) is not { } nowy) return;
            nowy.Name = "Prowiant"; nowy.SetMeta("co", (int)p); nowy.Position = new Vector3(0.20f, 0.16f, -0.36f); bi.AddChild(nowy);
        }
        if (bi.GetNodeOrNull<Node3D>("RekaP") is { } r) r.Rotation = new Vector3(0.95f, 0, 0);
    }
}
