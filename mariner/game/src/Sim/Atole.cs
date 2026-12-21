// Atole Wysp Marshalla (luty 1944): ląd (wysepki), rafy i laguny w układzie świata gry.
// Dane: assets/swiat/atole.bin z tools/swiat/przygotuj_atole.py (Overture Maps / © OpenStreetMap contributors, ODbL).
// Rzut azymutalny równoodległy ze środkiem w kotwicowisku bazy w lagunie Majuro (początek świata: X wschód, Z południe).
//
// Zapytania punktowe (fizyka wody, kontakt z dnem, okręt misji) idą przez kafle 1 km rastrowane leniwie co 5 m
// (ten sam wynik u hosta i klientów, koszt odczytu O(1)). Mapy dla shadera oceanu i obraz radaru robi ten sam rasteryzator.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Mariner.Sim;

public enum RodzajTerenu : byte { Ocean = 0, Laguna = 1, Rafa = 2, Lad = 3 }
public enum StanAtolu : byte { Nieznany = 0, Usa = 1, Japonia = 2 }

public sealed class Atol
{
    public string Nazwa = "";
    public StanAtolu Stan;
    public double X, Z, Promien;   // środek prostokąta otaczającego i pół przekątnej [m]
}

public sealed class PoligonTerenu
{
    public RodzajTerenu Rodzaj;
    public int Atol;
    public float[][] Pierscienie = Array.Empty<float[]>();   // x0, z0, x1, z1, … (pierwszy = obrys, dalej dziury)
    public float MinX, MinZ, MaxX, MaxZ;
}

public static class Atole
{
    public static double Lat0 = 7.1, Lon0 = 171.342;
    public static Atol[] Lista = Array.Empty<Atol>();
    public static PoligonTerenu[] Poligony = Array.Empty<PoligonTerenu>();
    public static (string Nazwa, double X, double Z)[] Wysepki = Array.Empty<(string, double, double)>();
    public static bool Wczytane => Poligony.Length > 0;

    // ---- wysokości (założenia gry, opis w docs/ATOLE.md) ----
    public const double WysLadu = 2.5;       // m n.p.m.: wał plaży i równina wysepki (atole Marshalli 2–3 m)
    public const double WysKoron = 24;       // m: korony palm kokosowych i drzew (Pisonia, Pandanus) — echo radaru, widok
    public const double GlebRafy = 0.4;      // m pod średnim poziomem morza: płaskowyż rafy (odpływ odsłania, przypływ zalewa)

