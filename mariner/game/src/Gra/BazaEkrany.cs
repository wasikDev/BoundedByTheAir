// Tablice i mapy we wnętrzach bazy: każda pokazuje prawdziwy stan gry, więc do każdego budynku jest po co wejść.
// LAGUNA i PORT (biuro kapitana portu), ZALOGA i DZIENNIK (barak załogi), WYNIKI (mesa), METEO i WIATRY (barak meteo), RATUNEK (spadochroniarnia).
// Nazwa węzła w BAZA.glb = nazwa tablicy. Rysunek powstaje w SubViewport i tylko wtedy, gdy coś się zmieniło, a gracz jest blisko.
// ZGADNIĘTE: układ i styl tablic, izobary na mapie pogody (rysunek, nie obliczenie).
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

/// <summary>To, co tablice wiedzą o grze; składa Gra.DaneTablic co sekundę, gdy gracz jest w bazie.</summary>
public class DaneBazy
{
    public List<(string Stanowisko, string Kto, bool Gracz)> Zaloga = new();
    public string NaLadzie = "";
    public W3 Samolot; public double KursSamolotu; public string StanSamolotu = "", StanMotorowki = "";
    public double Zegar; public float Nam, Km;
    public List<WpisLotu> Dziennik = new();
}

public partial class EkranBazy : Control
{
    public static readonly Dictionary<string, Vector2I> Rozmiary = new()
    {
        ["LAGUNA"] = new(1536, 1024), ["PORT"] = new(1160, 920), ["ZALOGA"] = new(1104, 832), ["DZIENNIK"] = new(1104, 832),
        ["WYNIKI"] = new(1040, 928), ["METEO"] = new(1520, 1040), ["WIATRY"] = new(1024, 1024), ["RATUNEK"] = new(1400, 1056),
    };
    public string Ktory = ""; public DaneBazy D = new();
    static readonly Color Papier = new(0.80f, 0.77f, 0.66f), Tusz = new(0.14f, 0.15f, 0.17f), Czerw = new(0.68f, 0.10f, 0.08f), Nieb = new(0.12f, 0.24f, 0.50f), Kreda = new(0.86f, 0.87f, 0.82f), Zolta = new(0.92f, 0.83f, 0.45f), Przygas = new(0.60f, 0.62f, 0.58f);
    Font font = null!;
    public override void _Ready() => font = new SystemFont { FontNames = new[] { "Courier New", "Courier Prime", "Nimbus Mono PS", "Liberation Mono", "DejaVu Sans Mono", "monospace" }, FontWeight = 700 };

    /// <summary>Opis tego, co jest narysowane: gdy się nie zmienił, tablica nie rysuje się drugi raz.</summary>
    public string Stan()
    {
        int g = (int)(D.Zegar / 3600), m = (int)(D.Zegar / 300);
        return Ktory switch
        {
            "LAGUNA" => $"{D.Samolot.X / 25:0};{D.Samolot.Z / 25:0};{D.KursSamolotu / 5:0};{Pogoda.WiatrZ / 5:0};{tlo != null}",
            "PORT" => $"{D.StanSamolotu};{D.StanMotorowki};{m};{D.Samolot.Dl / 100:0}",
            "ZALOGA" => string.Join(";", D.Zaloga) + D.NaLadzie,
            "DZIENNIK" or "WYNIKI" => $"{D.Dziennik.Count}",
            "METEO" => $"{(int)Pogoda.Cel};{Pogoda.WTrakcieZmiany};{Pogoda.FrontOdl / 2000:0};{m / 6};{Pogoda.WiatrZ / 5:0}",
            "WIATRY" => $"{g};{(int)Pogoda.Cel};{Pogoda.Ziarno}",
            _ => "",
        };
    }

    float Szer(string t, int r) => font.GetStringSize(t, HorizontalAlignment.Left, -1, r).X;
    void T(float x, float y, string t, int r, Color k) => DrawString(font, new Vector2(x, y), t, HorizontalAlignment.Left, -1, r, k);
    void Ts(float x, float y, string t, int r, Color k) => T(x - Szer(t, r) / 2, y, t, r, k);
    void Tp(float x, float y, string t, int r, Color k) => T(x - Szer(t, r), y, t, r, k);
    static string Skroc(string s, int n) => s.Length <= n ? s : s[..(n - 1)] + ".";
    static string Godz(double s) => $"{(int)(s / 3600) % 24:00}{(int)(s / 60) % 60:00}";

