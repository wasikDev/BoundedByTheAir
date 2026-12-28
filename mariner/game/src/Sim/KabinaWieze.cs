// Przełączniki w trzech wieżyczkach. Źródło: AN 01-35EE-1, s. 67 (dziób), 72 i rys. 61 (grzbiet), 75 (ogon): blokada lądowania,
// MAIN POWER z czerwoną lampką, pompa hydrauliczna, celownik i obwód spustu km; ciśnienie 960–1000 psi.
// Zawór napinania km nad lewym kolanem: FIRE napina, SAFE zostawia zamki z tyłu do usunięcia zacięcia (s. 67; Sim/Km.cs).
// Domyślnie wszystko włączone i odblokowane (założenie gry: strzelec siada do gotowej wieżyczki). Działanie: Systemy.Wieza* niżej,
// model płyt: Gra/KokpitWieze.cs.
namespace Mariner.Sim;

public static partial class Kabina
{
    public static readonly string[] Wieze = { "BOW", "DORSAL", "TAIL" };
    /// <summary>Kolejność, w jakiej załącza je strzelec (instrukcja, s. 67); lampka na końcu nie należy do przygotowania.</summary>
    public static readonly string[] PrzygotowanieWiezy = { "BLOKADA", "ZASIL", "POMPA", "CELOWNIK", "BRON", "ZAWOR" };

    public static int IWiezy(string wieza, string co) => I($"WZ_{wieza}_{co}");

    static void DodajWieze()
    {
        int od = Def.Count;
        foreach (var w in Wieze)
        {
            string n = w switch { "BOW" => "wieżyczka dziobowa", "DORSAL" => "wieżyczka grzbietowa", _ => "wieżyczka ogonowa" };
            P($"WZ_{w}_BLOKADA", $"Blokada do startu i wodowania ({n})", 1, "zablokowana", "odblokowana");
            P($"WZ_{w}_ZASIL", $"MAIN POWER: zasilanie główne ({n})", 1, "OFF", "ON");
            if (w == "BOW") P($"WZ_{w}_POMPA", $"PUMP MOTOR: silnik pompy hydraulicznej ({n})", 1, "wciśnięte — OFF", "WYCIĄGNIĘTE — ON");   // cięgno, AN 01-35ED-1 rys. 58
            else P($"WZ_{w}_POMPA", $"PUMP: silnik pompy hydraulicznej ({n})", 1, "OFF", "ON");
            P($"WZ_{w}_CELOWNIK", $"SIGHT: podświetlenie celownika ({n})", 1, "OFF", "ON");
            P($"WZ_{w}_BRON", $"GUN: obwód spustu km ({n})", 1, "OFF", "ON");
            P($"WZ_{w}_ZAWOR", $"Zawór napinania km ({n})", 1, "SAFE", "FIRE");
            M($"WZ_{w}_NAPNIJ", $"Gałka napinania obu km ({n})");
            M($"WZ_{w}_LUSKA_L", $"Komora lewego km ({n})");
            M($"WZ_{w}_LUSKA_P", $"Komora prawego km ({n})");
            P($"WZ_{w}_LAMPA", $"{(w == "BOW" ? "SPOT" : "DOME")} LIGHT: lampka wieżyczki ({n})", 0, "OFF", "ON");
        }
        for (int i = od; i < Def.Count; i++) Def[i].Stanowisko = "strzelec";
    }
}

public partial class Systemy
{
    bool Wz(string g, string co) => K.W[Kabina.IWiezy(g, co)] > 0.5f;
    static bool Wieza(string g) => g is "BOW" or "DORSAL" or "TAIL";

    /// <summary>Prąd na przełącznikach wieżyczki: sieć samolotu (WiezaZasilana) i MAIN POWER; świeci czerwona lampka.</summary>
    public bool WiezaWlaczona(string g) => WiezaZasilana(g) && (!Wieza(g) || Wz(g, "ZASIL"));
    /// <summary>Wieżyczka może się obracać: zasilanie, pompa, blokada zdjęta.</summary>
    public bool WiezaNapedzana(string g) => WiezaWlaczona(g) && (!Wieza(g) || Wz(g, "POMPA") && Wz(g, "BLOKADA"));
    /// <summary>Pompa ma prąd (przy założonej blokadzie też się kręci).</summary>
    public bool PompaWiezy(string g) => WiezaWlaczona(g) && (!Wieza(g) || Wz(g, "POMPA"));
    public bool SpustWiezy(string g) => WiezaWlaczona(g) && (!Wieza(g) || Wz(g, "BRON"));
    public bool CelownikWiezy(string g) => WiezaWlaczona(g) && (!Wieza(g) || Wz(g, "CELOWNIK"));

    /// <summary>Dlaczego wieżyczka nie działa, do podpisu na ekranie; "" = gotowa. Pierwszy powód w kolejności załączania.</summary>
    public string PrzeszkodaWiezy(string g) => !Wieza(g) ? ""
        : g == "BOW" && !K.Wl(Kabina.I("BOM_JB_WIEZYCZKA")) ? "BRAK PRĄDU: wyłącznik na skrzynce bombardiera"
        : !WiezaZasilana(g) ? "BRAK PRĄDU: przerwany kabel albo obwód u mechanika"
        : !Wz(g, "ZASIL") ? "MAIN POWER wyłączony"
        : !Wz(g, "BLOKADA") ? "wieżyczka zablokowana"
        : !Wz(g, "POMPA") ? "pompa wyłączona"
        : !Wz(g, "BRON") ? "obwód spustu (GUN) wyłączony" : "";

    /// <summary>Strzelec komputerowy: następny przełącznik do przestawienia przed walką, −1 = wieżyczka gotowa.</summary>
    public int DoPrzygotowaniaWiezy(string g)
    {
        if (Wieza(g))
            foreach (var co in Kabina.PrzygotowanieWiezy) if (!Wz(g, co)) return Kabina.IWiezy(g, co);
        return -1;
    }
}
