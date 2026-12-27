// Ekran omówienia po misji (klawisz O): raport z lotu patrolowego dla całej załogi, w formie maszynopisu
// na formularzu US Navy 1944 (wzór gry, nie kopia prawdziwego formularza). Dane: RaportMisji od hosta.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class OmowienieEkran : Control
{
    public RaportMisji? R;
    Font font = null!, fontB = null!;
    static readonly Color Tlo = new(0, 0, 0, 0.72f), Papier = new(0.94f, 0.91f, 0.81f), Ramka = new(0.30f, 0.27f, 0.22f),
        Tusz = new(0.13f, 0.12f, 0.12f), Druk = new(0.32f, 0.30f, 0.27f), Pieczec = new(0.68f, 0.10f, 0.08f, 0.85f),
        Zielona = new(0.10f, 0.42f, 0.16f, 0.85f), Olowek = new(0.15f, 0.22f, 0.50f);

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        var nazwy = new[] { "Courier New", "Courier Prime", "Nimbus Mono PS", "FreeMono", "Liberation Mono", "monospace" };
        font = new SystemFont { FontNames = nazwy, FontWeight = 500 };
        fontB = new SystemFont { FontNames = nazwy, FontWeight = 800 };
        Visible = false;
    }

    public void Pokaz(bool v) { Visible = v && R != null; QueueRedraw(); }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        var w = GetViewportRect().Size;
        if (Size != w) { Position = Vector2.Zero; Size = w; QueueRedraw(); }
    }

    float sk = 1;   // skala czcionek względem arkusza 1000 px wysokości
    Vector2 p0; float szer;

    void T(float x, float y, string s, float rozm, Color c, bool gruba = false, HorizontalAlignment wyr = HorizontalAlignment.Left, float sz = -1)
    {
        if (wyr == HorizontalAlignment.Right && sz > 0) x -= sz;   // x = prawa krawędź
        DrawString(gruba ? fontB : font, p0 + new Vector2(x, y) * sk, s, wyr, sz < 0 ? -1 : sz * sk, (int)(rozm * sk), c);
    }

    void L(float x0, float y0, float x1, float y1, Color c, float g = 1) => DrawLine(p0 + new Vector2(x0, y0) * sk, p0 + new Vector2(x1, y1) * sk, c, g);

    public override void _Draw()
    {
        if (R == null || Size.X < 100 || Size.Y < 100) return;   // headless (host bez okna): nic do rysowania
        DrawRect(new Rect2(Vector2.Zero, Size), Tlo);
        // arkusz 760 × 1000 jednostek, wpasowany w ekran
        sk = Mathf.Min(Size.Y * 0.96f / 1000f, Size.X * 0.96f / 760f);
        szer = 760;
        p0 = new Vector2((Size.X - 760 * sk) / 2, (Size.Y - 1000 * sk) / 2);
        DrawRect(new Rect2(p0, new Vector2(760, 1000) * sk), Papier);
        DrawRect(new Rect2(p0 + new Vector2(14, 14) * sk, new Vector2(732, 972) * sk), Ramka, false, 1.5f);
        DrawRect(new Rect2(p0 + new Vector2(18, 18) * sk, new Vector2(724, 964) * sk), Ramka, false, 0.8f);

        // ---- nagłówek ----
        T(30, 44, "NAVY DEPARTMENT", 12, Druk, true);
        T(30, 60, "PATROL BOMBING SQUADRON TWO HUNDRED TWO (VP-202)", 11, Druk);
        T(730, 44, "WZÓR GRY  PBM-ACA", 11, Druk, false, HorizontalAlignment.Right, 300);
        T(730, 60, R.Koncowy ? "EGZ. Nr 1 — DLA ZAŁOGI" : "WSTĘPNY — LOT TRWA", 11, R.Koncowy ? Druk : Pieczec, true, HorizontalAlignment.Right, 300);
        T(0, 98, "RAPORT Z LOTU PATROLOWEGO", 22, Tusz, true, HorizontalAlignment.Center, 760);
        T(0, 118, "samolot PBM-3D „Mariner” · omówienie dla całej załogi", 12, Druk, false, HorizontalAlignment.Center, 760);
        L(30, 130, 730, 130, Ramka, 1.2f);

        float y = 152;
        Pole(30, y, "1. ZADANIE", $"patrol, sektor {R.SektorNam:000}° / {R.SektorOdlKm:F0} km ({R.SektorOdlKm / 1.852:F0} Mm)");
        if (R.Koncowy && R.OcenaLotu() is var ol && ol != RaportMisji.Ocena.Brak) T(30, y + 40, "   OCENA LOTU:  " + RaportMisji.Slownie(ol), 13, ol is RaportMisji.Ocena.BardzoDobrze or RaportMisji.Ocena.Dobrze ? Zielona : Pieczec, true);
        Pole(30, y + 20, "   GODZ. RAPORTU", RaportMisji.Godz(R.Zegar) + (R.Koncowy ? "" : "   (etap: " + Misja.OpisEtapu(R.Etap) + ")"));
        // pieczęć wyniku
        string wynik = R.Wynik();
        var kol = wynik is "ZADANIE WYKONANE" or "ZAŁOGA URATOWANA" ? Zielona : Pieczec;
        float pw = Mathf.Min(wynik.Length > 30 ? 330 : 290, wynik.Length * 9.5f + 26);
        var pr = new Rect2(p0 + new Vector2(730 - pw, 140) * sk, new Vector2(pw, 42) * sk);
        DrawSetTransform(pr.GetCenter(), -0.05f);
        DrawRect(new Rect2(-pr.Size / 2, pr.Size), kol, false, 3);
        DrawString(fontB, new Vector2(-pr.Size.X / 2, 7 * sk), wynik, HorizontalAlignment.Center, pr.Size.X, (int)(14 * sk), kol);
        DrawSetTransform(Vector2.Zero);

        // ---- 2. przebieg ----
        y = 214;
        Naglowek(y, "2. PRZEBIEG LOTU (czas od odprawy)");
        y += 24;
        Wiersz(y, "start (oderwanie od wody)", R.CzasStartu < 0 ? "nie wystartowano" : "T+ " + RaportMisji.Mm(R.CzasStartu)); y += 18;
        Wiersz(y, "kontakt z okrętem", R.CzasKontaktu < 0 ? "brak — okrętu nie znaleziono"
            : $"T+ {RaportMisji.Mm(R.CzasKontaktu)}   {(R.Wykrycie == "radar" ? "RADAR" : "WZROKOWO")}, {R.OdlWykryciaKm:F1} km, {R.WysWykryciaFt:F0} ft"); y += 18;
        Wiersz(y, "meldunek do bazy (R)", R.CzasMeldunku < 0 ? (R.CzasKontaktu < 0 ? "—" : "NIE ZAMELDOWANO")
            : $"T+ {RaportMisji.Mm(R.CzasMeldunku)}   {RaportMisji.Mm(R.CzasMeldunku - R.CzasKontaktu)} od kontaktu"); y += 18;
        Wiersz(y, "atak na okręt", R.Atak == StanAtaku.Brak ? "—" : Misja.OpisAtaku((int)R.Atak) + (R.Atak is StanAtaku.Zaniechany or StanAtaku.Trwa ? "" : R.WynikZameldowany ? ", wynik zameldowany" : ", wynik NIEZAMELDOWANY")); y += 18;
        Wiersz(y, "wodowanie", !R.Przyziemienie ? "—" : $"{R.OpisWodowania()}, {R.PrzyzOdlBazyKm:F1} km od bazy" + (R.CzasWodowania >= 0 ? $", koniec T+ {RaportMisji.Mm(R.CzasWodowania)}" : "")); y += 18;
        Wiersz(y, "paliwo", $"zużyto {R.PaliwoZuzyteGal:F0} gal, zostało {R.PaliwoZostaloGal:F0} gal" + (R.ZrzuconoGal > 1 ? $", zrzucono {R.ZrzuconoGal:F0} gal" : "")); y += 18;

        // ---- 3. stanowiska ----
        y += 12;
        Naglowek(y, "3. OCENA STANOWISK");
        y += 22;
        float[] kx = { 30, 175, 300, 440 };
        T(kx[0], y, "STANOWISKO", 10, Druk, true); T(kx[1], y, "GRACZ", 10, Druk, true); T(kx[2], y, "OCENA", 10, Druk, true); T(kx[3], y, "UWAGI", 10, Druk, true);
        L(30, y + 5, 730, y + 5, Ramka, 0.8f);
        y += 20;
        string pil = $"wodowanie: {R.PrzyzVyFpm:F0} ft/min, {R.PrzyzG:F1} g, {R.PrzyzIasKt:F0} kt";
        string pil1 = $"przechylenie {Math.Abs(R.PrzyzPrzeDeg):F0}°, pochylenie {R.PrzyzPochDeg:F0}°" + (R.Odbicia > 0 ? $", odbicia: {R.Odbicia}" : "");
        string pil2 = $"w locie {R.MinNz:F1}…{R.MaxNz:F1} g, maks. {R.MaxIasKt:F0} kt";
        string piloci = Gracz("pilot"), drugi = Gracz("drugi pilot");
        y = Stanowisko(y, "piloci", drugi == "—" ? piloci : $"{piloci} / {drugi}", R.OcenaWodowania(), R.Przyziemienie ? new[] { pil, pil1, pil2 } : new[] { "nie wodowano", pil2 });
        y = Stanowisko(y, "radiooperator", Gracz("radiooperator"), R.OcenaMeldunku(), new[]
        {
            R.CzasKontaktu < 0 ? "nie było czego meldować" : R.CzasMeldunku < 0 ? "kontakt niezameldowany" : $"meldunek {RaportMisji.Mm(R.CzasMeldunku - R.CzasKontaktu)} po kontakcie",
            $"potwierdzenia bazy: {R.Depesze}" + (R.LampyZuzyte > 0 ? $", lampy z zapasu: {R.LampyZuzyte}" : ""),
        });
        y = Stanowisko(y, "nawigator", R.NawJest ? R.NawKto : Gracz("nawigator"), R.OcenaNawigacji(), !R.NawJest
            ? new[] { R.Koncowy ? "stanowisko nieobsadzone" : "wynik po zakończeniu misji" }
            : new[]
            {
                R.NawPrzyKontakcieKm >= 0 ? $"błąd pozycji przy kontakcie {R.NawPrzyKontakcieKm:F1} km" : "kontaktu nie było",
                $"błąd zliczenia: średni {R.NawSredniKm:F1}, maks. {R.NawMaxKm:F1} km",
                $"na wodowaniu {R.NawKoncowyKm:F1} km, fixy w locie: {R.NawFixy}",
            });
        y = Stanowisko(y, "operator radaru", Gracz("operator radaru"), R.OcenaWykrycia(), new[]
        {
            R.CzasKontaktu < 0 ? "brak echa celu" : R.Wykrycie == "radar" ? $"echo z {R.OdlWykryciaKm:F1} km (możliwe {R.ZasiegRadaruKm:F0} km)" : "radar nie wykrył — okręt zobaczono z okien",
            R.RadarSlaby ? "słaby magnetron (zasięg o połowę)" : "",
        });
        if (R.Atak != StanAtaku.Brak) y = Stanowisko(y, "bombardier", Gracz("bombardier"), R.OcenaAtaku(), new[]
        {
            $"bomby: {R.BombyZrzucone} zrzucone, {R.BombyTrafione} trafione, {R.BombyBliskie} przy burcie",
            $"torpedy: {R.TorpedyZrzucone} zrzucone, {R.TorpedyTrafione} trafione",
        });
        y = Stanowisko(y, "mechanik", Gracz("mechanik"), R.OcenaAwarii("MECH"), new[]
        {
            $"paliwo: {R.PaliwoZuzyteGal:F0} gal zużyte, głowice maks. {R.MaxGlowicC:F0}°C",
            AwarieStanowiska("MECH"),
        });

        // ---- 4. awarie ----
        y += 10;
        Naglowek(y, $"4. AWARIE I USTERKI ({R.Awarie.Count})   ocena: {RaportMisji.Slownie(R.OcenaAwarii())}");
        y += 22;
        if (R.Awarie.Count == 0) { T(40, y, "brak", 12, Tusz); y += 18; }
        else
        {
            T(30, y, "CZAS", 10, Druk, true); T(100, y, "AWARIA", 10, Druk, true); T(330, y, "KTO", 10, Druk, true); T(410, y, "CO ZROBIONO", 10, Druk, true);
            L(30, y + 5, 730, y + 5, Ramka, 0.8f);
            y += 18;
            int ile = 0;
            foreach (var a in R.Awarie)
            {
                if (y > 870) { T(40, y, $"… i {R.Awarie.Count - ile} więcej", 11, Druk); y += 16; break; }
                var aw = (Awaria)a.A;
                string co = a.Usunieta >= 0 ? $"usunięta po {RaportMisji.Mm(a.Usunieta - a.Od)}"
                    : a.Opanowana >= 0 ? $"opanowana po {RaportMisji.Mm(a.Opanowana - a.Od)}"
                    : RaportMisji.Zawsze(aw) ? "nienaprawialna w locie" : "NIE OPANOWANO";
                if (a.Skutek != "") co += " · " + a.Skutek;
                bool zle = co.StartsWith("NIE") || a.Skutek.Contains("zatarty");
                T(30, y, "T+" + (int)(a.Od / 60) + "′", 11, Tusz);
                T(100, y, DziennikLotu.Nazwa(aw), 11, Tusz);
                T(330, y, DziennikLotu.Kto(aw), 11, Tusz);
                T(410, y, co, 11, zle ? Pieczec : Olowek, zle);
                y += 16; ile++;
            }
        }

        // ---- 5. stan samolotu ----
        y += 10;
        Naglowek(y, "5. STAN SAMOLOTU PO LOCIE");
        y += 22;
        var st = new List<string>();
        if (R.SkrzydloUrwane) st.Add("SKRZYDŁO URWANE");
        if (R.SilnikUrwany && !R.SkrzydloUrwane) st.Add("SILNIK URWANY");
        if (R.OgonUrwany) st.Add("USTERZENIE URWANE");
        if (R.KadlubRozbity) st.Add("KADŁUB ROZBITY, ZATONĄŁ");
        if (R.SilnikiZniszczone > 0) st.Add($"silniki zniszczone: {R.SilnikiZniszczone}");
        if (R.PlywakUrwany) st.Add("pływak oderwany");
        if (R.PogiecieCm > 1) st.Add($"skrzydło pogięte {R.PogiecieCm:F0} cm");
        if (R.WodaT > 0.05) st.Add($"woda w kadłubie {R.WodaT:F1} t");
        if (R.PrzyzG > 2.2) st.Add("pęknięte dno");
        if (R.MaxGlowicC > Granice.GlowiceStart) st.Add($"silniki przegrzane ({R.MaxGlowicC:F0}°C)");
        T(40, y, st.Count == 0 ? "bez uszkodzeń — gotów do następnego lotu" : string.Join(", ", st), 12, st.Count == 0 ? Tusz : Pieczec, st.Count > 0);

        // ---- 6. uwagi do omówienia (ołówkiem, jak dopisek dowódcy eskadry) ----
        y += 30;
        Naglowek(y, "6. UWAGI DO OMÓWIENIA");
        y += 22;
        foreach (var u in R.Wskazowki())
        {
            if (y > 895) break;
            foreach (var w in Zawin(u, 88)) { if (y > 895) break; T(40, y, w, 12, Olowek); y += 16; }
            y += 3;
        }

        // ---- załoga i podpis ----
        float yz = 930;
        L(30, yz - 18, 730, yz - 18, Ramka, 0.8f);
        var zal = new List<string>();
        foreach (var (s, n, stan) in R.Zaloga) zal.Add($"{n} ({s}{(stan > 0 ? ", " + RanyZalogi.Stopnie[Math.Min(stan, 3)].ToUpperInvariant() : "")})");
        T(30, yz, "ZAŁOGA: " + (zal.Count == 0 ? "—" : string.Join(", ", zal)), 10, Druk, false, HorizontalAlignment.Left, 700);
        T(30, yz + 32, "Dowódca samolotu:", 11, Tusz);
        T(205, yz + 30, Gracz("pilot"), 15, Olowek);   // „podpis”
        L(200, yz + 36, 400, yz + 36, Ramka, 0.6f);
        T(730, yz + 32, "O — zamknij", 10, Druk, false, HorizontalAlignment.Right, 340);
    }

    void Pole(float x, float y, string et, string v) { T(x, y, et, 11, Druk, true); T(x + 150, y, v, 12, Tusz); }
    void Naglowek(float y, string s) { T(30, y, s, 13, Tusz, true); L(30, y + 5, 730, y + 5, Ramka, 1); }
    void Wiersz(float y, string et, string v) { T(40, y, et, 11, Druk); T(250, y, v, 12, Tusz); }

    float Stanowisko(float y, string nazwa, string gracz, RaportMisji.Ocena o, string[] uwagi)
    {
        T(30, y, nazwa, 12, Tusz, true);
        T(175, y, gracz, 11, Tusz);
        var kol = o switch { RaportMisji.Ocena.BardzoDobrze or RaportMisji.Ocena.Dobrze => Zielona, RaportMisji.Ocena.Niedostatecznie => Pieczec, _ => Olowek };
        T(300, y, RaportMisji.Slownie(o), 11, kol, true);
        float yy = y;
        foreach (var u in uwagi) { if (u == "") continue; T(440, yy, u, 10, Olowek, false, HorizontalAlignment.Left, 290); yy += 14; }
        float nast = Mathf.Max(y + 20, yy + 6);
        L(30, nast - 13, 730, nast - 13, new Color(Ramka, 0.25f), 0.6f);
        return nast;
    }

    static IEnumerable<string> Zawin(string s, int max)
    {
        var akt = "";
        foreach (var w in s.Split(' '))
        {
            if (akt.Length + w.Length + 1 > max && akt != "") { yield return akt; akt = "   " + w; }
            else akt = akt == "" ? w : akt + " " + w;
        }
        if (akt != "") yield return akt;
    }

    string Gracz(params string[] stanowiska)
    {
        foreach (var s in stanowiska)
            foreach (var (st, n, _) in R!.Zaloga) if (st == s) return n;
        return "—";
    }

    string AwarieStanowiska(string kto)
    {
        int n = 0, ok = 0;
        foreach (var a in R!.Awarie)
            if (DziennikLotu.Kto((Awaria)a.A).Contains(kto)) { n++; if (a.Usunieta >= 0 || a.Opanowana >= 0 || RaportMisji.Zawsze((Awaria)a.A)) ok++; }
        return n == 0 ? "bez awarii w instalacjach" : $"awarie: {ok} z {n} opanowane";
    }
}
