// Ręce strzelca w wieżyczce. Rękojeści mają czuwak (AN 01-35EE-1, s. 67): puszczone zatrzymują pompę i odcinają spust.
// W grze puszcza je Alt (trzymany): wieżyczka staje, wzrok jest wolny, a LPM klika przełączniki celownikiem na środku ekranu,
// jak przy drążku myszą. Po puszczeniu Altu wzrok wraca na linię luf. Płyty: KokpitWieze.cs, przełączniki: Sim/KabinaWieze.cs.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    const float TolerancjaBlokady = 0.12f;   // rad (7°): tak blisko złożenia muszą stać lufy, żeby weszła blokada (zgadnięte)
    (float Yaw, float Pitch)? rece;          // rękojeści puszczone: wzrok, przy którym lufy stoją
    (float Yaw, float Pitch)? receUjecie;    // zrzuty: rece=yaw,pitch

    /// <summary>Wieżyczka, w której siedzi gracz (BOW/DORSAL/TAIL), albo null.</summary>
    string? MojaWieza()
    {
        int f = MojFotel();
        return f >= 0 && f < KluczeFoteli.Count && BronStanowiska.TryGetValue(KluczeFoteli[f], out var g) && Strzelanie.Wieza(g) ? g : null;
    }

    bool ReceZdjete => rece != null;

    /// <summary>Wzrok, za którym idą lufy, także u innych graczy.</summary>
    (float Yaw, float Pitch) WzrokStrzelca => rece ?? (ja.Yaw, ja.Pitch);

    void KrokRekojesci()
    {
        var g = MojaWieza();
        if (g != null && receUjecie is { } u) { rece = u; return; }
        bool puszcza = g != null && !lornetka && !Zewnatrz && Sprawny() && !hud.MenuWidoczne && Input.IsKeyPressed(Key.Alt);
        if (puszcza && rece == null)
        {
            if (!napedy.TryGetValue(g!, out var np)) return;
            var (az, el) = np.N.Postoj;
            rece = ((float)az + (g == "TAIL" ? Mathf.Pi : 0), Mathf.Clamp((float)el, -1.4f, 1.4f));
        }
        else if (!puszcza && rece is { } w)
        {
            rece = null; przeciagany = -1;
            if (g != null) ObrocPlynnie(w.Yaw, w.Pitch);
        }
    }

    bool ZaworSafe(string g) => Strzelanie.Wieza(g) && sys.K.Poz(Kabina.IWiezy(g, "ZAWOR")) == 0;

    /// <summary>Klawisz R: w wieżyczce wciska gałkę napinania tak, jak stoi zawór; poza tym nowa taśma.</summary>
    void ObslugaKm(string g, Km km)
    {
        if (!km.TrzebaNapiac) { km.Obsluga(); return; }
        int i = Kabina.IWiezy(g, "NAPNIJ");
        UstawElement(i, 1);
        GetTree().CreateTimer(0.25).Timeout += () => UstawElement(i, 0);   // gałka odskakuje
    }

    /// <summary>Gracz wcisnął gałkę napinania albo sięgnął do komory km swojej wieżyczki.</summary>
    void GalkaWiezy(int idx, float v)
    {
        if (v < 0.5f || !Kabina.Def[idx].Id.StartsWith("WZ_") || MojaWieza() is not { } g || !strz.St.TryGetValue(g, out var s) || !s.Moja) return;
        if (idx == Kabina.IWiezy(g, "NAPNIJ"))
        {
            if (s.Km.Czynnosc > 0 || !napedy.TryGetValue(g, out var np)) return;
            if (!np.N.Napnij()) { meldunki.Add((ReceZdjete ? "Za małe ciśnienie, żeby napiąć km. Puść Alt: pompa je podniesie." : "Za małe ciśnienie, żeby napiąć km.", czasGry)); return; }
            bool safe = ZaworSafe(g);
            s.Km.Napnij(safe);
            dzwiek.Efekt(safe ? "wieza_zamek_tyl" : "wieza_napnij", 0.8);
            return;
        }
        for (int l = 0; l < 2; l++)
        {
            if (idx != Kabina.IWiezy(g, l == 0 ? "LUSKA_P" : "LUSKA_L")) continue;
            if (s.Km.WyjmijLuske(l)) dzwiek.Efekt("wieza_luska", 0.8);
            else if (s.Km.Zaciecia[l] == Zaciecie.Luska && s.Km.Czynnosc <= 0) meldunki.Add(("Zamek trzyma łuskę: gałka na SAFE i wciśnij, zamek zostanie z tyłu.", czasGry));
        }
    }

    /// <summary>Lufy stoją w położeniu do startu i wodowania (na wprost, grzbietowa do tyłu; poziomo).</summary>
    bool LufyDoBlokady(string id)
    {
        string g = id.Split('_')[1];
        var (az, el) = katBroni.GetValueOrDefault(g, (Granice[g].AzStop, 0f));
        return Math.Abs(Math.IEEERemainder(az - Granice[g].AzStop, 2 * Math.PI)) < TolerancjaBlokady && Math.Abs(el) < TolerancjaBlokady;
    }
}
