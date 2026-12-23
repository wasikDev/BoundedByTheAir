// Narzędzia nawigatora (pre-alfa): arkusz do wykreślania (plotting sheet) przy stole nawigatora, klawisz M.
// Zasada: mapa NIE pokazuje prawdziwej pozycji samolotu. Nawigator prowadzi zliczenie drogi (kurs z kompasu + prędkość
// rzeczywista, bez wiatru), mierzy znos dryfometrem i sam ustala pozycję (Shift + klik) z tego, co poda radar
// (odległość i namiar radiolatarni bazy w BEACON), radio (namiar ramą) albo z widoku. Prawdziwy ślad pokazuje się
// dopiero po zakończeniu misji (omówienie lotu).
// Świat: X wschód, Z południe (północ = −Z), baza w (0, 0). Na arkuszu północ u góry.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

/// <summary>Stan nawigacji gracza (lokalny, nie idzie przez sieć): zliczenie drogi, pozycje ustalone, dryfometr.</summary>
public class Nawigacja
{
    public const float Mm = 1852f;
    public Vector2 Zliczona;                        // pozycja zliczona (m)
    public Vector2 Ustalona; public double CzasUstalonej = -1;   // ostatnia pozycja ustalona (fix) i czas zegara
    public readonly List<Vector2> SladZliczony = new(), SladPrawdziwy = new();
    public readonly List<(Vector2 P, double Czas)> Ustalone = new();
    public readonly List<Vector2> Trasa = new();     // wykreślony kurs (punkty zwrotne)
    public readonly List<(Vector2 Od, float Rzecz, int Stacja, bool Pewny, double Czas)> Namiary = new();   // od radiooperatora (B)
    public readonly List<(Vector2 Od, Vector2 Punkt, double Czas)> Kontakty = new();   // od operatora radaru (B przy radarze)
    public readonly List<float> Bledy = new();      // omówienie: odległość pozycji zliczonej od prawdziwej (m), co 15 s lotu
    public float BladPrzyKontakcie = -1;             // m: co nawigator podałby w meldunku o kontakcie
    public float Znos, PredkoscNadWoda;              // z dryfometru (°, + = w prawo; kt)
    public bool DryfometrWidzi;
    int etapPoprz = -1;
    double dozapisu;
    Vector2 pozPoprz; bool maPoprz; Vector2 vZiemi;

    public void Krok(double dt, float[]? t, Vector2 poz)
    {
        if (t == null || t.Length < Tel.Ile || dt <= 0) return;
        int etap = (int)t[Tel.MisjaEtap];
        bool naWodzie = t[Tel.NaWodzie] > 0.5f;
        // nowa misja albo postój w bazie: załoga wie, gdzie jest (boja tendera)
        if (etap == (int)EtapMisji.Odprawa && (etapPoprz != etap || naWodzie))
        {
            if (etapPoprz != etap) { SladZliczony.Clear(); SladPrawdziwy.Clear(); Ustalone.Clear(); Bledy.Clear(); if (etapPoprz >= 0) { Namiary.Clear(); Kontakty.Clear(); } BladPrzyKontakcie = -1; }
            UstalPozycje(poz, t[Tel.Zegar], dopisz: etapPoprz != etap);
        }
        if (etap == (int)EtapMisji.Kontakt && etapPoprz == (int)EtapMisji.Patrol) BladPrzyKontakcie = (Zliczona - poz).Length();
        etapPoprz = etap;
        // zliczenie drogi: kurs z kompasu, prędkość rzeczywista, bez wiatru
        float k = t[Tel.Kurs];   // radiany
        float v = naWodzie ? 0 : t[Tel.Tas] * (float)Jedn.Kt;
        Zliczona += new Vector2(Mathf.Sin(k), -Mathf.Cos(k)) * v * (float)dt;
        // prędkość nad wodą (z przesunięcia pozycji, wygładzona) → dryfometr
        if (maPoprz)
        {
            var d = (poz - pozPoprz) / (float)dt;
            if (d.Length() < 200) vZiemi = vZiemi.Lerp(d, (float)Math.Min(1, dt * 0.8));
        }
        pozPoprz = poz; maPoprz = true;
        DryfometrWidzi = !naWodzie && t[Tel.NadWoda] < 3500 && vZiemi.Length() > 20;
        if (DryfometrWidzi)
        {
            float tor = Mathf.Atan2(vZiemi.X, -vZiemi.Y);
            Znos = Mathf.Round(Mathf.RadToDeg(Mathf.Wrap(tor - k, -Mathf.Pi, Mathf.Pi)) * 2) / 2;   // co 0,5°
            PredkoscNadWoda = Mathf.Round(vZiemi.Length() / (float)Jedn.Kt);
        }
        dozapisu -= dt;
        if (dozapisu <= 0)
        {
            dozapisu = 15;
            SladZliczony.Add(Zliczona);
            SladPrawdziwy.Add(poz);
            if (etap >= (int)EtapMisji.Patrol && etap < (int)EtapMisji.Koniec && !naWodzie) Bledy.Add((Zliczona - poz).Length());
            if (SladZliczony.Count > 2000) { SladZliczony.RemoveAt(0); SladPrawdziwy.RemoveAt(0); }
        }
    }