    /// <summary>Wczytuje dane z atole.bin. Wywołać raz (gra: z res://, testy: z pliku).</summary>
    public static void Wczytaj(byte[] dane)
    {
        using var r = new BinaryReader(new MemoryStream(dane));
        if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "ATOL") throw new InvalidDataException("atole.bin: zły nagłówek");
        r.ReadInt32();
        Lat0 = r.ReadSingle(); Lon0 = r.ReadSingle();
        string Tekst() => Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
        var at = new Atol[r.ReadInt32()];
        for (int i = 0; i < at.Length; i++)
            at[i] = new Atol { Nazwa = Tekst(), Stan = (StanAtolu)r.ReadByte(), X = r.ReadSingle(), Z = r.ReadSingle(), Promien = r.ReadSingle() };
        var pol = new PoligonTerenu[r.ReadInt32()];
        for (int i = 0; i < pol.Length; i++)
        {
            var p = new PoligonTerenu { Rodzaj = (RodzajTerenu)(r.ReadByte() switch { 0 => 3, 1 => 2, _ => 1 }), Atol = r.ReadUInt16() };
            p.Pierscienie = new float[r.ReadUInt16()][];
            p.MinX = p.MinZ = float.MaxValue; p.MaxX = p.MaxZ = float.MinValue;
            for (int k = 0; k < p.Pierscienie.Length; k++)
            {
                var a = new float[r.ReadInt32() * 2];
                for (int j = 0; j < a.Length; j++) a[j] = r.ReadSingle();
                p.Pierscienie[k] = a;
                if (k == 0)
                    for (int j = 0; j < a.Length; j += 2)
                    { p.MinX = Math.Min(p.MinX, a[j]); p.MaxX = Math.Max(p.MaxX, a[j]); p.MinZ = Math.Min(p.MinZ, a[j + 1]); p.MaxZ = Math.Max(p.MaxZ, a[j + 1]); }
            }
            pol[i] = p;
        }
        var wy = new (string, double, double)[r.ReadInt32()];
        for (int i = 0; i < wy.Length; i++) wy[i] = (Tekst(), r.ReadSingle(), r.ReadSingle());
        Lista = at; Poligony = pol; Wysepki = wy;
        BudujIndeks();
        lock (kafle) kafle.Clear();
    }

    /// <summary>Bez atoli (sam ocean) — testy po teście atoli.</summary>
    public static void Wyczysc() { Lista = Array.Empty<Atol>(); Poligony = Array.Empty<PoligonTerenu>(); Wysepki = Array.Empty<(string, double, double)>(); indeks.Clear(); lock (kafle) kafle.Clear(); }

    /// <summary>Testy i narzędzia: szuka assets/swiat/atole.bin w górę od katalogu programu.</summary>
    public static bool WczytajZPliku(string? sciezka = null)
    {
        if (sciezka == null)
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            for (int i = 0; i < 8 && d != null; i++, d = d.Parent)
            {
                var p = Path.Combine(d.FullName, "assets", "swiat", "atole.bin");
                if (File.Exists(p)) { sciezka = p; break; }
            }
        }
        if (sciezka == null || !File.Exists(sciezka)) return false;
        Wczytaj(File.ReadAllBytes(sciezka));
        return true;
    }

    // ---------------- rzut ----------------
    const double Rz = 6371008.8;

    /// <summary>Szerokość i długość geograficzna [°] → świat (x wschód, z południe) [m].</summary>
    public static (double X, double Z) ZGeo(double lat, double lon)
    {
        double f0 = Lat0 * Jedn.Deg, l0 = Lon0 * Jedn.Deg, f = lat * Jedn.Deg, l = lon * Jedn.Deg;
        double c = Math.Acos(Math.Clamp(Math.Sin(f0) * Math.Sin(f) + Math.Cos(f0) * Math.Cos(f) * Math.Cos(l - l0), -1, 1));
        double k = c < 1e-12 ? 1 : c / Math.Sin(c);
        double x = Rz * k * Math.Cos(f) * Math.Sin(l - l0);
        double y = Rz * k * (Math.Cos(f0) * Math.Sin(f) - Math.Sin(f0) * Math.Cos(f) * Math.Cos(l - l0));
        return (x, -y);
    }

    /// <summary>Świat → szerokość i długość geograficzna [°] (odwrotność ZGeo).</summary>
    public static (double Lat, double Lon) NaGeo(double x, double z)
    {
        double y = -z, rho = Math.Sqrt(x * x + y * y);
        double f0 = Lat0 * Jedn.Deg, l0 = Lon0 * Jedn.Deg;
        if (rho < 1e-6) return (Lat0, Lon0);
        double c = rho / Rz;
        double f = Math.Asin(Math.Cos(c) * Math.Sin(f0) + y * Math.Sin(c) * Math.Cos(f0) / rho);
        double l = l0 + Math.Atan2(x * Math.Sin(c), rho * Math.Cos(f0) * Math.Cos(c) - y * Math.Sin(f0) * Math.Sin(c));
        return (f / Jedn.Deg, l / Jedn.Deg);
    }

    // ---------------- indeks przestrzenny (komórki 10 km → poligony, których prostokąt je zahacza) ----------------
    const double Komorka = 10000;
    static readonly Dictionary<long, List<int>> indeks = new();
    static long Klucz(int i, int j) => ((long)i << 32) ^ (uint)j;

    static void BudujIndeks()
    {
        indeks.Clear();
        for (int n = 0; n < Poligony.Length; n++)
        {
            var p = Poligony[n];
            int i0 = (int)Math.Floor(p.MinX / Komorka), i1 = (int)Math.Floor(p.MaxX / Komorka);
            int j0 = (int)Math.Floor(p.MinZ / Komorka), j1 = (int)Math.Floor(p.MaxZ / Komorka);
            for (int i = i0; i <= i1; i++)
                for (int j = j0; j <= j1; j++)
                {
                    if (!indeks.TryGetValue(Klucz(i, j), out var l)) indeks[Klucz(i, j)] = l = new List<int>();
                    l.Add(n);
                }
        }
    }

    /// <summary>Poligony, których prostokąt przecina prostokąt [x0,x1]×[z0,z1].</summary>
    public static List<int> PoligonyW(double x0, double z0, double x1, double z1)
    {
        var wynik = new List<int>();
        var byl = new HashSet<int>();
        int i0 = (int)Math.Floor(x0 / Komorka), i1 = (int)Math.Floor(x1 / Komorka);
        int j0 = (int)Math.Floor(z0 / Komorka), j1 = (int)Math.Floor(z1 / Komorka);
        if ((long)(i1 - i0 + 1) * (j1 - j0 + 1) > 40000) { for (int n = 0; n < Poligony.Length; n++) if (Zahacza(n)) wynik.Add(n); return wynik; }
        for (int i = i0; i <= i1; i++)
            for (int j = j0; j <= j1; j++)
                if (indeks.TryGetValue(Klucz(i, j), out var l))
                    foreach (var n in l) if (byl.Add(n) && Zahacza(n)) wynik.Add(n);
        return wynik;
        bool Zahacza(int n) { var p = Poligony[n]; return p.MaxX >= x0 && p.MinX <= x1 && p.MaxZ >= z0 && p.MinZ <= z1; }
    }

    // ---------------- rasteryzacja ----------------
    /// <summary>
    /// Raster rodzajów terenu (RodzajTerenu) w oknie: piksel (i, j) = środek (x0 + (i+0,5)·krok, z0 + (j+0,5)·krok).
    /// Pierwszeństwo: ląd > rafa > laguna > ocean. Krawędzie zbierane do wierszy (koszt ≈ liczba krawędzi + przecięć).
    /// </summary>
    public static byte[] Rasteryzuj(double x0, double z0, double krok, int w, int h)
    {
        var wynik = new byte[w * h];
        if (!Wczytane) return wynik;
        double x1 = x0 + krok * w, z1 = z0 + krok * h;
        var lista = PoligonyW(x0, z0, x1, z1);
        lista.Sort((a, b) => Poligony[a].Rodzaj.CompareTo(Poligony[b].Rodzaj));   // laguna, rafa, ląd — ląd nadpisuje
        var wiersze = new List<float>[h];
        var uzyte = new List<int>();
        foreach (var n in lista)
        {
            var p = Poligony[n];
            byte rodz = (byte)p.Rodzaj;
            uzyte.Clear();
            foreach (var a in p.Pierscienie)
            {
                int m = a.Length / 2;
                for (int k = 0; k < m; k++)
                {
                    double ax = a[2 * k], az = a[2 * k + 1];
                    int k2 = (k + 1) % m;
                    double bx = a[2 * k2], bz = a[2 * k2 + 1];
                    if (az == bz) continue;
                    // wiersze, których środek z leży w [min, max) krawędzi
                    double zmin = Math.Min(az, bz), zmax = Math.Max(az, bz);
                    int j0 = Math.Max(0, (int)Math.Ceiling((zmin - z0) / krok - 0.5));
                    int j1 = Math.Min(h - 1, (int)Math.Ceiling((zmax - z0) / krok - 0.5) - 1);
                    for (int j = j0; j <= j1; j++)
                    {
                        double zc = z0 + (j + 0.5) * krok;
                        double x = ax + (zc - az) * (bx - ax) / (bz - az);
                        var wr = wiersze[j];
                        if (wr == null) wiersze[j] = wr = new List<float>(8);
                        if (wr.Count == 0) uzyte.Add(j);
                        wr.Add((float)((x - x0) / krok - 0.5));
                    }
                }
            }
            foreach (var j in uzyte)
            {
                var wr = wiersze[j];
                wr.Sort();
                for (int q = 0; q + 1 < wr.Count; q += 2)
                {
                    int i0 = Math.Max(0, (int)Math.Ceiling(wr[q])), i1 = Math.Min(w - 1, (int)Math.Floor(wr[q + 1]));
                    int o = j * w;
                    for (int i = i0; i <= i1; i++) if (wynik[o + i] < rodz) wynik[o + i] = rodz;
                }
                wr.Clear();
            }
        }
        return wynik;
    }

    // ---------------- zapytania punktowe (kafle 1 km × 5 m, leniwie) ----------------
    const double KafelM = 1000, KafelKrok = 5;
    const int KafelPx = 200;
    static readonly Dictionary<long, byte[]?> kafle = new();
    static readonly byte[] pusty = Array.Empty<byte>();

    /// <summary>Rodzaj terenu w punkcie świata (rozdzielczość 5 m).</summary>
    public static RodzajTerenu Rodzaj(double x, double z)
    {
        if (!Wczytane) return RodzajTerenu.Ocean;
        int ki = (int)Math.Floor(x / KafelM), kj = (int)Math.Floor(z / KafelM);
        long kl = Klucz(ki, kj);
        byte[]? k;
        lock (kafle)
        {
            if (!kafle.TryGetValue(kl, out k))
            {
                if (kafle.Count > 600) kafle.Clear();   // ok. 24 MB; przelot nad wieloma atolami — zaczyna od nowa
                double x0 = ki * KafelM, z0 = kj * KafelM;
                k = PoligonyW(x0, z0, x0 + KafelM, z0 + KafelM).Count == 0 ? pusty : Rasteryzuj(x0, z0, KafelKrok, KafelPx, KafelPx);
                kafle[kl] = k;
            }
        }
        if (k == null || k.Length == 0) return RodzajTerenu.Ocean;
        int i = Math.Clamp((int)((x - ki * KafelM) / KafelKrok), 0, KafelPx - 1);
        int j = Math.Clamp((int)((z - kj * KafelM) / KafelKrok), 0, KafelPx - 1);
        return (RodzajTerenu)k[j * KafelPx + i];
    }

    /// <summary>Wysokość twardego dna/lądu nad średnim poziomem morza [m] albo null (głęboka woda: ocean, laguna).</summary>
    public static double? WysokoscDna(double x, double z) => Rodzaj(x, z) switch
    {
        RodzajTerenu.Lad => WysLadu,
        RodzajTerenu.Rafa => -GlebRafy,
        _ => null,
    };

    /// <summary>
    /// Tłumienie fali Gerstnera o długości L w danym terenie (te same liczby idą do shadera oceanu):
    /// w lagunie martwa fala oceanu (L ≥ 100 m) prawie znika za rafą, fale wiatrowe są krótsze i niższe (mały rozbieg w lagunie);
    /// na rafie płytko — fala łamie się na krawędzi, za nią zostaje niski, spieniony pas.
    /// </summary>
    public static double Tlumienie(RodzajTerenu r, double dlugoscFali) => r switch
    {
        RodzajTerenu.Laguna => dlugoscFali >= 100 ? 0.05 : dlugoscFali >= 30 ? 0.25 : 0.6,
        RodzajTerenu.Rafa => 0.25,
        RodzajTerenu.Lad => 0.0,
        _ => 1.0,
    };

    /// <summary>Najbliższy atol (po odległości od brzegu prostokąta) i odległość do jego środka [m].</summary>
    public static (Atol? Atol, double Odl) Najblizszy(double x, double z)
    {
        Atol? best = null; double bd = double.MaxValue;
        foreach (var a in Lista)
        {
            double d = Math.Sqrt((a.X - x) * (a.X - x) + (a.Z - z) * (a.Z - z));
            if (d < bd) { bd = d; best = a; }
        }
        return (best, bd);
    }

    /// <summary>Czy odcinek (x0,z0)→(x1,z1) przecina ląd lub rafę (próbki co 50 m) — okręty i ich kurs.</summary>
    public static bool Przeszkoda(double x0, double z0, double x1, double z1)
    {
        double d = Math.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
        int n = Math.Max(1, (int)(d / 50));
        for (int i = 0; i <= n; i++)
        {
            double t = i / (double)n;
            if (Rodzaj(x0 + (x1 - x0) * t, z0 + (z1 - z0) * t) >= RodzajTerenu.Rafa) return true;
        }
        return false;
    }
}