    void Tablica(string tytul)
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.075f, 0.09f, 0.08f));
        var los = new RandomNumberGenerator { Seed = (ulong)Ktory.Length * 31 + Ktory[0] };
        for (int i = 0; i < 70; i++) { var p = new Vector2(los.RandfRange(0, Size.X), los.RandfRange(0, Size.Y)); DrawLine(p, p + new Vector2(los.RandfRange(80, 260), los.RandfRange(-30, 30)), new Color(0.75f, 0.78f, 0.74f, 0.022f), los.RandfRange(20, 60)); }
        T(48, 86, tytul, 58, Kreda); DrawLine(new Vector2(46, 106), new Vector2(60 + Szer(tytul, 58), 102), Kreda, 4, true);
    }
    void Arkusz(string tytul)
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Papier);
        foreach (float u in new[] { 0.33f, 0.66f }) DrawLine(new Vector2(Size.X * u, 0), new Vector2(Size.X * u, Size.Y), new Color(1, 1, 1, 0.12f), 5);
        DrawLine(new Vector2(0, Size.Y / 2), new Vector2(Size.X, Size.Y / 2), new Color(0, 0, 0, 0.06f), 5);
        DrawRect(new Rect2(18, 18, Size.X - 36, Size.Y - 36), Tusz, false, 3); T(44, 78, tytul, 46, Tusz); DrawLine(new Vector2(18, 100), new Vector2(Size.X - 18, 100), Tusz, 3);
    }

    public override void _Draw()
    {
        switch (Ktory)
        {
            case "LAGUNA": Laguna_(); break; case "PORT": Port(); break; case "ZALOGA": Zaloga(); break; case "DZIENNIK": Dziennik(); break;
            case "WYNIKI": Wyniki(); break; case "METEO": Meteo(); break; case "WIATRY": Wiatry(); break; case "RATUNEK": Ratunek(); break;
        }
    }

    // ---------------- biuro kapitana portu ----------------
    const float MSrX = -700, MSrZ = 560, MNaPx = 2.05f;   // środek mapy (układ bazy) i metry na piksel
    static ImageTexture? tlo; static Task<byte[]>? tloZad; const int TloW = 192, TloH = 128;
    Vector2 L(double x, double z) => Size / 2 + new Vector2((float)(x - MSrX), (float)(z - MSrZ)) / MNaPx;

    /// <summary>Dno i ląd z prawdziwego terenu atolu, liczone raz w tle.</summary>
    static void Tlo()
    {
        if (tlo != null || !BazaLadowa.Jest) return;
        tloZad ??= Task.Run(() =>
        {
            var b = new byte[TloW * TloH * 3]; float kr = Rozmiary["LAGUNA"].X * MNaPx / TloW;
            for (int j = 0; j < TloH; j++) for (int i = 0; i < TloW; i++)
            {
                double x = MSrX + (i + .5 - TloW / 2) * kr + BazaLadowa.Poczatek.X, z = MSrZ + (j + .5 - TloH / 2) * kr + BazaLadowa.Poczatek.Z;
                double h = Atole.WysokoscDna(x, z) ?? -30;
                var k = h > 0.3 ? new Color(0.64f, 0.54f, 0.33f) : new Color(0.62f, 0.72f, 0.72f).Lerp(new Color(0.74f, 0.77f, 0.64f), Mathf.Clamp((float)(h + 9) / 8, 0, 1));
                int n = (j * TloW + i) * 3; b[n] = (byte)k.R8; b[n + 1] = (byte)k.G8; b[n + 2] = (byte)k.B8;
            }
            return b;
        });
        if (tloZad.IsCompletedSuccessfully) tlo = ImageTexture.CreateFromImage(Image.CreateFromData(TloW, TloH, false, Image.Format.Rgb8, tloZad.Result));
    }
    public void Przygotuj() { if (Ktory == "LAGUNA") Tlo(); }

    void Laguna_()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.62f, 0.72f, 0.72f)); if (tlo != null) DrawTextureRect(tlo, new Rect2(Vector2.Zero, Size), false);
        for (int i = -3; i <= 3; i++) { float x = L(i * 926, 0).X, y = L(0, i * 926).Y; DrawLine(new Vector2(x, 0), new Vector2(x, Size.Y), new Color(Tusz, 0.22f), 1.5f); DrawLine(new Vector2(0, y), new Vector2(Size.X, y), new Color(Tusz, 0.22f), 1.5f); }   // siatka co pół mili morskiej
        double wz = Pogoda.WiatrZ;
        void Kadlub(double x, double z, double od, double dl, float sz, Color k, string nazwa, Vector2 podpis)
        {   // dziób na boi, rufa z wiatrem
            var a = L(x, z); var c = Laguna.Kierunek(wz + od); var e = L(x - c.X * dl, z - c.Z * dl); var n = (e - a).Normalized(); var b = new Vector2(-n.Y, n.X) * sz;
            DrawColoredPolygon(new[] { a, a + n * sz * 2.4f + b, e + b * .8f, e - b * .8f, a + n * sz * 2.4f - b }, k); T(a.X + podpis.X, a.Y + podpis.Y, nazwa, 25, Tusz);
        }
        void Samolot(Vector2 p, double kurs, float s, Color k)
        {
            var c = Laguna.Kierunek(kurs); var f = new Vector2((float)c.X, (float)c.Z); var b = new Vector2(-f.Y, f.X);
            DrawLine(p + f * s, p - f * s, k, s * .34f, true); DrawLine(p + b * s * 1.25f + f * s * .25f, p - b * s * 1.25f + f * s * .25f, k, s * .30f, true); DrawLine(p - f * s * .9f + b * s * .5f, p - f * s * .9f - b * s * .5f, k, s * .24f, true);
        }
        int nr = 0; foreach (var (x, z, o, _) in Laguna.Dd) Kadlub(x, z, o, Laguna.DlDd, 7, new Color(0.24f, 0.30f, 0.38f), $"DD {++nr}", new Vector2(14, -14));
        foreach (var (x, z, o) in Laguna.Pbm) Samolot(L(x, z), wz + o, 13, new Color(0.24f, 0.30f, 0.38f));
        var tp = BazaLadowa.Lokalnie(new W3(Misja.PozTenderaX, 0, Misja.PozTenderaZ)); var tn = Laguna.Kierunek(70) * 66; DrawLine(L(tp.X + tn.X, tp.Z + tn.Z), L(tp.X - tn.X, tp.Z - tn.Z), Nieb, 17); T(L(tp.X, tp.Z).X + 42, L(tp.X, tp.Z).Y + 10, "TENDER", 27, Nieb);
        // molo, baza
        DrawLine(L(-85, 60), L(62, 60), Tusz, 6); foreach (var (x, z) in new[] { (84f, 40f), (44, 32), (106, 60), (106, -10), (106, -22), (106, -34) }) DrawRect(new Rect2(L(x, z) - new Vector2(4, 3), new Vector2(8, 6)), Tusz); T(L(-85, 60).X - 30, L(-85, 60).Y - 16, "MOLO", 27, Tusz);
        // droga motorówki i nasz samolot
        var s = L(D.Samolot.X, D.Samolot.Z); var ram = new Rect2(60, 150, Size.X - 120, Size.Y - 230); bool tu = ram.HasPoint(s);
        if (tu && D.StanSamolotu != "W LOCIE")
        {
            var kier = Laguna.Kierunek(D.KursSamolotu); var r = new Rejs(wz, new W3(D.Samolot.X, 0, D.Samolot.Z), D.KursSamolotu);
            if (r.Wolna) for (int i = 6; i < r.Droga.Count; i += 6) if (i / 6 % 2 == 0) DrawLine(L(r.Droga[i - 6].X, r.Droga[i - 6].Z), L(r.Droga[i].X, r.Droga[i].Z), Czerw, 4, true);
        }
        if (!tu) s = s.Clamp(ram.Position, ram.End);
        DrawCircle(s, 40, new Color(Papier, 0.55f)); DrawArc(s, 40, 0, Mathf.Tau, 40, Czerw, 4, true); Samolot(s, D.KursSamolotu, 21, Czerw);
        string op = tu ? "NASZ PBM" : $"NASZ PBM {D.Samolot.Dl / 1852:F0} Mm"; float px = s.X > Size.X - 420 ? s.X - 56 - Szer(op, 32) : s.X + 52; DrawRect(new Rect2(px - 8, s.Y - 30, Szer(op, 32) + 16, 42), new Color(Papier, 0.85f)); T(px, s.Y + 2, op, 32, Czerw);
        // wiatr, podziałka, tytuł
        DrawRect(new Rect2(26, 26, 700, 96), Papier); DrawRect(new Rect2(26, 26, 700, 96), Tusz, false, 3); T(46, 70, "KOTWICOWISKO  DARRIT", 42, Tusz); T(46, 106, "czerwone: nasz samolot i droga łodzi", 28, Czerw);
        var w = new Vector2(Size.X - 130, 140); var kw = Laguna.Kierunek(wz); var fw = new Vector2(-(float)kw.X, -(float)kw.Z); DrawCircle(w, 92, new Color(Papier, 0.9f)); DrawArc(w, 92, 0, Mathf.Tau, 60, Tusz, 3, true); Ts(w.X, w.Y - 62, "N", 28, Tusz);
        DrawLine(w - fw * 56, w + fw * 56, Nieb, 7, true); var bw = new Vector2(-fw.Y, fw.X); DrawColoredPolygon(new[] { w + fw * 66, w + fw * 34 + bw * 17, w + fw * 34 - bw * 17 }, Nieb); Ts(w.X, w.Y + 122, $"{wz:000}° {Pogoda.WiatrKt:F0} kt", 30, Nieb);
        float mm = 926 / MNaPx; DrawRect(new Rect2(26, Size.Y - 84, mm + 60, 62), Papier); DrawLine(new Vector2(46, Size.Y - 38), new Vector2(46 + mm, Size.Y - 38), Tusz, 5); T(46, Size.Y - 50, "PÓŁ MILI MORSKIEJ", 26, Tusz);
        DrawRect(new Rect2(3, 3, Size.X - 6, Size.Y - 6), Tusz, false, 6);
    }

    void Port()
    {
        Tablica("RUCH W PORCIE"); Tp(Size.X - 50, 86, $"godz. {Godz(D.Zegar)}", 44, Kreda); float y = 178;
        void W(string a, string b, Color k) { T(50, y, a, 40, k); Tp(Size.X - 50, y, b, 40, k); y += 60; }
        W("NASZ PBM-3D", D.StanSamolotu, Zolta); W("  od mola", $"{D.Samolot.Dl / 1852:F1} Mm", Zolta); W("MOTORÓWKA", D.StanMotorowki, Kreda); y += 10;
        DrawLine(new Vector2(50, y - 46), new Vector2(Size.X - 50, y - 48), Przygas, 3, true); y += 8;
        W($"NISZCZYCIELE ({Laguna.Dd.Length})", "NA KOTWICY", Kreda); W($"PBM INNYCH ZAŁÓG ({Laguna.Pbm.Length})", "NA BOJACH", Kreda); W("TENDER", "NA KOTWICY", Kreda); y += 10;
        DrawLine(new Vector2(50, y - 46), new Vector2(Size.X - 50, y - 48), Przygas, 3, true); y += 8;
        W("WIATR", $"{Pogoda.WiatrZ:000}°  {Pogoda.WiatrKt:F0} kt", Kreda); W("START I WODOWANIE", $"kurs {(Math.Round(Pogoda.WiatrZ / 10) * 10 + 359) % 360 + 1:000}°", Zolta);
        T(50, Size.Y - 42, "Rozbieg pod wiatr, z dala od okrętów na mapie.", 32, Przygas);
    }

    // ---------------- barak załogi, mesa ----------------
    void Zaloga()
    {
        Tablica("ZAŁOGA"); float kr = Math.Min(54, (Size.Y - 240) / Math.Max(1, D.Zaloga.Count)), y = 168; int r = (int)Math.Min(38, kr * .78f);
        foreach (var (st, kto, gracz) in D.Zaloga) { T(50, y, Skroc(st, 26), r, Kreda); Tp(Size.X - 50, y, Skroc(kto, 18), r, gracz ? Zolta : Przygas); y += kr; }
        T(50, Size.Y - 40, D.NaLadzie == "" ? "Cała załoga na pokładzie." : Skroc("Na lądzie: " + D.NaLadzie, 46), 32, Kreda);
    }

    void Dziennik()
    {
        Arkusz("DZIENNIK LOTÓW"); float y = 142; float[] x = { 40, 200, 420, 560, 830 };
        string[] h = { "DATA", "SEKTOR", "CZAS", "OKRĘT", "OCENA" }; for (int i = 0; i < 5; i++) T(x[i], y, h[i], 27, Nieb);
        DrawLine(new Vector2(18, y + 14), new Vector2(Size.X - 18, y + 14), Tusz, 2); y += 58;
        for (int i = 0; i < 11; i++) DrawLine(new Vector2(18, y + 14 + i * 56), new Vector2(Size.X - 18, y + 14 + i * 56), new Color(Nieb, 0.30f), 1.5f);
        for (int i = 0; i < 11 && i < D.Dziennik.Count; i++, y += 56)
        {
            var w = D.Dziennik[^(i + 1)]; string[] t = { w.Data, $"{w.Nam:000}°/{w.Km / 1.852:F0}", w.Minuty < 0 ? "—" : $"{w.Minuty / 60}:{w.Minuty % 60:00}", WpisLotu.Wynik(w.Atak, w.Kontakt), RaportMisji.Slownie((RaportMisji.Ocena)w.Ocena).ToLowerInvariant() };
            for (int k = 0; k < 5; k++) T(x[k], y, t[k], k == 4 ? 26 : 29, w.Stracony && k == 4 ? Czerw : Tusz);
        }
        if (D.Dziennik.Count == 0) { T(60, 330, "Jeszcze nie ma tu żadnego lotu.", 38, Tusz); T(60, 386, "Pierwszy wpis po powrocie z misji.", 38, Tusz); }
    }

    void Wyniki()
    {
        Tablica("NASZE WYNIKI"); int loty = D.Dziennik.Count, min = 0, zat = 0, usz = 0, kon = 0, b = 0, bt = 0, tz = 0, tt = 0, zab = 0, ran = 0, str = 0, naj = 0;
        foreach (var w in D.Dziennik) { min += Math.Max(0, w.Minuty); if (w.Atak == (int)StanAtaku.Zatopiony) zat++; if (w.Atak == (int)StanAtaku.Uszkodzony) usz++; if (w.Kontakt) kon++; b += w.Bomby; bt += w.BombyTraf; tz += w.Torpedy; tt += w.TorpedyTraf; zab += w.Zabici; ran += w.Ranni; if (w.Stracony) str++; if (w.Ocena == (int)RaportMisji.Ocena.BardzoDobrze) naj++; }
        float y = 178; void W(string a, string c, Color k) { T(50, y, a, 40, k); Tp(Size.X - 50, y, c, 44, k); y += 63; }
        W("LOTY BOJOWE", $"{loty}", Kreda); W("GODZINY W POWIETRZU", $"{min / 60}:{min % 60:00}", Kreda); W("WYKRYTE OKRĘTY", $"{kon}", Kreda); W("ZATOPIONE", $"{zat}", Zolta); W("USZKODZONE", $"{usz}", Zolta);
        W("BOMBY: TRAFIONE / RZUCONE", $"{bt} / {b}", Kreda); W("TORPEDY: TRAFIONE / RZUCONE", $"{tt} / {tz}", Kreda); W("STRACONE SAMOLOTY", $"{str}", Kreda); W("ZABICI / RANNI", $"{zab} / {ran}", Kreda); W("LOTY NA OCENĘ BARDZO DOBRZE", $"{naj}", Zolta);
        // zatopione okręty kredą
        for (int i = 0; i < Math.Min(zat, 12); i++) { var p = new Vector2(60 + i * 76, Size.Y - 62); DrawPolyline(new[] { p, p + new Vector2(8, 16), p + new Vector2(50, 16), p + new Vector2(60, 0), p + new Vector2(36, 0), p + new Vector2(36, -14), p + new Vector2(24, -14), p + new Vector2(24, 0), p }, Kreda, 3, true); DrawLine(p + new Vector2(0, 20), p + new Vector2(60, -18), Zolta, 4, true); }
        if (loty == 0) T(50, Size.Y - 44, "Tablica czeka na pierwszy lot.", 34, Przygas);
    }

    // ---------------- barak meteo ----------------
    void Meteo()
    {
        Arkusz("MAPA POGODY"); Tp(Size.X - 44, 78, $"WYSPY MARSHALLA  {Godz(Math.Floor(D.Zegar / 1800) * 1800)}", 36, Tusz);
        var pole = new Rect2(18, 100, 1010, Size.Y - 118); var sr = pole.GetCenter(); const float Sk = 1010 / 560000f;
        DrawRect(pole, new Color(0.70f, 0.75f, 0.70f)); Vector2 P(double x, double z) => sr + new Vector2((float)x, (float)z) * Sk;
        double wz = Pogoda.WiatrZ * Jedn.Deg; var wd = new Vector2(-(float)Math.Sin(wz), (float)Math.Cos(wz)); var wb = new Vector2(-wd.Y, wd.X);
        bool W(Vector2 p) => pole.Grow(-6).HasPoint(p);
        int gest = 4 + (int)(Pogoda.WiatrKt / 6);       // izobary wzdłuż wiatru, gęściej przy silniejszym
        for (int i = -gest; i <= gest; i++)
        {
            Vector2? pop = null;
            for (int j = -30; j <= 30; j++)
            {
                var p = sr + wd * j * 25 + wb * (i * 1300f / (2 * gest) + 26 * Mathf.Sin(j * .16f + i * .5f)); if (!W(p)) { pop = null; continue; }
                if (pop is { } q) DrawLine(q, p, new Color(Tusz, 0.55f), 2.5f, true); pop = p;
            }
            var pc = sr + wb * (i * 1300f / (2 * gest) + 26 * Mathf.Sin(i * .5f)); if (W(pc + new Vector2(60, 20)) && W(pc - new Vector2(20, 20))) { DrawRect(new Rect2(pc - new Vector2(4, 20), new Vector2(64, 26)), new Color(0.70f, 0.75f, 0.70f)); T(pc.X, pc.Y, $"{1010 + i}", 24, Tusz); }
        }
        foreach (var a in Atole.Lista)
        {
            var e = P(a.X, a.Z); if (!pole.Grow(-60).HasPoint(e)) continue; float r = Mathf.Max(5, (float)a.Promien * Sk);
            DrawArc(e, r, 0, Mathf.Tau, 24, new Color(0.45f, 0.34f, 0.16f), 5, true); Ts(e.X, e.Y + r + 26, a.Nazwa, 22, a.Stan == StanAtolu.Japonia ? Czerw : Tusz);
        }
        var bz = P(0, 0); DrawCircle(bz, 10, Nieb); DrawLine(bz, bz - wd * 92, Nieb, 5, true);   // strzałka wiatru jak na mapach synoptycznych: pióra = 10 kt, pół pióra = 5 kt
        int piora = (int)Math.Round(Pogoda.WiatrKt / 5); for (int k = 0; piora > 0; k++) { bool cale = piora >= 2; var o = bz - wd * (92 - 15 * k); DrawLine(o, o + (wb - wd * .35f) * (cale ? 36 : 19), Nieb, 5, true); piora -= 2; }
        if (Pogoda.WTrakcieZmiany)
        {   // front: skąd idzie i jak daleko od bazy
            double fs = Pogoda.FrontSkad * Jedn.Deg; var f = new Vector2((float)Math.Sin(fs), -(float)Math.Cos(fs)); var fb = new Vector2(-f.Y, f.X); var fc = sr + f * Mathf.Clamp((float)Pogoda.FrontOdl * Sk, -380, 380);
            for (int i = -9; i <= 9; i++) { var a = fc + fb * i * 48; var c = a + fb * 48; if (!W(a) || !W(c)) continue; DrawLine(a, c, Czerw, 7, true); if (i % 2 == 0) DrawColoredPolygon(new[] { a + fb * 8, a + fb * 40, a + fb * 24 - f * 26 }, Czerw); }
        }
        // kolumna z danymi
        float x = 1056, y = 158; void D2(string a, string b, Color k) { T(x, y, a, 27, Nieb); T(x, y + 44, b, 40, k); y += 104; }
        D2("UKŁAD", Pogoda.NazwyKrotkie[(int)Pogoda.Cel].ToUpperInvariant(), Tusz); D2("WIATR PRZY WODZIE", $"{Pogoda.WiatrZ:000}°  {Pogoda.WiatrKt:F0} kt", Tusz);
        D2("PODSTAWA CHMUR", $"{Math.Round(Pogoda.Podstawa / Jedn.Ft / 100) * 100:F0} ft, {Math.Round(Pogoda.Pokrycie * 8):F0}/8", Tusz); D2("WIDZIALNOŚĆ", $"{Pogoda.Widzialnosc / 1852:F0} Mm", Tusz);
        D2("DESZCZ", Pogoda.Deszczu < .01 ? "nie" : Pogoda.Deszczu < .1 ? "przelotny" : Pogoda.Deszczu < .3 ? "szkwały" : "ulewny, burze", Tusz); var (w, z) = Slonce(); D2("SŁOŃCE", $"{w}–{z}", Tusz);
        D2("KSIĘŻYC", $"{Pogoda.Oswietlenie * 100:F0} % tarczy", Tusz); T(x, y, "ZMIANA", 27, Nieb); T(x, y + 42, !Pogoda.WTrakcieZmiany ? "bez frontu" : Pogoda.FrontOdl > 0 ? $"front {Pogoda.FrontOdl / 1852:F0} Mm" : "front przeszedł", 38, Pogoda.WTrakcieZmiany ? Czerw : Tusz);
        DrawRect(pole, Tusz, false, 3);
    }

    static (string W, string Z) Slonce()
    {
        double w = 0, z = 0, pop = 0; Pogoda.Slonce(0, out pop, out _);
        for (int m = 5; m <= 1440; m += 5) { Pogoda.Slonce(m * 60 % 86400, out double h, out _); if (pop < 0 && h >= 0) w = m * 60; if (pop >= 0 && h < 0) z = m * 60; pop = h; }
        return (Godz(w), Godz(z));
    }

    void Wiatry()
    {
        int g0 = (int)(D.Zegar / 3600) % 24; var k = new WiatrDnia.Kartka(g0 * 60, Pogoda.Cel);
        Tablica("WIATR DO LOTU"); T(50, 146, $"prognoza z godz. {g0:00}00, kierunek i kt", 34, Przygas);
        float[] x = { 50, 260, 460, 630, 830 }; string[] h = { "GODZ", "SKĄD", "WODA", "1500'", "5000'" }; for (int i = 0; i < 5; i++) T(x[i], 212, h[i], 38, Zolta);
        for (int i = 0; i < 11; i++) { var (a, b, c, d, e) = WiatrDnia.Wiersz(k, Pogoda.Ziarno, g0 + i); float y = 276 + i * 58; T(x[0], y, a, 42, Kreda); T(x[1], y, b, 42, Kreda); T(x[2] + 12, y, c, 42, Kreda); T(x[3] + 12, y, d, 42, Kreda); T(x[4] + 12, y, e, 42, Kreda); }
        T(50, Size.Y - 52, "Nawigator: stań tu, przepiszesz kartkę.", 36, Zolta);
    }

    // ---------------- spadochroniarnia ----------------
    void Ratunek()
    {
        Tablica("JAK OPUŚCIĆ SAMOLOT"); float y = 184;
        void N(string t) { T(50, y, t, 42, Zolta); y += 56; }
        void K(string kl, string t) { float w = Math.Max(46, Szer(kl, 36) + 24); DrawRect(new Rect2(74, y - 36, w, 46), Kreda, false, 3); T(74 + (w - Szer(kl, 36)) / 2, y, kl, 36, Kreda); T(74 + w + 22, y, t, 36, Kreda); y += 58; }
        N("W POWIETRZU"); K("E", "przy włazie: skok"); K("SPACJA", $"linka, nie niżej niż {PozaSamolotem.MinWysokosc:F0} m nad wodą"); K("WASD", "pod czaszą: ściąganie linek"); T(74, y, "Czasza otworzy się dopiero, gdy miniesz ogon.", 34, Przygas); y += 72;
        N("NA WODZIE, GDY SAMOLOT TONIE"); K("5", "przy prawym włazie burtowym: wyrzuć tratwę"); K("E", "przy włazie: wsiądź do tratwy albo do wody"); K("SHIFT", "płyń szybciej, kamizelka cię trzyma"); T(74, y, "Tratwa jest na linie. Odetną ją, gdy wsiądą wszyscy.", 34, Przygas); y += 72;
        N("RAZEM"); T(74, y, "Trzymajcie się blisko siebie. Dumbo szuka tratwy,", 36, Kreda); T(74, y + 46, "nie pojedynczych ludzi.", 36, Kreda);
    }
}