    /// <summary>Wynik do omówienia (km): średni i największy błąd zliczenia, błąd na końcu i przy kontakcie, liczba pozycji ustalonych w locie.</summary>
    public float[] Wynik(Vector2 poz)
    {
        float sr = 0, mx = 0;
        foreach (var b in Bledy) { sr += b; mx = Math.Max(mx, b); }
        sr = Bledy.Count > 0 ? sr / Bledy.Count : (Zliczona - poz).Length();
        return new[] { sr / 1000, mx / 1000, (Zliczona - poz).Length() / 1000, BladPrzyKontakcie < 0 ? -1 : BladPrzyKontakcie / 1000, Math.Max(0, Ustalone.Count - 1) };
    }

    /// <summary>Namiar radiowy (° rzeczywiste) z pozycji zliczonej w chwili meldunku; linia obustronna (rama ma dwa minima).</summary>
    public void DodajNamiar(float rzecz, int stacja, bool pewny, double czas)
    {
        Namiary.Add((Zliczona, rzecz, stacja, pewny, czas));
        if (Namiary.Count > 12) Namiary.RemoveAt(0);
    }

    /// <summary>Kontakt radarowy: namiar rzeczywisty (°) i odległość (Mm) od pozycji zliczonej w chwili meldunku.</summary>
    public void DodajKontakt(float rzecz, float mm, double czas)
    {
        var u = new Vector2(Mathf.Sin(Mathf.DegToRad(rzecz)), -Mathf.Cos(Mathf.DegToRad(rzecz)));
        Kontakty.Add((Zliczona, Zliczona + u * mm * Mm, czas));
        if (Kontakty.Count > 12) Kontakty.RemoveAt(0);
    }

    public void UstalPozycje(Vector2 p, double czas, bool dopisz = true)
    {
        Zliczona = p; Ustalona = p; CzasUstalonej = czas;
        if (dopisz) Ustalone.Add((p, czas));
        SladZliczony.Add(p);
    }

    /// <summary>Kurs rzeczywisty (°) i odległość (Mm) z a do b.</summary>
    public static (float Kurs, float Mm) Odcinek(Vector2 a, Vector2 b)
    {
        var d = b - a;
        float k = Mathf.RadToDeg(Mathf.Atan2(d.X, -d.Y));
        return ((k + 360) % 360, d.Length() / Mm);
    }
}

