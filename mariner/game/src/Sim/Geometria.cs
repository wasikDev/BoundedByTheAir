// Geometria samolotu dla fizyki, czytana z PBM3D_geometria.json (tworzy ją tools/models/przygotuj_do_gry.py z bryły modelu).
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mariner.Sim;

public class GeoStacja
{
    [JsonPropertyName("z")] public double Z { get; set; }
    [JsonPropertyName("kil")] public double Kil { get; set; }
    [JsonPropertyName("gora")] public double Gora { get; set; }
    [JsonPropertyName("polszerokosc")] public double[] Polszerokosc { get; set; } = System.Array.Empty<double>();
}

public class GeoKadlub
{
    [JsonPropertyName("krok_z")] public double KrokZ { get; set; }
    [JsonPropertyName("poziomy_nad_kilem")] public double[] Poziomy { get; set; } = System.Array.Empty<double>();
    [JsonPropertyName("stacje")] public List<GeoStacja> Stacje { get; set; } = new();
    [JsonPropertyName("dlugosc")] public double Dlugosc { get; set; }
    [JsonPropertyName("szerokosc_max")] public double SzerokoscMax { get; set; }
}

public class GeoPas
{
    [JsonPropertyName("strona")] public string Strona { get; set; } = "R";
    [JsonPropertyName("nr")] public int Nr { get; set; }
    [JsonPropertyName("x")] public double X { get; set; }
    [JsonPropertyName("szerokosc")] public double Szerokosc { get; set; }
    [JsonPropertyName("cieciwa")] public double Cieciwa { get; set; }
    [JsonPropertyName("c4")] public double[] C4 { get; set; } = new double[3];
    [JsonPropertyName("wznios_deg")] public double WzniosDeg { get; set; }
}

public class GeoSkrzydlo
{
    [JsonPropertyName("rozpietosc")] public double Rozpietosc { get; set; }
    [JsonPropertyName("x_nasady")] public double XNasady { get; set; }
    [JsonPropertyName("pasy")] public List<GeoPas> Pasy { get; set; } = new();
}

public class GeoUsterzenie
{
    [JsonPropertyName("srodek")] public double[] Srodek { get; set; } = new double[3];
    [JsonPropertyName("rozpietosc")] public double Rozpietosc { get; set; }
    [JsonPropertyName("cieciwa")] public double Cieciwa { get; set; }
    [JsonPropertyName("cieciwa_steru")] public double CieciwaSteru { get; set; }
    [JsonPropertyName("x_statecznikow")] public double XStatecznikow { get; set; }
    [JsonPropertyName("wysokosc")] public double Wysokosc { get; set; }
}

public class GeoObrys
{
    [JsonPropertyName("min")] public double[] Min { get; set; } = new double[3];
    [JsonPropertyName("max")] public double[] Max { get; set; } = new double[3];
}

public class GeoSmiglo
{
    [JsonPropertyName("srodek")] public double[] Srodek { get; set; } = new double[3];
    [JsonPropertyName("srednica")] public double Srednica { get; set; }
}

public class GeoWezel
{
    [JsonPropertyName("poczatek")] public double[] Poczatek { get; set; } = new double[3];
    [JsonPropertyName("trojkaty")] public int Trojkaty { get; set; }
    /// <summary>Oś zawiasu w układzie gry (od M05.20); brak = oś X lub Y gry.</summary>
    [JsonPropertyName("os")] public double[]? Os { get; set; }
}

public class Geometria
{
    [JsonPropertyName("zrodlo")] public string Zrodlo { get; set; } = "";
    [JsonPropertyName("kadlub")] public GeoKadlub Kadlub { get; set; } = new();
    [JsonPropertyName("skrzydlo")] public GeoSkrzydlo Skrzydlo { get; set; } = new();
    [JsonPropertyName("usterzenie_poziome")] public GeoUsterzenie UsterzeniePoziome { get; set; } = new();
    [JsonPropertyName("usterzenie_pionowe")] public GeoUsterzenie UsterzeniePionowe { get; set; } = new();
    [JsonPropertyName("plywaki")] public Dictionary<string, GeoObrys> Plywaki { get; set; } = new();
    [JsonPropertyName("smigla")] public Dictionary<string, GeoSmiglo> Smigla { get; set; } = new();
    [JsonPropertyName("siedziska")] public Dictionary<string, double[]> Siedziska { get; set; } = new();   // SEAT_*: punkt biodra x,y,z + kierunek [°] (od M05.24)
    [JsonPropertyName("stanowiska")] public Dictionary<string, double[]> Stanowiska { get; set; } = new();   // punkty oczu ST_* (od M05.17)
    [JsonPropertyName("bron")] public Dictionary<string, double[]> Bron { get; set; } = new();          // osie obrotu km i włazów (WIEZ_*, WLAZ_*, od M05.28)
    [JsonPropertyName("wezly")] public Dictionary<string, GeoWezel> Wezly { get; set; } = new();
    [JsonPropertyName("wnetrze")] public GeoWnetrze Wnetrze { get; set; } = new();   // podłogi, grodzie, szerokość wnętrza (od M05.23)
    [JsonPropertyName("przedzialy")] public Dictionary<string, double[]> Przedzialy { get; set; } = new();   // CMP_P1..P5: stacje od–do, m od nosa (od M05.23)

    public static Geometria Wczytaj(string json) => JsonSerializer.Deserialize<Geometria>(json)!;

    public static W3 V(double[] a) => new(a[0], a[1], a[2]);
}