/// <summary>Jeden zakończony lot w dzienniku gracza (user://dziennik_lotow.json), najnowszy na końcu.</summary>
public class WpisLotu
{
    public string Data { get; set; } = ""; public int Ziarno { get; set; } public double Nam { get; set; } public double Km { get; set; }
    public int Minuty { get; set; } = -1; public int Atak { get; set; } public bool Kontakt { get; set; } public int Ocena { get; set; }
    public int Bomby { get; set; } public int BombyTraf { get; set; } public int Torpedy { get; set; } public int TorpedyTraf { get; set; }
    public int Zabici { get; set; } public int Ranni { get; set; } public bool Stracony { get; set; }

    public static string Wynik(int atak, bool kontakt) => (StanAtaku)atak switch { StanAtaku.Zatopiony => "zatopiony", StanAtaku.Uszkodzony => "uszkodzony", StanAtaku.Chybiony => "chybiony", _ => kontakt ? "wykryty" : "bez kontaktu" };

    public static WpisLotu Z(RaportMisji r) => new()
    {
        Data = DateTime.Now.ToString("dd.MM.yy"), Ziarno = r.Ziarno, Nam = r.SektorNam, Km = r.SektorOdlKm, Kontakt = r.CzasKontaktu >= 0, Atak = (int)r.Atak, Ocena = (int)r.OcenaLotu(),
        Minuty = r.CzasStartu < 0 ? -1 : (int)(((r.CzasWodowania > r.CzasStartu ? r.CzasWodowania : r.CzasMisji) - r.CzasStartu) / 60),
        Bomby = r.BombyZrzucone, BombyTraf = r.BombyTrafione, Torpedy = r.TorpedyZrzucone, TorpedyTraf = r.TorpedyTrafione,
        Zabici = r.IluWStanie(RanyZalogi.Zabity, RanyZalogi.Zabity), Ranni = r.IluWStanie(RanyZalogi.Ranny, RanyZalogi.Ciezko), Stracony = r.Zatonal || r.KadlubRozbity || r.SkrzydloUrwane,
    };

    const string Plik = "user://dziennik_lotow.json";
    public static List<WpisLotu> Wczytaj()
    {
        try { if (FileAccess.FileExists(Plik)) return System.Text.Json.JsonSerializer.Deserialize<List<WpisLotu>>(FileAccess.GetFileAsString(Plik)) ?? new(); }
        catch (Exception e) { GD.PushWarning($"Dziennik lotów nieczytelny: {e.Message}"); }
        return new();
    }
    public static void Zapisz(List<WpisLotu> l)
    {
        if (l.Count > 500) l.RemoveRange(0, l.Count - 500);
        using var f = FileAccess.Open(Plik, FileAccess.ModeFlags.Write); f?.StoreString(System.Text.Json.JsonSerializer.Serialize(l));
    }
}