/// <summary>Arkusz nawigatora: rysowanie i obsługa myszy (Control na całym ekranie).</summary>
public partial class MapaNawigatora : Control
{
    public Nawigacja N = null!;
    public float[]? T;
    Vector2 srodek = new(0, -40000);      // środek widoku (m świata)
    float skala = 0;                      // px na metr
    Vector2? pomiarA; Vector2 pomiarB;    // linijka (prawy przycisk)
    bool przesuwa; Vector2 mysz;
    Font font = null!;
    static readonly Color Papier = new(0.93f, 0.90f, 0.80f), Siatka = new(0.55f, 0.62f, 0.70f, 0.55f), Olowek = new(0.25f, 0.25f, 0.28f),
        Atrament = new(0.10f, 0.16f, 0.42f), Czerwony = new(0.70f, 0.12f, 0.10f), Zielony = new(0.05f, 0.45f, 0.15f);

    /// <summary>true = kopia arkusza leżąca na stole nawigatora (tekstura, bez myszy, środek na pozycji zliczonej).</summary>
    public bool NaStoleKopia;
    /// <summary>Zrzuty (--mapa_widok=km,x,z): wysokość widoku i środek arkusza [km].</summary>
    public static Vector3? ZrzutWidok;
    public Func<float[]?>? Tel_;

    public override void _Ready()
    {
        font = new SystemFont { FontNames = new[] { "Courier New", "Courier Prime", "Nimbus Mono PS", "FreeMono", "Liberation Mono", "monospace" }, FontWeight = 600 };
        if (NaStoleKopia) { MouseFilter = MouseFilterEnum.Ignore; Visible = true; skala = Size.Y / 90000f; return; }
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.All;
        Visible = false;
    }

    /// <summary>Arkusz leżący na stole nawigatora (2026-12-14): ten sam rysunek co pod M (trasa, ZL, fixy, namiary, kontakty),
    /// odświeżany co 2 s do tekstury; północ arkusza od nawigatora (−x). Pełny arkusz z obsługą dalej pod M.</summary>
    public static Node3D NaStole(Nawigacja n, Func<float[]?> tel)
    {
        var korzen = new Node3D { Name = "ArkuszNaStole" };
        var vp = new SubViewport { Size = new Vector2I(1100, 600), TransparentBg = false, Disable3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
        var m = new MapaNawigatora { N = n, NaStoleKopia = true, Size = new Vector2(1100, 600), Tel_ = tel };
        vp.AddChild(m);
        korzen.AddChild(vp);
        var mat = new StandardMaterial3D { AlbedoTexture = vp.GetTexture(), Roughness = 0.95f, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic };
        var q = new MeshInstance3D { Name = "Arkusz", MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Mesh = new QuadMesh { Size = new Vector2(0.62f, 0.338f) } };
        // blat stołu h 3,027 (x −1,157…−0,567, s 5,165…6,035); góra arkusza od nawigatora (−x), lekko skośnie
        q.Basis = new Basis(Vector3.Up, Mathf.DegToRad(93)) * new Basis(Vector3.Right, Mathf.DegToRad(-90));
        q.Position = new Vector3(-0.80f, 3.0295f, 5.60f);
        korzen.AddChild(q);
        var tm = new Timer { WaitTime = 2.0, Autostart = true };
        tm.Timeout += () => { m.T = tel(); m.srodek = n.Zliczona; m.QueueRedraw(); vp.RenderTargetUpdateMode = SubViewport.UpdateMode.Once; };
        korzen.AddChild(tm);
        q.VisibilityRangeEnd = 6;
        return korzen;
    }

    public void Otworz(bool otworz)
    {
        Visible = otworz;
        if (otworz) { Size = GetViewportRect().Size; if (skala == 0) skala = Size.Y / 170000f; srodek = N.Zliczona * 0.5f + srodek * 0.5f; GrabFocus(); }
        if (otworz && ZrzutWidok is Vector3 zw) { skala = Size.Y / (zw.X * 1000f); srodek = new Vector2(zw.Y, zw.Z) * 1000f; }
        pomiarA = null;
    }

    Vector2 Ekran(Vector2 w) => Size / 2 + (w - srodek) * skala;
    Vector2 Swiat(Vector2 e) => srodek + (e - Size / 2) / skala;

    public override void _Process(double delta)
    {
        if (!Visible || NaStoleKopia) return;
        var w = GetViewportRect().Size;
        if (Size != w) { Position = Vector2.Zero; Size = w; }
        if (skala <= 0) skala = Size.Y / 170000f;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton b)
        {
            if (b.ButtonIndex == MouseButton.WheelUp && b.Pressed) Zoom(1.2f, b.Position);
            else if (b.ButtonIndex == MouseButton.WheelDown && b.Pressed) Zoom(1 / 1.2f, b.Position);
            else if (b.ButtonIndex == MouseButton.Middle) przesuwa = b.Pressed;
            else if (b.ButtonIndex == MouseButton.Left && b.Pressed)
            {
                if (b.ShiftPressed) N.UstalPozycje(Swiat(b.Position), T != null && T.Length > Tel.Zegar ? T[Tel.Zegar] : 0);
                else N.Trasa.Add(Swiat(b.Position));
            }
            else if (b.ButtonIndex == MouseButton.Right)
            {
                if (b.Pressed) { pomiarA = Swiat(b.Position); pomiarB = pomiarA.Value; }
            }
            AcceptEvent();
        }
        else if (e is InputEventMouseMotion m)
        {
            if (przesuwa) srodek -= m.Relative / skala;
            if (pomiarA != null && (m.ButtonMask & MouseButtonMask.Right) != 0) pomiarB = Swiat(m.Position);
            mysz = m.Position;
            AcceptEvent();
        }
        else if (e is InputEventKey k && k.Pressed)
        {
            if (k.Keycode == Key.Backspace && N.Trasa.Count > 0) { N.Trasa.RemoveAt(N.Trasa.Count - 1); AcceptEvent(); }
            else if (k.Keycode == Key.Delete) { N.Trasa.Clear(); pomiarA = null; AcceptEvent(); }
            else if (k.Keycode == Key.Space) { srodek = N.Zliczona; AcceptEvent(); }
            else if (k.Keycode == Key.B) { srodek = Vector2.Zero; AcceptEvent(); }
            else if (k.IsAction("mapa_czysc")) { N.Namiary.Clear(); N.Kontakty.Clear(); AcceptEvent(); }
        }
    }

