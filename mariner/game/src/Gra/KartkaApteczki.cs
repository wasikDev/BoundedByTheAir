// Otwarta apteczka na ekranie (od 2026-12-26): z lewej karta rannego (kto, stan, części ciała), z prawej rozpięta torba z tym, co w niej zostało.
// Klik w rzecz = użyj jej na wybranej ranie (albo na najgorszej, której pomoże); trwa to parę sekund, sam sobie dwa razy dłużej.
// Zamyka: J, prawy przycisk albo klik obok. Zasady środków: Sim/Apteczka.cs; kto kogo i czym: Gra/ApteczkaGra.cs (decyduje host).
// Obraz: tools/models/apteczka.py. Z pełnego obrazu wycina się tylko przegrody, w których coś jest.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class KartkaApteczki : Control
{
    public sealed record Pacjent(long Id, string Nazwa, ZdrowieZalogi Z);

    public bool Otwarta { get; private set; }
    /// <summary>Kogo, czym, w którą część ciała.</summary>
    public event Action<long, SrodekMed, int>? Uzyto;
    public event Action<SrodekMed>? Zaczeto;   // dźwięk opatrywania
    public Vector2? Wymus;    // zrzuty: kursor na stałe (układ kartki)

    Apteczka? zestaw; List<Pacjent> pacjenci = new(); long moje, wybrany;
    int czesc = -1, naCzesci = -1, naRzeczy = -1;
    int wToku = -1, wTokuCzesc; double postep, czasUzycia;
    string uwaga = ""; double uwagaT; bool zamknij;
    Font gruby = null!, zwykly = null!; StyleBoxTexture papier = null!; Texture2D pelna = null!, pusta = null!;

    // układ przy ekranie 900 px wysokości; większy ekran powiększa całość
    const float Szer = 1270, Wys = 660, SzerKarty = 390, Brzeg = 20, TorbaX = SzerKarty + 20, SzerTorby = Szer - TorbaX;
    static readonly Vector2 Obraz = new(1440, 888);
    static float SkalaObrazu => SzerTorby / Obraz.X;
    static float WysTorby => Obraz.Y * SkalaObrazu;
    // przegrody w pikselach obrazu, w kolejności SrodekMed (KOMORKI w apteczka.py z zapasem na cień kieszeni)
    static readonly Rect2[] Przegrody =
    {
        new(372, 474, 316, 354), new(372, 60, 316, 414), new(44, 60, 322, 414), new(44, 474, 322, 354), new(756, 60, 210, 414),
        new(966, 60, 211, 414), new(1177, 60, 217, 414), new(756, 474, 312, 354), new(1068, 474, 326, 354),
    };
    static readonly string[] Krotko = { "plaster", "mały opatrunek", "duży opatrunek", "opaska uciskowa", "morfina", "sulfanilamid", "sulfadiazyna", "maść na oparzenia", "amoniak" };
    const float WierszeY = 292, Wiersz = 45;
    static readonly Color Tusz = new(0.17f, 0.13f, 0.08f), Braz = new(0.42f, 0.33f, 0.18f), Czerwony = new(0.60f, 0.10f, 0.07f), Zaznaczenie = new(0.80f, 0.62f, 0.25f, 0.55f), Linia = new(0.42f, 0.33f, 0.18f, 0.5f);

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
        gruby = IkonyAlarmow.Maszyna(true); zwykly = IkonyAlarmow.Maszyna(false);
        papier = new StyleBoxTexture { Texture = GD.Load<Texture2D>("res://assets/hud/kartka.png") };
        papier.SetTextureMarginAll(14); papier.SetExpandMarginAll(8);
        pelna = GD.Load<Texture2D>("res://assets/apteczka/APTECZKA_pelna.jpg"); pusta = GD.Load<Texture2D>("res://assets/apteczka/APTECZKA_pusta.jpg");
    }

    float Skala { get { var v = GetViewportRect().Size; return Mathf.Min(Mathf.Clamp(v.Y / 900, 0.6f, 2f), v.X / (Szer + 40)); } }
    Vector2 Rog => (GetViewportRect().Size - new Vector2(Szer, Wys) * Skala) / 2;
    Vector2 Kursor => Wymus ?? (GetViewport().GetMousePosition() - Rog) / Skala;

    public void Otworz(long naKogo, long mojeId)
    {
        moje = mojeId; wybrany = naKogo; czesc = -1; wToku = -1; uwaga = ""; zamknij = false;
        Otwarta = true; Visible = true; MouseFilter = MouseFilterEnum.Stop;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Input.WarpMouse(Rog + new Vector2(TorbaX + SzerTorby / 2, WysTorby / 2) * Skala);
    }

    public void Zamknij() { Otwarta = Visible = false; wToku = -1; Wymus = null; MouseFilter = MouseFilterEnum.Ignore; }

    /// <summary>Co klatkę, gdy otwarta: zestaw i ludzie w zasięgu. False = trzeba zamknąć (gracz kliknął obok albo nie ma już kogo leczyć).</summary>
    public bool Aktualizuj(Apteczka z, List<Pacjent> obok, double dt)
    {
        zestaw = z; pacjenci = obok;
        if (zamknij || obok.Count == 0) return false;
        if (Kto() == null) { wybrany = obok[0].Id; czesc = -1; wToku = -1; }
        uwagaT -= dt;
        var p = Kto()!;
        if (wToku >= 0)
        {   // ranny mógł umrzeć albo ktoś inny już go opatrzył
            if (!p.Z.Pasuje((SrodekMed)wToku, wTokuCzesc)) wToku = -1;
            else if ((postep += dt) >= czasUzycia) { Uzyto?.Invoke(p.Id, (SrodekMed)wToku, wTokuCzesc); wToku = -1; }
        }
        var k = Kursor;
        naRzeczy = naCzesci = -1;
        for (int i = 0; i < Przegrody.Length; i++) if (NaEkranie(Przegrody[i]).HasPoint(k)) naRzeczy = i;
        for (int i = 0; i < ZdrowieZalogi.Czesci; i++) if (WierszCzesci(i).HasPoint(k)) naCzesci = i;
        QueueRedraw();
        return true;
    }

    Pacjent? Kto() => pacjenci.Find(p => p.Id == wybrany);
    static Rect2 NaEkranie(Rect2 r) => new(new Vector2(TorbaX, 0) + r.Position * SkalaObrazu, r.Size * SkalaObrazu);
    static Rect2 WierszCzesci(int i) => new(Brzeg + 96, WierszeY + i * Wiersz, SzerKarty - 2 * Brzeg - 96, Wiersz - 3);
    Rect2 Zakladka(int i) { float w = (SzerKarty - 2 * Brzeg) / Mathf.Max(1, Mathf.Min(4, pacjenci.Count)); return new(Brzeg + i * w, 52, w - 4, 30); }

    /// <summary>Gdzie trafi środek: wybrana część ciała, a gdy tam nie pasuje, najgorsza rana, której pomoże.</summary>
    int Cel(ZdrowieZalogi z, SrodekMed s) => !Apteczka.Srodki[(int)s].Miejscowy ? -1 : z.Pasuje(s, czesc) ? czesc : z.Najlepsza(s);
    bool Pomoze(ZdrowieZalogi z, SrodekMed s) => z.Pasuje(s, Cel(z, s));

    public override void _GuiInput(InputEvent e)
    {
        if (!Otwarta || e is not InputEventMouseButton b) return;
        AcceptEvent();
        if (!b.Pressed) return;
        if (b.ButtonIndex == MouseButton.Right) { zamknij = true; return; }
        if (b.ButtonIndex != MouseButton.Left || zestaw == null || Kto() is not { } p) return;
        var k = Kursor;
        for (int i = 0; i < Mathf.Min(4, pacjenci.Count); i++) if (Zakladka(i).HasPoint(k)) { wybrany = pacjenci[i].Id; czesc = -1; wToku = -1; return; }
        if (naCzesci >= 0) { czesc = czesc == naCzesci ? -1 : naCzesci; return; }
        if (naRzeczy >= 0) { Wez(p, (SrodekMed)naRzeczy); return; }
        if (!new Rect2(0, 0, Szer, Wys).HasPoint(k)) zamknij = true;
    }

    void Wez(Pacjent p, SrodekMed s)
    {
        if (wToku >= 0) return;
        int c = Cel(p.Z, s);
        bool zdejmuje = s == SrodekMed.Opaska && c >= 0 && p.Z.Opaska[c];
        uwagaT = 3;
        if (zestaw!.Ile[(int)s] == 0 && !zdejmuje) { uwaga = "Tego już nie ma w tej apteczce."; return; }
        if (!p.Z.Pasuje(s, c)) { uwaga = $"{Apteczka.Srodki[(int)s].Nazwa}: nic tu nie pomoże."; return; }
        uwagaT = 0; wToku = (int)s; wTokuCzesc = c; postep = 0; czasUzycia = Apteczka.Srodki[(int)s].Czas * (p.Id == moje ? 2 : 1);
        Zaczeto?.Invoke(s);
    }

    // ---------------- rysunek ----------------
    void Napis(Font f, Vector2 p, string t, int rozm, Color k, float szer = -1, HorizontalAlignment wyr = HorizontalAlignment.Left)
    {
        while (szer > 0 && rozm > 9 && f.GetStringSize(t, HorizontalAlignment.Left, -1, rozm).X > szer) rozm--;
        DrawString(f, p, t, wyr, szer, rozm, k);
    }

    public override void _Draw()
    {
        if (!Otwarta || zestaw == null || Kto() is not { } p) return;
        DrawRect(new Rect2(Vector2.Zero, GetViewportRect().Size), new Color(0, 0, 0, 0.35f));
        DrawSetTransform(Rog, 0, Vector2.One * Skala);
        Karta(p); Torba(p); Opis(p);
        DrawSetTransform(Vector2.Zero);
    }

    static string Bol(double b) => b < 0.08 ? "brak" : b < 0.25 ? "lekki" : b < 0.5 ? "silny" : "bardzo silny";

    static (string Tekst, bool Zle) StanCzesci(ZdrowieZalogi z, int i)
    {
        if (z.Rana[i] == 0) return ("", false);
        string rana = z.Oparzona[i] && !z.Krwawi[i] ? "oparzenie" : z.Rana[i] switch { 1 => "lekka", 2 => "ciężka", _ => "krytyczna" };
        if (z.Opaska[i]) return ($"{rana}, opaska uciskowa", z.Krwawi[i]);
        if (z.Przesiaka[i]) return ($"{rana}, opatrunek przesiąka", true);
        if (z.Krwawi[i]) return ($"{rana}, KRWAWI", true);
        if (z.Oparzona[i]) return ("oparzenie", true);
        if (!z.Opatrzona[i]) return ("stłuczenie", false);
        return ($"{rana}, opatrzona{(z.Rana[i] >= 2 && !z.Odkazona[i] ? ", bez sulfy" : "")}", false);
    }

    void Karta(Pacjent p)
    {
        var z = p.Z;
        DrawStyleBox(papier, new Rect2(0, 0, SzerKarty, Wys));
        float w = SzerKarty - 2 * Brzeg;
        Napis(gruby, new Vector2(Brzeg, 34), "KARTA RANNEGO", 21, Tusz);
        for (int i = 0; i < Mathf.Min(4, pacjenci.Count); i++)
        {
            var r = Zakladka(i);
            if (pacjenci[i].Id == wybrany) DrawRect(r, Zaznaczenie);
            DrawRect(r, Linia, false, 1.5f);
            Napis(gruby, r.Position + new Vector2(5, 21), pacjenci[i].Id == moje ? "Ja" : pacjenci[i].Nazwa, 16, Tusz, r.Size.X - 10, HorizontalAlignment.Center);
        }
        string stan = z.Zabity ? "NIE ŻYJE" : z.SpiPoMorfinie ? "śpi po morfinie" : z.Nieprzytomny ? "NIEPRZYTOMNY" : "przytomny";
        void Pole(int nr, string co, string ile, bool zle)
        {
            float y = 108 + nr * 27;
            Napis(zwykly, new Vector2(Brzeg, y), co, 16, Braz); Napis(gruby, new Vector2(Brzeg + 118, y), ile, 17, zle ? Czerwony : Tusz, w - 118);
            DrawLine(new Vector2(Brzeg + 114, y + 6), new Vector2(SzerKarty - Brzeg, y + 6), Linia, 1);
        }
        Pole(0, "Stan", stan, z.Zabity || z.Nieprzytomny);
        Pole(1, "Krew", $"{z.Krew * 100:F0} %{(z.Krwawiacy ? ", ubywa" : "")}", z.Krew < 0.75);
        Pole(2, "Ból", Bol(z.Bol), z.Bol >= 0.25);
        Pole(3, "Morfina", z.Morfina < 0.1 ? "nie podano" : z.Morfina < 1.2 ? "działa" : "ZA DUŻO", z.Morfina >= 1.2);
        Pole(4, "Zakażenie", z.Zakazony ? "rana się jątrzy" : "nie ma", z.Zakazony);
        Pole(5, "Ciepło", $"{z.Cieplo:F1} °C{(z.Koc ? ", w kocu" : z.Mokry > 0.4 ? ", przemoczony" : "")}", z.Cieplo < 35);
        Napis(zwykly, new Vector2(Brzeg, WierszeY - 12), "Kliknij część ciała albo od razu środek.", 14, Braz, w);

        Sylwetka(z);
        for (int i = 0; i < ZdrowieZalogi.Czesci; i++)
        {
            var r = WierszCzesci(i); var (t, zle) = StanCzesci(z, i);
            if (i == czesc) DrawRect(r, Zaznaczenie); else if (i == naCzesci) DrawRect(r, new Color(Zaznaczenie, 0.25f));
            Napis(gruby, r.Position + new Vector2(8, 18), ZdrowieZalogi.Nazwy[i], 16, z.Rana[i] > 0 ? Tusz : new Color(Braz, 0.7f));
            Napis(zwykly, r.Position + new Vector2(8, 35), t == "" ? "—" : t, 14, zle ? Czerwony : Braz, r.Size.X - 12);
        }
    }

    /// <summary>Szkic człowieka z przodu: lewa strona rannego jest po prawej stronie rysunku.</summary>
    void Sylwetka(ZdrowieZalogi z)
    {
        var o = new Vector2(Brzeg + 44, WierszeY + 20);
        void Czesc(int i, params Vector2[] pkt)
        {
            for (int k = 0; k < pkt.Length; k++) pkt[k] += o;
            var kol = z.Rana[i] == 0 ? new Color(0.62f, 0.52f, 0.34f, 0.35f) : z.Krwawi[i] && !z.Opaska[i] ? new Color(0.66f, 0.10f, 0.07f, 0.95f) : z.Opatrzona[i] ? new Color(0.93f, 0.90f, 0.80f) : new Color(0.80f, 0.42f, 0.16f, 0.85f);
            DrawColoredPolygon(pkt, kol);
            var brzeg = new Vector2[pkt.Length + 1]; pkt.CopyTo(brzeg, 0); brzeg[^1] = pkt[0];
            DrawPolyline(brzeg, i == czesc || i == naCzesci ? Czerwony : Tusz, i == czesc ? 3 : 1.5f, true);
        }
        var glowa = new Vector2[18]; for (int k = 0; k < 18; k++) glowa[k] = new Vector2(13 * Mathf.Cos(k * Mathf.Tau / 18), 16 * Mathf.Sin(k * Mathf.Tau / 18));
        Czesc(0, glowa);
        Czesc(1, new(-9, 20), new(9, 20), new(25, 28), new(21, 74), new(-21, 74), new(-25, 28));
        Czesc(2, new(-21, 76), new(21, 76), new(22, 118), new(-22, 118));
        foreach (int s in new[] { 1, -1 })
        {
            Czesc(s > 0 ? 3 : 4, new(s * 27, 29), new(s * 36, 38), new(s * 42, 90), new(s * 44, 136), new(s * 36, 138), new(s * 32, 92), new(s * 25, 60));
            Czesc(s > 0 ? 5 : 6, new(s * 1.5f, 120), new(s * 22, 120), new(s * 21, 190), new(s * 17, 262), new(s * 22, 272), new(s * 4, 272), new(s * 5, 190));
        }
    }

    void Torba(Pacjent p)
    {
        DrawTextureRect(pusta, new Rect2(TorbaX, 0, SzerTorby, WysTorby), false);
        for (int i = 0; i < Przegrody.Length; i++)
        {
            var r = NaEkranie(Przegrody[i]); int ile = zestaw!.Ile[i]; bool pomoze = Pomoze(p.Z, (SrodekMed)i);
            if (ile > 0) DrawTextureRectRegion(pelna, r, Przegrody[i], pomoze ? Colors.White : new Color(0.62f, 0.62f, 0.62f));
            if (i == naRzeczy || i == wToku) DrawRect(r.Grow(-3), new Color(0.95f, 0.80f, 0.40f, 0.9f), false, 2.5f);
            // płócienna metka z liczbą sztuk na kieszeni
            var m = new Rect2(r.Position + new Vector2(8, r.Size.Y - 58), new Vector2(r.Size.X - 16, 24));
            string t = $"{Krotko[i]}  ×{ile}";
            DrawRect(m, new Color(0.84f, 0.78f, 0.60f, ile > 0 ? 0.95f : 0.5f));
            Napis(gruby, m.Position + new Vector2(5, 17), t, 15, ile > 0 ? Tusz : Braz, m.Size.X - 10, HorizontalAlignment.Center);
            if (i == wToku) DrawRect(new Rect2(m.Position + new Vector2(0, 26), new Vector2(m.Size.X * (float)Math.Min(1, postep / czasUzycia), 7)), new Color(0.95f, 0.75f, 0.25f));
        }
    }

    void Opis(Pacjent p)
    {
        float y0 = WysTorby + 14, w = SzerTorby - 2 * Brzeg, x = TorbaX + Brzeg;
        DrawStyleBox(papier, new Rect2(TorbaX, y0, SzerTorby, Wys - y0));
        int i = wToku >= 0 ? wToku : naRzeczy;
        if (i < 0)
        {
            Napis(gruby, new Vector2(x, y0 + 32), uwagaT > 0 ? uwaga : "Wybierz, czego użyć.", 18, uwagaT > 0 ? Czerwony : Tusz, w);
            Napis(zwykly, new Vector2(x, y0 + 60), "Przygaszone rzeczy temu rannemu teraz nie pomogą. J albo prawy przycisk zamyka apteczkę.", 15, Braz, w);
            return;
        }
        var d = Apteczka.Srodki[i]; int c = wToku >= 0 ? wTokuCzesc : Cel(p.Z, (SrodekMed)i);
        string kogo = p.Id == moje ? "sobie" : p.Nazwa, gdzie = c >= 0 ? $", {ZdrowieZalogi.Nazwy[c]}" : "";
        double czas = d.Czas * (p.Id == moje ? 2 : 1);
        string stan = wToku >= 0 ? $"{kogo}{gdzie}: {postep:F1} / {czasUzycia:F0} s" : !p.Z.Pasuje((SrodekMed)i, c) ? "teraz nic nie da" : $"{kogo}{gdzie}, {czas:0.#} s";
        Napis(gruby, new Vector2(x, y0 + 28), d.Nazwa, 18, Tusz, 300); Napis(gruby, new Vector2(x + 310, y0 + 28), uwagaT > 0 ? uwaga : stan, 16, uwagaT > 0 || wToku >= 0 ? Czerwony : Braz, w - 310, HorizontalAlignment.Right);
        string ostrz = i != (int)SrodekMed.Morfina ? "" : p.Z.Morfina > 1.3 ? "UWAGA: kolejna dawka może zabić!" : p.Z.Morfina > 0.55 ? "UWAGA: druga dawka teraz go uśpi." : p.Z.Rana[0] >= 2 ? "UWAGA: ciężka rana głowy — morfina go uśpi." : "";
        DrawMultilineString(zwykly, new Vector2(x, y0 + 52), (ostrz == "" ? "" : ostrz + " ") + d.Opis, HorizontalAlignment.Left, w, 15, 3, ostrz == "" ? Tusz : Czerwony);
    }
}
