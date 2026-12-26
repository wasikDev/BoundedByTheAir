// Arkusz nawigatora: stół z mapą, klawisz M. Przebudowa 2026-12-26 (user: „mało intuicyjny i trochę przeterminowany”): przyciski zamiast
// ukrytych skrótów, pasek „TERAZ” z następną czynnością, liczenie kursu z wiatrem i wysyłanie go pilotom na ekran.
// Zasada zostaje: mapa NIE pokazuje prawdziwej pozycji samolotu. Pozycja zliczona (ZL) idzie z kompasu, prędkości rzeczywistej i wiatru
// (z kartki albo zmierzonego dryfometrem) i rozjeżdża się, dopóki nawigator nie przyjmie pozycji z radaru (baza, atol), radia (namiar BZ)
// albo nie zaznaczy jej sam. Prawdziwy ślad pokazuje się dopiero po zakończeniu misji. Rachunki i podpowiedzi: Sim/Nawigowanie.cs.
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
    /// <summary>Pozycja do przyjęcia: gdzie byliśmy, gdy ją zmierzono, co pokazywało wtedy ZL (różnica = poprawka na teraz), skąd, godzina.</summary>
    public (Vector2 P, Vector2 Zl, string Skad, double Czas)? Kandydat;
    public Nawigowanie.Cel Cel = Nawigowanie.Cel.Sektor;
    public int NrTrasy;                              // punkt trasy, do którego teraz lecimy
    public double KursPodany = -1, KursPodanyCzas; int podanyKlucz = -1;   // ostatni kurs wysłany pilotom i dla którego celu
    public (double Z, double Kt, double Czas)? Zmierzony;   // wiatr z dryfometru na wysokości pomiaru
    public const double WiatrWaznyS = 3600;          // potem znów wiatr z kartki (zgadnięte)
    double zegar; bool atakPoprz; float[]? tel;
    public readonly List<(Vector2 Od, Vector2 Punkt, double Czas)> Kontakty = new();   // od operatora radaru (B przy radarze)
    public readonly List<float> Bledy = new();      // omówienie: odległość pozycji zliczonej od prawdziwej (m), co 15 s lotu
    public float BladPrzyKontakcie = -1;             // m: co nawigator podałby w meldunku o kontakcie
    public float Znos, PredkoscNadWoda;              // z dryfometru (°, + = w prawo; kt)
    public bool DryfometrWidzi;
    public float LeciRowno;                          // s bez zakrętu: w zakręcie znos nic nie mówi
    public bool MoznaMierzyc => DryfometrWidzi && LeciRowno > 4;
    int etapPoprz = -1;
    double dozapisu;
    Vector2 pozPoprz; bool maPoprz; Vector2 vZiemi;

    public void Krok(double dt, float[]? t, Vector2 poz)
    {
        if (t == null || t.Length < Tel.Ile || dt <= 0) return;
        tel = t; zegar = t[Tel.Zegar];
        int etap = (int)t[Tel.MisjaEtap];
        bool naWodzie = t[Tel.NaWodzie] > 0.5f;
        // nowa misja albo postój w bazie: załoga wie, gdzie jest (boja tendera)
        if (etap == (int)EtapMisji.Odprawa && (etapPoprz != etap || naWodzie))
        {
            if (etapPoprz != etap && etapPoprz >= 0) { Zmierzony = null; Kandydat = null; KursPodany = -1; podanyKlucz = -1; Trasa.Clear(); NrTrasy = 0; }
            if (etapPoprz != etap) { SladZliczony.Clear(); SladPrawdziwy.Clear(); Ustalone.Clear(); Bledy.Clear(); if (etapPoprz >= 0) { Namiary.Clear(); Kontakty.Clear(); } BladPrzyKontakcie = -1; }
            UstalPozycje(poz, t[Tel.Zegar], dopisz: etapPoprz != etap);
        }
        if (etap == (int)EtapMisji.Kontakt && etapPoprz == (int)EtapMisji.Patrol) BladPrzyKontakcie = (Zliczona - poz).Length();
        // cel idzie za misją (gracz może go zmienić): sektor → okręt → baza
        bool atak = (EtapMisji)etap == EtapMisji.Zameldowano && ((int)t[Tel.Atak] & 7) == (int)StanAtaku.Trwa;
        if (etap != etapPoprz || atak != atakPoprz)
            Cel = (EtapMisji)etap switch
            {
                EtapMisji.Odprawa => Nawigowanie.Cel.Sektor,
                EtapMisji.Patrol => etapPoprz == (int)EtapMisji.Odprawa ? Cel : Nawigowanie.Cel.Sektor,
                EtapMisji.Kontakt => Nawigowanie.Cel.Okret,
                _ => atak ? Nawigowanie.Cel.Okret : Nawigowanie.Cel.Baza,
            };
        atakPoprz = atak;
        etapPoprz = etap;
        // zliczenie drogi: kurs z kompasu, prędkość rzeczywista i wiatr, jaki zna nawigator
        float k = t[Tel.Kurs];   // radiany
        float v = naWodzie ? 0 : t[Tel.Tas] * (float)Jedn.Kt;
        Zliczona += new Vector2(Mathf.Sin(k), -Mathf.Cos(k)) * v * (float)dt;
        if (!naWodzie)
        {
            var (wz, wkt, _) = WiatrTeraz();
            float a = Mathf.DegToRad((float)wz), w = (float)(wkt * Jedn.Kt);
            Zliczona += new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * w * (float)dt;
            if (Cel == Nawigowanie.Cel.Trasa && NrTrasy < Trasa.Count && (Trasa[NrTrasy] - Zliczona).Length() < 2000) NrTrasy++;   // (zgadnięte) punkt trasy zaliczony z 2 km
        }
        // prędkość nad wodą (z przesunięcia pozycji, wygładzona) → dryfometr
        if (maPoprz)
        {
            var d = (poz - pozPoprz) / (float)dt;
            if (d.Length() < 200) vZiemi = vZiemi.Lerp(d, (float)Math.Min(1, dt * 0.8));
        }
        pozPoprz = poz; maPoprz = true;
        DryfometrWidzi = !naWodzie && t[Tel.NadWoda] < 3500 && vZiemi.Length() > 20;
        LeciRowno = Math.Abs(t[Tel.Prze]) < 0.09f ? LeciRowno + (float)dt : 0;   // przechył do ok. 5°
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

    // ---------------- wiatr ----------------
    public WiatrDnia.Kartka Kartka => tel == null ? new(-1, 0) : WiatrDnia.Kartka.ZKodu((int)tel[Tel.KartkaWiatru]);
    /// <summary>Wiatr z kartki na tę godzinę i wysokość lotu.</summary>
    public (double Z, double Kt) WiatrZKartki()
    {
        if (tel == null || !Kartka.Jest) return (0, 0);
        var (z, kt) = Kartka.Wiatr(Pogoda.Ziarno, zegar / 3600);
        return (z, kt * WiatrDnia.Mnoznik(tel[Tel.NaWodzie] > 0.5f ? 450 : tel[Tel.Wys]));
    }
    public bool WiatrZmierzony => Zmierzony is { } m && zegar - m.Czas < WiatrWaznyS;
    /// <summary>Wiatr, z którym nawigator liczy: świeżo zmierzony, a bez pomiaru z kartki.</summary>
    public (double Z, double Kt, string Skad) WiatrTeraz()
    {
        if (WiatrZmierzony) { var m = Zmierzony!.Value; return (m.Z, m.Kt, $"zmierzony {Godz(m.Czas)}"); }
        var (z, kt) = WiatrZKartki();
        return (z, kt, Kartka.Jest ? "z kartki" : "nieznany");
    }
    public void ZmierzWiatr()
    {
        if (tel == null || !MoznaMierzyc) return;
        var (z, kt) = Nawigowanie.Wiatr(Mathf.RadToDeg(tel[Tel.Kurs]), tel[Tel.Tas], Znos, PredkoscNadWoda);
        Zmierzony = (z, kt, zegar);
    }
    /// <summary>Pomiar wyraźnie nie zgadza się z kartką: czas poprosić bazę o nową (progi zgadnięte).</summary>
    public bool KartkaKlamie
    {
        get
        {
            if (!WiatrZmierzony || !Kartka.Jest) return false;
            var m = Zmierzony!.Value; var (z, kt) = WiatrZKartki();
            return Math.Abs(kt - m.Kt) > 7 || kt > 8 && Math.Abs(Nawigowanie.Roznica(z, m.Z)) > 25;
        }
    }

    // ---------------- cel i kurs ----------------
    static Vector2 Sektor(float[] t) { float n = Mathf.DegToRad(t[Tel.SektorNam]); return new Vector2(Mathf.Sin(n), -Mathf.Cos(n)) * t[Tel.SektorOdl] * 1000; }

    /// <summary>Okręt: ostatni punkt od radaru albo przecięcie dwóch ostatnich namiarów radia (do 20 min od siebie); null = nieznany.</summary>
    public (Vector2 P, string Skad, double Czas)? Okret()
    {
        if (Kontakty.Count > 0) return (Kontakty[^1].Punkt, "radar", Kontakty[^1].Czas);
        int b = -1;
        for (int i = Namiary.Count - 1; i >= 0; i--)
        {
            if (Namiary[i].Stacja != Systemy.StacjaOkret) continue;
            if (b < 0) { b = i; continue; }
            var (n1, n2) = (Namiary[i], Namiary[b]);
            if (n2.Czas - n1.Czas > 1200) break;
            if (Nawigowanie.Przeciecie(n1.Od.X, n1.Od.Y, n1.Rzecz, n2.Od.X, n2.Od.Y, n2.Rzecz) is var (x, z) && new Vector2((float)x, (float)z) is var p && (p - n2.Od).Length() < 200000) return (p, "dwa namiary", n2.Czas);
        }
        return null;
    }

    public Vector2? PunktCelu(Nawigowanie.Cel c) => tel == null ? null : c switch
    {
        Nawigowanie.Cel.Sektor => Sektor(tel),
        Nawigowanie.Cel.Okret => Okret()?.P,
        Nawigowanie.Cel.Baza => new Vector2((float)Misja.PozTenderaX, (float)Misja.PozTenderaZ),
        _ => NrTrasy < Trasa.Count ? Trasa[NrTrasy] : null,
    };

    /// <summary>Kurs z poprawką na wiatr, odległość i czas do wybranego celu; null = cel nieznany.</summary>
    public (double Kurs, double Mm, double Min)? DoCelu()
    {
        if (tel == null || PunktCelu(Cel) is not Vector2 p) return null;
        var (wz, wkt, _) = WiatrTeraz(); var d = p - Zliczona;
        return Nawigowanie.DoPunktu(d.X, d.Y, tel[Tel.NaWodzie] > 0.5f ? 140 : tel[Tel.Tas], wz, wkt);
    }
    int KluczCelu => (int)Cel + (Cel == Nawigowanie.Cel.Trasa ? 10 * NrTrasy : 0);

    /// <summary>Kurs do wysłania pilotom (Siec.PolKurs) albo −1.</summary>
    public int PodajKurs()
    {
        if (DoCelu() is not var (k, mm, min)) return -1;
        KursPodany = Math.Round(k) % 360; KursPodanyCzas = zegar; podanyKlucz = KluczCelu;
        return Nawigowanie.Pakuj(k, mm, min, Cel);
    }

    /// <summary>Trasa szukania „rosnącym kwadratem” od środka sektora (ta sama, którą prowadzi bot).</summary>
    public void SzukajWSektorze()
    {
        if (tel == null) return;
        var s = Sektor(tel);
        Trasa.Clear(); NrTrasy = 0;
        for (int i = 0; i < 8; i++) { var (x, z) = BotyZalogi.PunktKwadratu(i, s.X, s.Y, tel[Tel.SektorNam]); Trasa.Add(new Vector2((float)x, (float)z)); }
        Cel = Nawigowanie.Cel.Trasa;
    }

    public (string Tekst, Nawigowanie.Przycisk P) CoTeraz()
    {
        if (tel == null) return ("", Nawigowanie.Przycisk.Brak);
        var d = DoCelu();
        var (tekst, p) = Nawigowanie.Teraz(new Nawigowanie.Stan
        {
            Etap = (EtapMisji)(int)tel[Tel.MisjaEtap], NaWodzie = tel[Tel.NaWodzie] > 0.5f, Atak = atakPoprz,
            Cel = Cel, CelZnany = d != null, OkretZnany = Okret() != null, WSektorze = (Zliczona - Sektor(tel)).Length() < 5000,
            TrasaZostala = NrTrasy < Trasa.Count, Kurs = d?.Kurs ?? 0, Mm = d?.Mm ?? 0, Min = d?.Min ?? 0,
            KursPodany = KursPodany, PodanyDoCelu = podanyKlucz == KluczCelu, Dryfometr = MoznaMierzyc,
            WiatrWiek = Zmierzony is { } m ? (zegar - m.Czas) / 60 : -1, PozycjaWiek = CzasUstalonej < 0 ? -1 : (zegar - CzasUstalonej) / 60,
            Kandydat = Kandydat is { } k ? $"{k.Skad} {Godz(k.Czas)}" : "", KartkaZla = KartkaKlamie,
        });
        return (tekst, p);
    }

    static string Godz(double s) { int m = (int)(s / 60) % 1440; return $"{m / 60:00}{m % 60:00}"; }

    // ---------------- namiary, kontakty, pozycja ----------------
    /// <summary>Namiar radiowy (° rzeczywiste) z pozycji zliczonej w chwili meldunku; linia obustronna (rama ma dwa minima).
    /// Namiar na znaną stację (baza) daje linię pozycyjną przez stację: ZL zsunięte na nią staje się pozycją do przyjęcia,
    /// a dwie linie z różnych kierunków (starsza przesunięta o drogę przelecianą) przecinają się w naszej pozycji.</summary>
    public void DodajNamiar(float rzecz, int stacja, bool pewny, double czas)
    {
        if (stacja != Systemy.StacjaOkret)
        {
            Vector2? p = null; string skad = "linia BZ";
            for (int i = Namiary.Count - 1; i >= 0 && p == null; i--)
            {
                var n = Namiary[i];
                if (n.Stacja == Systemy.StacjaOkret || czas - n.Czas > 1800) continue;
                var prz = Zliczona - n.Od;
                if (Nawigowanie.Przeciecie(prz.X, prz.Y, n.Rzecz, 0, 0, rzecz) is var (x, z)) { p = new Vector2((float)x, (float)z); skad = "dwa namiary BZ"; }
            }
            if (p == null) { var (x, z) = Nawigowanie.Rzut(Zliczona.X, Zliczona.Y, 0, 0, rzecz); p = new Vector2((float)x, (float)z); }
            Kandydat = (p.Value, Zliczona, skad, czas);
        }
        Namiary.Add((Zliczona, rzecz, stacja, pewny, czas));
        if (Namiary.Count > 12) Namiary.RemoveAt(0);
    }

    /// <summary>Radar zmierzył znany punkt (baza, atol): nasza pozycja = punkt − namiar i odległość. Do przyjęcia przez nawigatora.</summary>
    public void PozycjaZRadaru(Vector2 punkt, float rzecz, float mm, double czas)
    {
        var u = new Vector2(Mathf.Sin(Mathf.DegToRad(rzecz)), -Mathf.Cos(Mathf.DegToRad(rzecz)));
        Kandydat = (punkt - u * mm * Mm, Zliczona, "radar", czas);
    }

    /// <summary>Gdzie teraz wypada pozycja do przyjęcia: poprawka z chwili pomiaru dodana do obecnego ZL.</summary>
    public Vector2? KandydatTeraz => Kandydat is { } k ? Zliczona + (k.P - k.Zl) : null;
    public void PrzyjmijKandydata() { if (KandydatTeraz is Vector2 p) UstalPozycje(p, zegar); }

    /// <summary>Kontakt radarowy: namiar rzeczywisty (°) i odległość (Mm) od pozycji zliczonej w chwili meldunku.</summary>
    public void DodajKontakt(float rzecz, float mm, double czas)
    {
        var u = new Vector2(Mathf.Sin(Mathf.DegToRad(rzecz)), -Mathf.Cos(Mathf.DegToRad(rzecz)));
        Kontakty.Add((Zliczona, Zliczona + u * mm * Mm, czas));
        if (Kontakty.Count > 12) Kontakty.RemoveAt(0);
    }

    public void UstalPozycje(Vector2 p, double czas, bool dopisz = true)
    {
        // okręt mierzono od ZL, więc poprawka naszej pozycji przesuwa też to, co wykreślono od ostatniego fixu
        var popr = p - Zliczona;
        if (CzasUstalonej >= 0)
        {
            for (int i = 0; i < Kontakty.Count; i++) if (Kontakty[i].Czas > CzasUstalonej) Kontakty[i] = (Kontakty[i].Od + popr, Kontakty[i].Punkt + popr, Kontakty[i].Czas);
            for (int i = 0; i < Namiary.Count; i++) if (Namiary[i].Czas > CzasUstalonej) Namiary[i] = (Namiary[i].Od + popr, Namiary[i].Rzecz, Namiary[i].Stacja, Namiary[i].Pewny, Namiary[i].Czas);
        }
        Zliczona = p; Ustalona = p; CzasUstalonej = czas; Kandydat = null;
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
    // ---- przyciski (układ 900 px wysokości, większy ekran powiększa) ----
    public enum Narzedzie { Trasa, Linijka, Pozycja, Przesun }
    Narzedzie narz = Narzedzie.Trasa;
    readonly List<(Rect2 R, Action Co)> guziki = new();
    /// <summary>Wysyłanie do hosta: kurs dla pilotów (Siec.PolKurs) i prośby do załogi (Siec.PolBot); ustawia Gra.</summary>
    public Action<int>? WyslijKurs, WyslijProsbe;
    float Sk => Mathf.Min(Mathf.Clamp(Size.Y / 900f, 0.7f, 2.2f), Size.X / 1300f);
    static readonly Color Zolty = new(0.98f, 0.80f, 0.30f), Karta = new(0.98f, 0.96f, 0.88f, 0.96f);
    static readonly Color Papier = new(0.93f, 0.90f, 0.80f), Siatka = new(0.55f, 0.62f, 0.70f, 0.55f), Olowek = new(0.25f, 0.25f, 0.28f),
        Atrament = new(0.10f, 0.16f, 0.42f), Czerwony = new(0.70f, 0.12f, 0.10f), Zielony = new(0.05f, 0.45f, 0.15f);

    /// <summary>true = kopia arkusza leżąca na stole nawigatora (tekstura, bez myszy, środek na pozycji zliczonej).</summary>
    public bool NaStoleKopia;
    /// <summary>Zrzuty (--mapa_widok=km,x,z): wysokość widoku i środek arkusza [km].</summary>
    public static Vector3? ZrzutWidok;
    public Func<float[]?>? Tel_;
    /// <summary>true = sama kartka z wiatrem (tekstura kartki na stole).</summary>
    public bool TylkoWiatr;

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
        var papier = new Color(0.74f, 0.71f, 0.64f);   // przygaszony: jasny papier w dzień wypalał się na biało i gubił kreski
        var mat = new StandardMaterial3D { AlbedoColor = papier, AlbedoTexture = vp.GetTexture(), Roughness = 0.95f, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic };
        var q = new MeshInstance3D { Name = "Arkusz", MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Mesh = new QuadMesh { Size = new Vector2(0.62f, 0.338f) } };
        // blat stołu h 3,027 (x −1,157…−0,567, s 5,165…6,035); góra arkusza od nawigatora (−x), lekko skośnie
        q.Basis = new Basis(Vector3.Up, Mathf.DegToRad(93)) * new Basis(Vector3.Right, Mathf.DegToRad(-90));
        q.Position = new Vector3(-0.80f, 3.0295f, 5.60f);
        korzen.AddChild(q);
        // kartka z wiatrem na dziś: z lewej ręki nawigatora, na brzegu arkusza, przed teczką na mapy (s od 5,984)
        var vpw = new SubViewport { Size = new Vector2I(360, 500), TransparentBg = false, Disable3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
        var kw = new MapaNawigatora { N = n, NaStoleKopia = true, TylkoWiatr = true, Size = new Vector2(360, 500) };
        vpw.AddChild(kw); korzen.AddChild(vpw);
        var qw = new MeshInstance3D { Name = "KartkaWiatru", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Mesh = new QuadMesh { Size = new Vector2(0.13f, 0.18f) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = papier, AlbedoTexture = vpw.GetTexture(), Roughness = 0.95f, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic },
            Basis = new Basis(Vector3.Up, Mathf.DegToRad(86)) * new Basis(Vector3.Right, Mathf.DegToRad(-90)), Position = new Vector3(-0.76f, 3.0305f, 5.918f), VisibilityRangeEnd = 4 };
        korzen.AddChild(qw);
        var tm = new Timer { WaitTime = 2.0, Autostart = true };
        tm.Timeout += () => { m.T = tel(); m.srodek = n.Zliczona; m.QueueRedraw(); kw.T = m.T; kw.QueueRedraw(); vpw.RenderTargetUpdateMode = SubViewport.UpdateMode.Once; vp.RenderTargetUpdateMode = SubViewport.UpdateMode.Once; };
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

    /// <summary>Środek widocznej mapy: między paskiem narzędzi a kartką z rachunkami.</summary>
    Vector2 Pol => NaStoleKopia ? Size / 2 : Size / 2 + new Vector2(-112, 23) * Sk;
    Vector2 Ekran(Vector2 w) => Pol + (w - srodek) * skala;
    Vector2 Swiat(Vector2 e) => srodek + (e - Pol) / skala;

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
            else if (b.ButtonIndex == MouseButton.Left && !b.Pressed) przesuwa = false;
            else if (b.ButtonIndex == MouseButton.Left && b.Pressed)
            {
                for (int i = guziki.Count - 1; i >= 0; i--) if (guziki[i].R.HasPoint(b.Position)) { guziki[i].Co(); AcceptEvent(); return; }
                if (narz == Narzedzie.Przesun) przesuwa = true;
                else if (narz == Narzedzie.Linijka) { pomiarA = Swiat(b.Position); pomiarB = pomiarA.Value; }
                else if (b.ShiftPressed || narz == Narzedzie.Pozycja) N.UstalPozycje(Swiat(b.Position), T != null && T.Length > Tel.Zegar ? T[Tel.Zegar] : 0);
                else { N.Trasa.Add(Swiat(b.Position)); N.Cel = Nawigowanie.Cel.Trasa; }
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
            if (pomiarA != null && ((m.ButtonMask & MouseButtonMask.Right) != 0 || narz == Narzedzie.Linijka && (m.ButtonMask & MouseButtonMask.Left) != 0)) pomiarB = Swiat(m.Position);
            mysz = m.Position;
            AcceptEvent();
        }
        else if (e is InputEventKey k && k.Pressed)
        {
            if (k.Keycode == Key.Backspace && N.Trasa.Count > 0) { CofnijPunkt(); AcceptEvent(); }
            else if (k.Keycode == Key.Delete) { WyczyscTrase(); AcceptEvent(); }
            else if (k.Keycode == Key.Space) { srodek = N.Zliczona; AcceptEvent(); }
            else if (k.Keycode == Key.B) { srodek = Vector2.Zero; AcceptEvent(); }
            else if (k.IsAction("mapa_czysc")) { N.Namiary.Clear(); N.Kontakty.Clear(); AcceptEvent(); }
        }
    }

    void CofnijPunkt() { if (N.Trasa.Count > 0) N.Trasa.RemoveAt(N.Trasa.Count - 1); N.NrTrasy = Math.Min(N.NrTrasy, N.Trasa.Count); }
    void WyczyscTrase() { N.Trasa.Clear(); N.NrTrasy = 0; pomiarA = null; }

    void Zoom(float f, Vector2 wokol)
    {
        var w = Swiat(wokol);
        skala = Mathf.Clamp(skala * f, Size.Y / 900000f, Size.Y / 4000f);
        srodek = w - (wokol - Pol) / skala;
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
        if (TylkoWiatr) { guziki.Clear(); if (T != null && T.Length >= Tel.Ile) RysujWiatr(new Rect2(Vector2.Zero, Size)); return; }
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
            if (i < N.NrTrasy) continue;   // już przeleciany
            Vector2 od = i == N.NrTrasy ? N.Zliczona : tr[i - 1];
            var a = Ekran(od);
            DrawLine(a, p, Atrament, i == N.NrTrasy ? 2.5f : 1.5f, true);
            var (k, mm) = Nawigacja.Odcinek(od, tr[i]);
            Tekst((a + p) / 2 + new Vector2(6, -6), $"{k:000}°  {mm:F1} Mm", 15, Atrament);
        }
        // namiary radiowe: linia przez pozycję zliczoną z chwili namiaru, w obie strony (rama DZ ma dwa minima)
        Color Fiolet = new(0.45f, 0.10f, 0.45f);
        foreach (var (skad, rz, st, pewny, cz) in N.Namiary)
        {
            var od = st == Systemy.StacjaOkret ? skad : Vector2.Zero;   // namiar na bazę = linia przez bazę (na niej jesteśmy)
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
        // pozycja do przyjęcia (radar, radio) i kreska do celu
        if (N.KandydatTeraz is Vector2 kt)
        {
            var e = Ekran(kt);
            DrawCircle(e, 9, new Color(Zolty, 0.6f)); DrawArc(e, 11, 0, Mathf.Tau, 24, Czerwony, 2.5f, true);
            Przerywana(z, e, Czerwony, 1.5f, 4);
            Tekst(e + new Vector2(14, -8), "NOWA POZYCJA? " + N.Kandydat!.Value.Skad, 14, Czerwony);
        }
        if (N.Cel != Nawigowanie.Cel.Trasa && N.PunktCelu(N.Cel) is Vector2 pc && T != null && (int)T[Tel.MisjaEtap] != (int)EtapMisji.Koniec) DrawLine(z, Ekran(pc), new Color(Atrament, 0.55f), 2, true);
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

    // ---------------- pasek narzędzi, „TERAZ” i kartka z rachunkami ----------------
    void Guzik(Rect2 r, string t, Action co, bool wlacz = true, bool wybrany = false, bool teraz = false, int rozm = 14)
    {   // r w układzie 900 px; obszar kliknięcia w pikselach ekranu
        float k = Sk;
        var tlo = !wlacz ? new Color(0.86f, 0.83f, 0.74f) : wybrany ? Atrament : new Color(0.90f, 0.85f, 0.70f);
        if (teraz) DrawRect(r.Grow(4), new Color(Zolty, 0.55f + 0.45f * Mathf.Sin(Time.GetTicksMsec() / 250f)));
        DrawRect(r, tlo); DrawRect(r, Olowek, false, 1.2f);
        while (rozm > 9 && font.GetStringSize(t, HorizontalAlignment.Left, -1, rozm).X > r.Size.X - 8) rozm--;
        Tekst(r.Position + new Vector2(0, r.Size.Y / 2 + rozm * 0.36f), t, rozm, !wlacz ? new Color(Olowek, 0.45f) : wybrany ? Papier : Olowek, HorizontalAlignment.Center, r.Size.X);
        guziki.Add((new Rect2(przes + r.Position * k, r.Size * k), wlacz ? co : () => { }));
    }
    Vector2 przes;
    void Tlo(Rect2 r)
    {
        DrawRect(r, Karta); DrawRect(r, Olowek, false, 1.5f);
        guziki.Add((new Rect2(przes + r.Position * Sk, r.Size * Sk), () => { }));   // klik w kartkę nie stawia punktu na mapie pod nią
    }

    void Panel(bool koniec)
    {
        guziki.Clear();
        float k = Sk;
        var (teraz, naco) = N.CoTeraz();
        void Zegarek(float x, float y, string t, int rozm = 15, Color? c = null) => Tekst(new Vector2(x, y), t, rozm, c ?? Olowek);

        // --- TERAZ ---
        przes = Vector2.Zero; DrawSetTransform(przes, 0, Vector2.One * k);
        float szer = Size.X / k, wys = Size.Y / k, px = szer - 372;
        var pas = new Rect2(148, 12, px - 164, 46);
        Tlo(pas);
        int rz = 18; string tt = "TERAZ: " + teraz;
        while (rz > 10 && font.GetStringSize(tt, HorizontalAlignment.Left, -1, rz).X > pas.Size.X - 24) rz--;
        Tekst(pas.Position + new Vector2(12, 29), tt, rz, naco != Nawigowanie.Przycisk.Brak ? Czerwony : Olowek);

        // --- narzędzia ---
        Tlo(new Rect2(12, 12, 124, 396));
        float y = 20;
        void Nag(string t) { Zegarek(20, y + 13, t, 12, Olowek.Lightened(0.25f)); y += 18; }
        void G(string t, Action co, bool wl = true, bool wyb = false, bool ter = false) { Guzik(new Rect2(20, y, 108, 28), t, co, wl, wyb, ter); y += 33; }
        Nag("KLIK NA MAPIE");
        G("TRASA", () => narz = Narzedzie.Trasa, true, narz == Narzedzie.Trasa);
        G("LINIJKA", () => narz = Narzedzie.Linijka, true, narz == Narzedzie.Linijka);
        G("POZYCJA", () => narz = Narzedzie.Pozycja, true, narz == Narzedzie.Pozycja);
        G("PRZESUŃ", () => narz = Narzedzie.Przesun, true, narz == Narzedzie.Przesun);
        Nag("GUMKA");
        G("OSTATNI PUNKT", CofnijPunkt, N.Trasa.Count > 0);
        G("TRASA", WyczyscTrase, N.Trasa.Count > 0);
        G("NAMIARY", () => { N.Namiary.Clear(); N.Kontakty.Clear(); }, N.Namiary.Count + N.Kontakty.Count > 0);
        Nag("WIDOK");
        Guzik(new Rect2(20, y, 51, 28), "+", () => Zoom(1.4f, Pol), rozm: 18); Guzik(new Rect2(77, y, 51, 28), "−", () => Zoom(1 / 1.4f, Pol), rozm: 18); y += 33;
        G("NA SAMOLOT", () => srodek = N.Zliczona);
        G("NA BAZĘ", () => srodek = Vector2.Zero);
        Guzik(new Rect2(12, 418, 124, 32), "M · ZAMKNIJ", () => Otworz(false));

        if (T == null || T.Length < Tel.Ile) { DrawSetTransform(Vector2.Zero); return; }

        // --- kartka po prawej: cel i kurs ---
        bool wLocie = T[Tel.NaWodzie] < 0.5f;
        Tlo(new Rect2(px, 12, 360, 232));
        Zegarek(px + 12, 34, "CEL I KURS", 16);
        Zegarek(px + 250, 34, $"godz. {Godzina(T)}", 14);
        void C(int i, Nawigowanie.Cel c, string t) => Guzik(new Rect2(px + 12 + i * 85, 44, 80, 28), t, () => N.Cel = c, N.PunktCelu(c) != null, N.Cel == c, c == Nawigowanie.Cel.Okret && naco == Nawigowanie.Przycisk.CelOkret, 13);
        C(0, Nawigowanie.Cel.Sektor, "SEKTOR"); C(1, Nawigowanie.Cel.Okret, "OKRĘT"); C(2, Nawigowanie.Cel.Baza, "BAZA"); C(3, Nawigowanie.Cel.Trasa, "TRASA");
        var d = N.DoCelu();
        if (d is var (kurs, mm, min))
        {
            Tekst(new Vector2(px + 12, 118), $"{Math.Round(kurs) % 360:000}°", 40, Atrament);
            Zegarek(px + 130, 100, $"{mm:F0} Mm ({mm * 1.852:F0} km)"); Zegarek(px + 130, 120, $"ok. {Math.Max(1, min):F0} min lotu");
        }
        else Zegarek(px + 12, 108, N.Cel == Nawigowanie.Cel.Okret ? "pozycja okrętu nieznana" : "kliknij punkt trasy na mapie");
        Guzik(new Rect2(px + 12, 134, 336, 40), "PODAJ KURS PILOTOM", () => { int a = N.PodajKurs(); if (a >= 0) WyslijKurs?.Invoke(a); }, d != null && !koniec, false, naco == Nawigowanie.Przycisk.PodajKurs, 18);
        Zegarek(px + 12, 194, N.KursPodany < 0 ? "podany: jeszcze żaden" : $"podany: {N.KursPodany:000}° o {Godzina(N.KursPodanyCzas)}", 14);
        Zegarek(px + 220, 194, $"lecimy {(Mathf.RadToDeg(T[Tel.Kurs]) + 360) % 360:000}°", 14);
        Guzik(new Rect2(px + 12, 204, 336, 28), "TRASA SZUKANIA W SEKTORZE", () => N.SzukajWSektorze(), !koniec, false, naco == Nawigowanie.Przycisk.SzukajWSektorze);

        // --- pozycja ---
        Tlo(new Rect2(px, 254, 360, 146));
        double od = N.CzasUstalonej < 0 ? -1 : (T[Tel.Zegar] - N.CzasUstalonej) / 60;
        Zegarek(px + 12, 276, "POZYCJA", 16);
        Zegarek(px + 130, 276, od < 0 ? "nieustalona" : od < 1 ? "ustalona teraz" : $"ustalona {od:F0} min temu", 14, od > Nawigowanie.PozycjaWaznaMin ? Czerwony : Olowek);
        if (N.Kandydat is { } kan) Zegarek(px + 12, 298, $"nowa ({kan.Skad} {Godzina(kan.Czas)}): {(N.KandydatTeraz!.Value - N.Zliczona).Length() / Nawigacja.Mm:F1} Mm obok", 14, Czerwony);
        else { var (kb, mb) = Nawigacja.Odcinek(Vector2.Zero, N.Zliczona); Zegarek(px + 12, 298, $"zliczona: {kb:000}° / {mb:F0} Mm od bazy", 14); }
        Guzik(new Rect2(px + 12, 308, 336, 34), "PRZYJMIJ NOWĄ POZYCJĘ", N.PrzyjmijKandydata, N.Kandydat != null, false, naco == Nawigowanie.Przycisk.PrzyjmijPozycje, 16);
        Guzik(new Rect2(px + 12, 350, 336, 28), "POPROŚ RADAR: OKRĘT ALBO POZYCJA", () => WyslijProsbe?.Invoke(BotyRozkazy.RadarKontakt), wLocie, false, naco == Nawigowanie.Przycisk.PoprosRadar);
        Zegarek(px + 12, 394, "radio: namiar BZ (B przy DZ) też daje pozycję", 12, Olowek.Lightened(0.2f));

        // --- wiatr ---
        Tlo(new Rect2(px, 410, 360, 152));
        var (wz, wkt, ws) = N.WiatrTeraz();
        Zegarek(px + 12, 432, "WIATR", 16);
        Zegarek(px + 90, 432, $"{wz:000}° {wkt:F0} kt · {ws}", 15);
        Zegarek(px + 12, 454, N.DryfometrWidzi ? N.MoznaMierzyc ? $"dryfometr: znos {Math.Abs(N.Znos):F1}° {(N.Znos >= 0 ? "P" : "L")}, nad wodą {N.PredkoscNadWoda:F0} kt" : "dryfometr: samolot skręca" : wLocie ? "dryfometr: nie widać wody" : "dryfometr: tylko w locie", 14);
        Guzik(new Rect2(px + 12, 464, 336, 32), "ZMIERZ WIATR", N.ZmierzWiatr, N.MoznaMierzyc, false, naco == Nawigowanie.Przycisk.ZmierzWiatr, 16);
        Guzik(new Rect2(px + 12, 504, 336, 28), "POPROŚ RADIO O NOWĄ KARTKĘ", () => WyslijProsbe?.Invoke(BotyRozkazy.RadioPogoda), !koniec, false, naco == Nawigowanie.Przycisk.PoprosRadio);
        Zegarek(px + 12, 552, "bez pomiaru liczę wiatrem z kartki", 12, Olowek.Lightened(0.2f));

        // --- kartka z wiatrem na dzień ---
        RysujWiatr(new Rect2(px, 572, 360, Math.Min(316, wys - 584)));
        Tekst(new Vector2(148, wys - 14), $"siatka co {(skala * Nawigacja.Mm * 10 < 40 ? 50 : 10)} Mm · kółko: skala · prawy przycisk: linijka" + (koniec ? " · zielony: prawdziwy ślad" : ""), 13, Olowek);
        DrawSetTransform(Vector2.Zero);
    }

    void RysujWiatr(Rect2 r)
    {
        Tlo(r);
        var p = r.Position; var k = N.Kartka;
        Tekst(p + new Vector2(12, 22), "WIATR NA DZIŚ", 16, Olowek);
        if (!k.Jest) { Tekst(p + new Vector2(12, 48), "brak kartki", 14, Olowek); return; }
        Tekst(p + new Vector2(200, 22), $"wydana {k.Wydana}", 14, N.KartkaKlamie ? Czerwony : Olowek);
        void W(float y, string a, string b, string c, string e, string f, Color kol)
        {
            Tekst(p + new Vector2(12, y), a, 14, kol); Tekst(p + new Vector2(72, y), b, 14, kol);
            Tekst(p + new Vector2(120, y), c, 14, kol, HorizontalAlignment.Right, 60); Tekst(p + new Vector2(190, y), e, 14, kol, HorizontalAlignment.Right, 70); Tekst(p + new Vector2(270, y), f, 14, kol, HorizontalAlignment.Right, 76);
        }
        W(42, "godz", "skąd", "woda", "1500 ft", "5000 ft", Olowek.Lightened(0.25f));
        int teraz = (int)(T![Tel.Zegar] / 3600), ile = (int)((r.Size.Y - 50) / 19);
        for (int i = 0; i < ile; i++)
        {
            if (i == 0) DrawRect(new Rect2(p + new Vector2(6, 47), new Vector2(r.Size.X - 12, 19)), new Color(Zolty, 0.45f));
            var w = WiatrDnia.Wiersz(k, Pogoda.Ziarno, teraz + i);
            W(61 + i * 19, w.Godz, w.Kier, w.Woda, w.Ft1500, w.Ft5000, Olowek);
        }
    }
}