    void Zoom(float f, Vector2 wokol)
    {
        var w = Swiat(wokol);
        skala = Mathf.Clamp(skala * f, Size.Y / 900000f, Size.Y / 4000f);
        srodek = w - (wokol - Size / 2) / skala;
    }

    void Tekst(Vector2 p, string s, int rozm, Color c, HorizontalAlignment w = HorizontalAlignment.Left, float szer = -1)
        => DrawString(font, p, s, w, szer, rozm, c);

    void Przerywana(Vector2 a, Vector2 b, Color c, float grub = 1.5f, float kres = 8)
    {
        float d = a.DistanceTo(b); if (d < 1) return;
        var u = (b - a) / d;
        for (float x = 0; x < d; x += kres * 2) DrawLine(a + u * x, a + u * Mathf.Min(x + kres, d), c, grub, true);
    }

    public override void _Draw()
    {
        if (N == null || skala <= 0) return;
        var r = new Rect2(Vector2.Zero, Size);
        DrawRect(r, Papier);
        // siatka co 10 Mm (co 50 przy małej skali), opis w Mm od bazy
        float krok = skala * Nawigacja.Mm * 10 < 40 ? 50 : 10;
        var lg = Swiat(Vector2.Zero); var pd = Swiat(Size);
        int i0 = (int)Mathf.Floor(lg.X / (krok * Nawigacja.Mm)), i1 = (int)Mathf.Ceil(pd.X / (krok * Nawigacja.Mm));
        int j0 = (int)Mathf.Floor(lg.Y / (krok * Nawigacja.Mm)), j1 = (int)Mathf.Ceil(pd.Y / (krok * Nawigacja.Mm));
        for (int i = i0; i <= i1; i++)
        {
            float x = Ekran(new Vector2(i * krok * Nawigacja.Mm, 0)).X;
            DrawLine(new Vector2(x, 0), new Vector2(x, Size.Y), Siatka, i == 0 ? 2 : 1);
            Tekst(new Vector2(x + 3, Size.Y - 8), i == 0 ? "0" : $"{Math.Abs(i * krok):F0}{(i > 0 ? "E" : "W")}", 13, Siatka.Darkened(0.4f));
        }
        for (int j = j0; j <= j1; j++)
        {
            float y = Ekran(new Vector2(0, j * krok * Nawigacja.Mm)).Y;
            DrawLine(new Vector2(0, y), new Vector2(Size.X, y), Siatka, j == 0 ? 2 : 1);
            Tekst(new Vector2(4, y - 3), j == 0 ? "0" : $"{Math.Abs(j * krok):F0}{(j < 0 ? "N" : "S")}", 13, Siatka.Darkened(0.4f));
        }
        RysujAtole();
        // róża kierunków przy bazie
        var b0 = Ekran(Vector2.Zero);
        float rr = 70;
        DrawArc(b0, rr, 0, Mathf.Tau, 72, Siatka.Darkened(0.3f), 1, true);
        for (int a = 0; a < 360; a += 10)
        {
            var u = new Vector2(Mathf.Sin(Mathf.DegToRad(a)), -Mathf.Cos(Mathf.DegToRad(a)));
            DrawLine(b0 + u * (a % 30 == 0 ? rr - 10 : rr - 5), b0 + u * rr, Siatka.Darkened(0.3f), 1);
            if (a % 90 == 0) Tekst(b0 + u * (rr + 12) + new Vector2(-5, 5), a == 0 ? "N" : a == 90 ? "E" : a == 180 ? "S" : "W", 14, Siatka.Darkened(0.5f));
        }
        // baza (tender), radiolatarnia
        DrawCircle(b0, 6, Atrament);
        Tekst(b0 + new Vector2(rr + 10, 30), "BAZA (tender) · BZ 355 kHz · 4235 kHz", 14, Atrament);
        // sektor z rozkazu
        if (T != null && T.Length >= Tel.Ile)
        {
            float n = Mathf.DegToRad(T[Tel.SektorNam]), d = T[Tel.SektorOdl] * 1000;
            var s = Ekran(new Vector2(Mathf.Sin(n), -Mathf.Cos(n)) * d);
            DrawArc(s, 15000 * skala, 0, Mathf.Tau, 64, Czerwony, 2, true);
            Przerywana(b0, s, Czerwony, 1.2f, 6);
            Tekst(s + new Vector2(8, -15000 * skala - 6), $"SEKTOR {T[Tel.SektorNam]:000}° / {T[Tel.SektorOdl]:F0} km ({T[Tel.SektorOdl] / 1.852f:F0} Mm)", 15, Czerwony);
        }
        // wykreślona trasa
        var tr = N.Trasa;
        for (int i = 0; i < tr.Count; i++)
        {
            var p = Ekran(tr[i]);
            DrawArc(p, 5, 0, Mathf.Tau, 16, Atrament, 2, true);
            Vector2 od = i == 0 ? N.Zliczona : tr[i - 1];
            var a = Ekran(od);
            DrawLine(a, p, Atrament, 2, true);
            var (k, mm) = Nawigacja.Odcinek(od, tr[i]);
            Tekst((a + p) / 2 + new Vector2(6, -6), $"{k:000}°  {mm:F1} Mm", 15, Atrament);
        }
        // namiary radiowe: linia przez pozycję zliczoną z chwili namiaru, w obie strony (rama DZ ma dwa minima)
        Color Fiolet = new(0.45f, 0.10f, 0.45f);
        foreach (var (od, rz, st, pewny, cz) in N.Namiary)
        {
            var u = new Vector2(Mathf.Sin(Mathf.DegToRad(rz)), -Mathf.Cos(Mathf.DegToRad(rz)));
            var a = Ekran(od); var p1 = Ekran(od + u * 250000); var p2 = Ekran(od - u * 250000);
            var c = st == Systemy.StacjaOkret ? Czerwony : Fiolet;
            if (pewny) { DrawLine(a, p1, c, 1.6f, true); DrawLine(a, p2, c, 1.6f, true); }
            else { Przerywana(a, p1, c, 1.4f, 10); Przerywana(a, p2, c, 1.4f, 10); }
            DrawCircle(a, 3, c);
            string kto = st == Systemy.StacjaOkret ? "OKRĘT" : st == 0 ? "BZ" : "STACJA";
            var lab = a + u * Mathf.Min(140, 60000 * skala) + new Vector2(6, -4);
            Tekst(lab, $"{kto} {rz:000}°/{(rz + 180) % 360:000}° {Godzina(cz)}", 13, c);
        }
        // kontakty radarowe: przerywana linia od pozycji zliczonej do echa, romb okrętu z godziną
        foreach (var (od, pk, cz) in N.Kontakty)
        {
            var a = Ekran(od); var e = Ekran(pk);
            Przerywana(a, e, Czerwony, 1.4f, 6);
            DrawPolyline(new[] { e + new Vector2(0, -7), e + new Vector2(7, 0), e + new Vector2(0, 7), e + new Vector2(-7, 0), e + new Vector2(0, -7) }, Czerwony, 2, true);
            var (kk, mm) = Nawigacja.Odcinek(od, pk);
            Tekst(e + new Vector2(10, -6), $"RADAR {Godzina(cz)} {kk:000}° {mm:F1} Mm", 13, Czerwony);
        }
        // zliczenie drogi: ślad ołówkiem i znak pozycji zliczonej (trójkąt)
        var sz = N.SladZliczony;
        for (int i = 1; i < sz.Count; i++) Przerywana(Ekran(sz[i - 1]), Ekran(sz[i]), Olowek, 1.5f, 5);
        if (sz.Count > 0) Przerywana(Ekran(sz[^1]), Ekran(N.Zliczona), Olowek, 1.5f, 5);
        var z = Ekran(N.Zliczona);
        DrawPolyline(new[] { z + new Vector2(0, -8), z + new Vector2(7, 5), z + new Vector2(-7, 5), z + new Vector2(0, -8) }, Olowek, 2, true);
        Tekst(z + new Vector2(10, 14), "ZL " + Godzina(T), 13, Olowek);
        // pozycje ustalone: kółko z kropką i godzina
        foreach (var (p, cz) in N.Ustalone)
        {
            var e = Ekran(p);
            DrawArc(e, 7, 0, Mathf.Tau, 20, Atrament, 2, true); DrawCircle(e, 2, Atrament);
            Tekst(e + new Vector2(9, -6), Godzina(cz), 13, Atrament);
        }
        // omówienie po misji: prawdziwy ślad
        bool koniec = T != null && T.Length >= Tel.Ile && (int)T[Tel.MisjaEtap] == (int)EtapMisji.Koniec;
        if (koniec)
        {
            var sp = N.SladPrawdziwy;
            for (int i = 1; i < sp.Count; i++) DrawLine(Ekran(sp[i - 1]), Ekran(sp[i]), Zielony, 2, true);
            if (T != null) DrawCircle(Ekran(new Vector2(T[Tel.CelX], T[Tel.CelZ])), 5, Zielony);
        }
        // linijka
        if (pomiarA != null)
        {
            var a = Ekran(pomiarA.Value); var p = Ekran(pomiarB);
            DrawLine(a, p, Czerwony, 1.5f, true);
            var (k, mm) = Nawigacja.Odcinek(pomiarA.Value, pomiarB);
            Tekst(p + new Vector2(10, 4), $"{k:000}°  {mm:F1} Mm  ({mm * 1.852f:F0} km)", 15, Czerwony);
        }
        if (NaStoleKopia) { Tekst(new Vector2(14, 26), "ARKUSZ · M — otwórz", 15, Olowek); return; }
        Panel(koniec);
    }

