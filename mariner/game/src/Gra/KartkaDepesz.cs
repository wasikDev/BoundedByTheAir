// Spis depesz radiooperatora na kartce: leży na stole radia (tekstura z SubViewport) i po M przy radiu
// otwiera się na ekranie (kremowy papier, maszynopis, numery = numery z listy PgUp/PgDn, opis po polsku ołówkiem).
// Klik w wiersz wybiera depeszę; osobny przycisk NADAJ (na dole kartki, albo Enter, albo dwuklik w wiersz) nadaje ją
// kluczem automatycznym, PRZERWIJ (albo Backspace) zatrzymuje klucz.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class KartkaDepesz : Control
{
    /// <summary>true = otwarta na ekranie (przyciemnienie, klikanie); false = tekstura na stole.</summary>
    public bool Nakladka = true;
    public int Wybrana = -1;
    /// <summary>Dziennik radiowy (nadane, odebrane, namiary, kontakty) — rysowany obok kartki, gdy jest miejsce.</summary>
    public List<string>? Dziennik;
    int dziennikIle = -1;
    public event Action<int>? Wybrano, Nadaj;
    public event Action? Przerwij;
    /// <summary>Klucz automatyczny: −1 stoi, inaczej numer depeszy + nadana część (Tel.AutoDepesza).</summary>
    public float Automat = -1;
    float automatRys = -2;

    Font font = null!, fontB = null!, fontO = null!;
    static readonly Color Tlo = new(0, 0, 0, 0.72f), Papier = new(0.94f, 0.91f, 0.81f), Ramka = new(0.30f, 0.27f, 0.22f),
        Tusz = new(0.13f, 0.12f, 0.12f), Druk = new(0.32f, 0.30f, 0.27f), Pieczec = new(0.68f, 0.10f, 0.08f, 0.85f),
        Olowek = new(0.15f, 0.22f, 0.50f), Zakres = new(0.85f, 0.75f, 0.35f, 0.45f);

    const float W = 760, H = 1000, Gora = 124, Wiersz = 31.5f;
    static int NaKolumne => (RadioDepesze.Lista.Count + 1) / 2;

    public override void _Ready()
    {
        var nazwy = new[] { "Courier New", "Courier Prime", "Nimbus Mono PS", "FreeMono", "Liberation Mono", "monospace" };
        font = new SystemFont { FontNames = nazwy, FontWeight = 500 };
        fontB = new SystemFont { FontNames = nazwy, FontWeight = 800 };
        fontO = new SystemFont { FontNames = new[] { "Segoe Print", "Comic Neue", "DejaVu Sans", "sans-serif" }, FontItalic = true };
        if (Nakladka)
        {
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            MouseFilter = MouseFilterEnum.Stop;
            ZIndex = 10;   // nad napisami HUD
            Visible = false;
        }
        else MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Otworz(bool v)
    {
        if (v && Nakladka) GetParent()?.MoveChild(this, -1);   // nad wszystkimi napisami HUD
        Visible = v; QueueRedraw();
    }

    int wybranaRys = -2;
    public override void _Process(double delta)
    {
        if (!Visible || !Nakladka) return;
        var w = GetViewportRect().Size;
        if (Size != w) { Position = Vector2.Zero; Size = w; QueueRedraw(); }
        if (Wybrana != wybranaRys) { wybranaRys = Wybrana; QueueRedraw(); }
        if (Math.Abs(Automat - automatRys) > 0.004f) { automatRys = Automat; QueueRedraw(); }
        if (Dziennik != null && Dziennik.Count != dziennikIle) { dziennikIle = Dziennik.Count; QueueRedraw(); }
    }

    float sk = 1;
    Vector2 p0;

    void T(float x, float y, string s, float rozm, Color c, Font? f = null, HorizontalAlignment wyr = HorizontalAlignment.Left, float sz = -1)
        => DrawString(f ?? font, p0 + new Vector2(x, y) * sk, s, wyr, sz < 0 ? -1 : sz * sk, Math.Max(1, (int)(rozm * sk)), c);

    void L(float x0, float y0, float x1, float y1, Color c, float g = 1) => DrawLine(p0 + new Vector2(x0, y0) * sk, p0 + new Vector2(x1, y1) * sk, c, g);

    /// <summary>Lewy górny róg wiersza depeszy i (w jednostkach arkusza).</summary>
    static Vector2 PozWiersza(int i) => new(i < NaKolumne ? 30 : 392, Gora + (i % NaKolumne) * Wiersz);

    public override void _Draw()
    {
        if (Size.X < 100 || Size.Y < 100) return;
        bool zDziennikiem = false;
        if (Nakladka)
        {
            DrawRect(new Rect2(Vector2.Zero, Size), Tlo);
            sk = Mathf.Min(Size.Y * 0.96f / H, Size.X * 0.96f / W);
            zDziennikiem = Dziennik != null && Size.X >= (W + DzW + 30) * sk;
        }
        else sk = Mathf.Min(Size.Y / H, Size.X / W);
        float szer = zDziennikiem ? W + DzW + 20 : W;
        p0 = new Vector2((Size.X - szer * sk) / 2, (Size.Y - H * sk) / 2);
        if (zDziennikiem) RysujDziennik(p0 + new Vector2(W + 20, 0) * sk);
        DrawRect(new Rect2(p0, new Vector2(W, H) * sk), Papier);
        DrawRect(new Rect2(p0 + new Vector2(14, 14) * sk, new Vector2(W - 28, H - 28) * sk), Ramka, false, 1.5f);

        T(0, 40, "R E S T R I C T E D", 13, Pieczec, fontB, HorizontalAlignment.Center, W);
        T(30, 64, "VP-202 · RADIO", 11, Druk, fontB);
        T(730 - 300, 64, "WZÓR GRY", 11, Druk, null, HorizontalAlignment.Right, 300);
        T(0, 88, "DEPESZE DO BAZY NBZ — KANAŁ 2 GO-9, 4235 kHz", 17, Tusz, fontB, HorizontalAlignment.Center, W);
        T(0, 106, "klucz automatyczny nadaje: NBZ DE VP2 <depesza> K   ·   ręcznie wystarczą słowa kluczowe", 10, Druk, null, HorizontalAlignment.Center, W);
        L(30, 114, 730, 114, Ramka, 1.2f);
        L(380, 120, 380, Gora + NaKolumne * Wiersz - 6, Ramka, 0.6f);

        RodzajDepeszy? poprz = null;
        for (int i = 0; i < RadioDepesze.Lista.Count; i++)
        {
            var d = RadioDepesze.Lista[i];
            var p = PozWiersza(i);
            if (i == Wybrana && Nakladka)
                DrawRect(new Rect2(p0 + (p + new Vector2(-6, 2)) * sk, new Vector2(344, Wiersz - 2) * sk), Zakres);
            if (poprz != null && d.Rodzaj != poprz && i % NaKolumne != 0) L(p.X, p.Y + 3, p.X + 340, p.Y + 3, Druk, 0.5f);
            poprz = d.Rodzaj;
            T(p.X, p.Y + 16, $"{i + 1,2}", 12, Tusz, fontB);
            T(p.X + 28, p.Y + 16, d.Tresc, d.Tresc.Length > 29 ? 10.5f : 12, Tusz, fontB);
            T(p.X + 28, p.Y + 30, d.Opis, 11, Olowek, fontO);
            if (d.Rodzaj == RodzajDepeszy.Kontakt) T(p.X + 330, p.Y + 30, "✓", 14, Pieczec, fontO, HorizontalAlignment.Right, 20);
        }

        float yd = Gora + NaKolumne * Wiersz + 8;
        L(30, yd, 730, yd, Ramka, 1.2f);
        T(30, yd + 20, "✓ = meldunek o kontakcie, zalicza zadanie misji. Na końcu listy: wynik ataku na okręt.", 11, Pieczec, fontO);
        T(30, yd + 38, "Odpowiedź: VP2 DE NBZ R ... K. Baza podaje namiar (QTE) i odległość z namierzania, kurs do bazy,", 10, Druk);
        T(30, yd + 52, "wiatr, stan morza, godzinę, ETA. Niezrozumiałe: AGN / SAY AGAIN — nadaj jeszcze raz.", 10, Druk);
        if (Nakladka) RysujPrzyciski();
    }

    // przyciski na dole kartki (jednostki arkusza)
    static readonly Rect2 PrzNadaj = new(30, 950, 250, 30), PrzPrzerwij = new(290, 950, 150, 30);

    void Prostokat(Rect2 r, Color tlo, Color ramka)
    {
        var rr = new Rect2(p0 + r.Position * sk, r.Size * sk);
        DrawRect(rr, tlo); DrawRect(rr, ramka, false, 2);
    }

    void RysujPrzyciski()
    {
        bool nadaje = Automat >= 0;
        var szary = new Color(0.55f, 0.53f, 0.48f);
        int nr = Math.Clamp(Wybrana, 0, RadioDepesze.Lista.Count - 1) + 1;
        Prostokat(PrzNadaj, nadaje ? new Color(0.85f, 0.82f, 0.72f) : new Color(0.20f, 0.36f, 0.22f), nadaje ? szary : Tusz);
        T(PrzNadaj.Position.X, PrzNadaj.Position.Y + 21, nadaje ? $"NADAJĘ {(int)Automat + 1}… {(Automat - (int)Automat) * 100:F0} %" : $"▶ NADAJ DEPESZĘ {nr}",
            14, nadaje ? szary : Papier, fontB, HorizontalAlignment.Center, PrzNadaj.Size.X);
        Prostokat(PrzPrzerwij, nadaje ? Pieczec : new Color(0.85f, 0.82f, 0.72f), nadaje ? Tusz : szary);
        T(PrzPrzerwij.Position.X, PrzPrzerwij.Position.Y + 21, "■ PRZERWIJ", 14, nadaje ? Papier : szary, fontB, HorizontalAlignment.Center, PrzPrzerwij.Size.X);
        T(452, 961, "klik = wybór · dwuklik / Enter = nadaj", 10, Tusz, fontB);
        T(452, 976, "Backspace = przerwij · M = odłóż kartkę", 10, Tusz, fontB);
    }

    const float DzW = 560;

    /// <summary>Dziennik radiowy na drugiej kartce: godzina, rodzaj (NAD/ODB/DZ/RDR/OBCA), tekst; najnowsze na dole.</summary>
    void RysujDziennik(Vector2 g)
    {
        DrawRect(new Rect2(g, new Vector2(DzW, H) * sk), Papier);
        DrawRect(new Rect2(g + new Vector2(14, 14) * sk, new Vector2(DzW - 28, H - 28) * sk), Ramka, false, 1.5f);
        var stary = p0; p0 = g;
        T(0, 52, "RADIO LOG — DZIENNIK RADIOWY", 16, Tusz, fontB, HorizontalAlignment.Center, DzW);
        T(0, 72, "NAD nadane · ODB odebrane · DZ namiar · RDR radar · OBCA nasłuch", 10, Druk, null, HorizontalAlignment.Center, DzW);
        L(30, 82, DzW - 30, 82, Ramka, 1.2f);
        // zawijanie do ~58 znaków, od końca: ile się zmieści
        var wiersze = new List<(string Tekst, bool Pierwszy, bool Odb)>();
        foreach (var w in Dziennik!)
        {
            bool odb = w.Length > 5 && w[5..].StartsWith("ODB");
            string r = w; bool pierwszy = true;
            while (r.Length > 0)
            {
                int n = Math.Min(r.Length, pierwszy ? 58 : 52);
                if (n < r.Length) { int sp = r.LastIndexOf(' ', n); if (sp > 20) n = sp; }
                wiersze.Add((r[..n].TrimEnd(), pierwszy, odb));
                r = r[n..].TrimStart(); pierwszy = false;
            }
        }
        const float Krok = 19;
        int ile = (int)((H - 130) / Krok);
        int od = Math.Max(0, wiersze.Count - ile);
        if (wiersze.Count == 0) T(30, 110, "(pusto — nadaj depeszę, odbierz bazę, B = namiar)", 11, Olowek, fontO);
        for (int i = od; i < wiersze.Count; i++)
        {
            var (s, pierwszy, odb) = wiersze[i];
            T(pierwszy ? 30 : 74, 104 + (i - od) * Krok, s, 11, odb ? Olowek : Tusz, pierwszy ? fontB : font);
        }
        p0 = stary;
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } b) return;
        var q = (b.Position - p0) / sk;
        if (PrzNadaj.HasPoint(q)) { if (Automat < 0 && Wybrana >= 0) Nadaj?.Invoke(Wybrana); AcceptEvent(); return; }
        if (PrzPrzerwij.HasPoint(q)) { if (Automat >= 0) Przerwij?.Invoke(); AcceptEvent(); return; }
        for (int i = 0; i < RadioDepesze.Lista.Count; i++)
        {
            var p = PozWiersza(i);
            if (q.X >= p.X - 6 && q.X <= p.X + 338 && q.Y >= p.Y && q.Y < p.Y + Wiersz)
            {
                Wybrana = i; Wybrano?.Invoke(i); QueueRedraw();
                if (b.DoubleClick && Automat < 0) Nadaj?.Invoke(i);
                break;
            }
        }
        AcceptEvent();
    }

    /// <summary>Kartka leżąca na stole radiooperatora (współrzędne modelu: blat y 2,989, operator patrzy w +X).</summary>
    public static Node3D NaStole()
    {
        var korzen = new Node3D { Name = "KartkaDepesz" };
        var vp = new SubViewport
        {
            Size = new Vector2I(760, 1000), TransparentBg = false, Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
        };
        vp.AddChild(new KartkaDepesz { Nakladka = false, Size = new Vector2(760, 1000) });
        korzen.AddChild(vp);
        var mat = new StandardMaterial3D { AlbedoTexture = vp.GetTexture(), Roughness = 0.95f, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic };
        var m = new MeshInstance3D { Name = "Kartka", MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        // leży płasko (−90° wokół X), góra kartki od operatora (+X), lekko skośnie
        // wolne miejsce: przed słuchawkami, na prawo od klucza (blat x 0,632–0,80; z 4,95–5,25); góra kartki w lewo (−Z)
        m.Mesh = new QuadMesh { Size = new Vector2(0.152f, 0.20f) };
        m.Basis = new Basis(Vector3.Up, Mathf.DegToRad(8)) * new Basis(Vector3.Right, Mathf.DegToRad(-90));
        m.Position = new Vector3(0.718f, 2.9905f, 5.10f);
        korzen.AddChild(m);
        return korzen;
    }
}