    static string Godzina(double s) { int m = (int)(s / 60) % 1440; return $"{m / 60:00}{m % 60:00}"; }
    static string Godzina(float[]? t) => t != null && t.Length > Tel.Zegar ? Godzina(t[Tel.Zegar]) : "";

    // ---------------- atole (Sim/Atole.cs) ----------------
    // Arkusz z naniesionymi atolami jak mapa US Navy 1944: wysepki ciemną ochrą, krawędź rafy niebieską kreską,
    // nazwy atoli z przynależnością (USA / japońskie garnizony ominięte w lutym 1944).
    static List<(int Atol, RodzajTerenu R, Vector2[] P, Rect2 B)>? zarysy;
    static readonly Color Lad = new(0.45f, 0.33f, 0.16f), Rafa = new(0.25f, 0.45f, 0.70f, 0.8f);

    static void ZbudujZarysy()
    {
        zarysy = new();
        foreach (var p in Atole.Poligony)
        {
            if (p.Rodzaj == RodzajTerenu.Laguna) continue;
            var r = p.Pierscienie[0];
            var pts = new List<Vector2>();
            Vector2 ost = new(float.NaN, 0);
            for (int k = 0; k < r.Length; k += 2)
            {
                var v = new Vector2(r[k], r[k + 1]);
                if (float.IsNaN(ost.X) || (v - ost).Length() > 60) { pts.Add(v); ost = v; }
            }
            if (pts.Count < 2) continue;
            pts.Add(pts[0]);
            zarysy.Add((p.Atol, p.Rodzaj, pts.ToArray(), new Rect2(p.MinX, p.MinZ, p.MaxX - p.MinX, p.MaxZ - p.MinZ)));
        }
    }

    void RysujAtole()
    {
        if (!Atole.Wczytane) return;
        if (zarysy == null) ZbudujZarysy();
        var widok = new Rect2(Swiat(Vector2.Zero), Size / skala);
        var bufor = new List<Vector2>(256);
        // atole za małe na zarys (przy małej skali): kropka
        foreach (var a in Atole.Lista)
        {
            var c = Ekran(new Vector2((float)a.X, (float)a.Z));
            float rp = (float)a.Promien * skala;
            if (c.X + rp < 0 || c.Y + rp < 0 || c.X - rp > Size.X || c.Y - rp > Size.Y) continue;
            if (rp < 4) DrawCircle(c, 3, Lad);
        }
        foreach (var (atol, rodz, pts, b) in zarysy!)
        {
            if (!widok.Intersects(b)) continue;
            if (Math.Max(b.Size.X, b.Size.Y) * skala < 1.5f) { if (rodz == RodzajTerenu.Lad) DrawRect(new Rect2(Ekran(b.GetCenter()) - Vector2.One, Vector2.One * 2), Lad); continue; }
            bufor.Clear();
            foreach (var v in pts) bufor.Add(Ekran(v));
            DrawPolyline(bufor.ToArray(), rodz == RodzajTerenu.Lad ? Lad : Rafa, rodz == RodzajTerenu.Lad ? 2f : 1f, true);
        }
        foreach (var a in Atole.Lista)
        {
            if (a.Nazwa == "") continue;
            var c = Ekran(new Vector2((float)a.X, (float)a.Z));
            float rp = Math.Max((float)a.Promien * skala, 6);
            if (c.X + rp < -200 || c.Y + rp < -40 || c.X - rp > Size.X + 40 || c.Y - rp > Size.Y + 40) continue;
            string st = a.Stan switch { StanAtolu.Usa => " (USA)", StanAtolu.Japonia => " (JAP.)", _ => "" };
            var kol = a.Stan == StanAtolu.Japonia ? Czerwony : a.Stan == StanAtolu.Usa ? Atrament : Olowek;
            Tekst(c + new Vector2(rp * 0.72f + 4, -rp * 0.72f), a.Nazwa + st, 14, kol);
        }
        if (Wyspy.PozBazyLadowej is var bl && (bl.X != 0 || bl.Z != 0))
        {
            var e = Ekran(new Vector2((float)bl.X, (float)bl.Z));
            DrawRect(new Rect2(e - new Vector2(3, 3), new Vector2(6, 6)), Atrament);
            if (skala * 1000 > 8) Tekst(e + new Vector2(8, -6), "DARRIT: pochylnia, radiostacja", 12, Atrament);
        }
    }

    void Panel(bool koniec)
    {
        var p0 = new Vector2(Size.X - 450, 16);
        DrawRect(new Rect2(p0 - new Vector2(10, 4), new Vector2(440, 380)), new Color(0.98f, 0.96f, 0.88f, 0.94f));
        DrawRect(new Rect2(p0 - new Vector2(10, 4), new Vector2(440, 380)), Olowek, false, 1.5f);
        var l = new List<string> { "DZIENNIK NAWIGATORA", "" };
        if (T != null && T.Length >= Tel.Ile)
        {
            l.Add($"czas          {Godzina(T)}");
            l.Add($"kurs (kompas) {(Mathf.RadToDeg(T[Tel.Kurs]) + 360) % 360:000}°");
            l.Add($"prędk. rzecz. {T[Tel.Tas]:F0} kt");
            l.Add($"wysokość      {T[Tel.Wys] / (float)Jedn.Ft:F0} ft");
            l.Add(N.DryfometrWidzi ? $"dryfometr     znos {Math.Abs(N.Znos):F1}° {(N.Znos >= 0 ? "P" : "L")}" : "dryfometr     nie widać wody");
            l.Add(N.DryfometrWidzi ? $"              nad wodą {N.PredkoscNadWoda:F0} kt" : "");
            double od = N.CzasUstalonej < 0 ? -1 : (T[Tel.Zegar] - N.CzasUstalonej) / 60;
            l.Add(od < 0 ? "ostatni fix   —" : $"ostatni fix   {Godzina(N.CzasUstalonej)} ({od:F0} min temu)");
            var (kb, mb) = Nawigacja.Odcinek(N.Zliczona, Vector2.Zero);
            l.Add($"do bazy (ZL)  {kb:000}°  {mb:F0} Mm");
            if (N.Kontakty.Count > 0)
            {
                var (kod, kpk, kcz) = N.Kontakty[^1];
                var (kk, kmm) = Nawigacja.Odcinek(kod, kpk);
                l.Add($"kontakt radar {kk:000}° {kmm:F1} Mm {Godzina(kcz)}");
            }
            if (N.Namiary.Count > 0)
            {
                var (_, rz, st, _, cz) = N.Namiary[^1];
                l.Add($"namiar radia  {(st == Systemy.StacjaOkret ? "OKRĘT" : "BZ")} {rz:000}°/{(rz + 180) % 360:000}° {Godzina(cz)}");
            }
        }
        l.Add("");
        int pomoc = l.Count;
        l.Add("LPM trasa · Shift+LPM fix · PPM linijka");
        l.Add("Backspace/Del trasa · kółko skala");
        l.Add("środk. przycisk przesuw · Spacja ZL · B baza");
        l.Add("L usuń namiary radia i kontakty radaru");
        if (koniec) l.Add("OMÓWIENIE: zielony = prawdziwy ślad, O = raport");
        for (int i = 0; i < l.Count; i++) Tekst(p0 + new Vector2(0, 22 + i * 21), l[i], i == 0 ? 17 : 15, i >= pomoc ? Olowek.Lightened(0.2f) : Olowek);
        Tekst(new Vector2(16, 30), "ARKUSZ NAWIGACYJNY · siatka co " + (skala * Nawigacja.Mm * 10 < 40 ? 50 : 10) + " Mm · M — zamknij", 16, Olowek);
    }
}
