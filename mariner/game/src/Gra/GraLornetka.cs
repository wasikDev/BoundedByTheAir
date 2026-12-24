// Lornetka (B): lotnicza 7×50 z epoki, pole widzenia 7,1° (typowe dla tej klasy, np. Bausch & Lomb 7×50 US Navy).
// Każdy sprawny członek załogi, w fotelu i na stojąco, także stojąc na skrzydle. Mysz patrzy, przełączniki i spust czekają: ręce trzymają lornetkę.
// Klawisz B dzieli z namiarem radia, kontaktem radaru i celownikiem bombowym: w tych fotelach działa po staremu,
// chyba że gracz da lornetce osobny klawisz w ustawieniach.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    const float PoleLornetki = 7.1f;        // stopnie, średnica okrągłego pola
    const float KoloLornetki = 0.90f;       // średnica pola na ekranie / wysokość ekranu
    const float CzasLornetki = 0.3f;        // s: przyłożenie do oczu i odjęcie (zgadnięte)
    const float StabilLornetki = 0.5f;      // s: ręce nadążają za kołysaniem samolotu z takim opóźnieniem (zgadnięte)
    static readonly float FovLornetki = 2 * Mathf.RadToDeg(Mathf.Atan(Mathf.Tan(Mathf.DegToRad(PoleLornetki / 2)) / KoloLornetki));

    bool lornetka, lornetkaOpis;
    bool? lornetkaZrzut;                    // --lornetka: przy oczach zawsze, gdy można (zrzuty)
    float lornetkaT;                        // 0 = opuszczona, 1 = przy oczach; w połowie ekran jest czarny i zmienia się powiększenie
    int lornetkaFotel;
    double lornetkaCzas;
    Quaternion lornetkaQ = Quaternion.Identity;
    string? lornetkaKm;                     // km ukryty przed własnym okiem
    OkularLornetki? okular;

    bool WidokLornetki => lornetkaT > 0.5f;

    bool MoznaLornetke() => gra && !Zewnatrz && Sprawny() && !celownikWidok && !mapa.Visible && !kartka.Visible && !omow.Visible
        && (NaZewnatrz ? zew!.S == PozaSamolotem.Stan.Stoi && wed.E == Wedkowanie.Etap.Brak && przejscieT < 0
            : MojFotel() >= 0 || postawa.S == PostawaZalogi.Stan.Stoi);

    bool FotelZNamiarem() => MojKlucz() is "radio" or "radar" or "bombardier";

    /// <summary>Wciśnięto namiar / kontakt / celownik. Ten sam klawisz co lornetka: należy do stanowiska tylko w jego fotelu, na stojąco wyciąga lornetkę
    /// (stojący tuż za pilotami jest już w zasięgu stołu radia). Osobne klawisze działają niezależnie.</summary>
    bool NamiarWcisniety() => Input.IsActionJustPressed("namiar_dz") && (FotelZNamiarem() || !Input.IsActionJustPressed("lornetka"));

    void LornetkaKrok(Quaternion samolot, double delta)
    {
        bool mozna = MoznaLornetke();
        if (lornetkaZrzut is { } z) { lornetka = z && mozna; lornetkaFotel = MojFotel(); }
        else if (lornetka && (!mozna || MojFotel() != lornetkaFotel)) lornetka = false;
        else if (mozna && !hud.MenuWidoczne && !hud.Pisze && przeciagany < 0 && sprezynowy < 0
                 && Input.IsActionJustPressed("lornetka") && (lornetka || !NamiarWcisniety()))
        {
            lornetka = !lornetka;
            lornetkaFotel = MojFotel();
            if (lornetka && !lornetkaOpis)
            {
                lornetkaOpis = true;
                var k = Wejscie.Klawisze("lornetka");
                Meldunek($"Lornetka 7×50: mysz patrzy, {(k.Length > 0 ? Wejscie.Nazwa(k[0]) : "ten sam klawisz")} — schowaj.");
            }
        }
        // widok z zewnątrz, mapa, omdlenie: bez opuszczania na raty
        lornetkaT = mozna ? Mathf.MoveToward(lornetkaT, lornetka ? 1 : 0, (float)delta / CzasLornetki) : 0;
        lornetkaCzas += delta;
        lornetkaQ = WidokLornetki ? lornetkaQ.Slerp(samolot, 1 - Mathf.Exp(-(float)delta / StabilLornetki)).Normalized() : samolot;

        string? km = WidokLornetki && BronFotela(MojFotel()) is int nr and >= 0 ? Strzelanie.Bronie[nr] : null;
        if (km != lornetkaKm) wiz.UkryjKm(lornetkaKm = km);

        if (okular == null)
        {
            if (lornetkaT <= 0) return;
            okular = new OkularLornetki { Name = "OkularLornetki" };
            AddChild(okular);
            // rama okna i szyba tuż przed szkłem są nieostre
            kamera.Attributes = new CameraAttributesPractical { DofBlurNearDistance = 6, DofBlurNearTransition = 5, DofBlurAmount = 0.2f };
        }
        okular.Pokaz(lornetkaT, KoloLornetki);
        ((CameraAttributesPractical)kamera.Attributes).DofBlurNearEnabled = WidokLornetki;
    }

    /// <summary>Drżenie rąk: powolne pływanie ok. 0,1° i drobne drganie mięśni (zgadnięte). Drgania samolotu dochodzą osobno (Drgania.Glowa).</summary>
    Basis RekaLornetki()
    {
        float ile = Drgania.Sila * (Ustawienia.D.KomfortKamery ? 0.35f : 1);
        double t = lornetkaCzas;
        float poch = 0.0018f * Drgania.Szum(t * 0.7, 71) + 0.0004f * Drgania.Szum(t * 7, 72);
        float odch = 0.0018f * Drgania.Szum(t * 0.6, 73) + 0.0004f * Drgania.Szum(t * 6, 74);
        return Basis.FromEuler(new Vector3(poch, odch, 0) * ile);
    }

    /// <summary>Przyciski myszy przy lornetce nic nie robią (stałe powiększenie, ręce zajęte); ruch myszy idzie zwykłą drogą.</summary>
    bool LornetkaWejscie(InputEvent e) => lornetka
        && (e is InputEventMouseButton || e is InputEventMouseMotion && Time.GetTicksMsec() < drazekOd);   // drazekOd: skok myszy tuż po przechwyceniu kursora
}

/// <summary>Czarna obwódka okularu z jednym okrągłym polem (dwa zachodzące koła z filmów to umowność: oczy składają obraz w jedno).</summary>
public partial class OkularLornetki : CanvasLayer
{
    const string Kod = @"shader_type canvas_item;
uniform float kolo = 0.9;
uniform float ciemno = 0.0;
void fragment() {
    vec2 p = UV - 0.5; p.x *= SCREEN_PIXEL_SIZE.y / SCREEN_PIXEL_SIZE.x;
    float r = length(p) / (kolo * 0.5);
    float a = max(smoothstep(0.975, 1.0, r), 0.35 * smoothstep(0.7, 1.0, r));
    COLOR = vec4(0.0, 0.0, 0.0, max(a, ciemno));
}";
    ColorRect maska = null!;
    ShaderMaterial mat = null!;

    public override void _Ready()
    {
        Layer = 0;                                   // pod napisami HUD
        mat = new ShaderMaterial { Shader = new Shader { Code = Kod } };
        maska = new ColorRect { Material = mat, MouseFilter = Control.MouseFilterEnum.Ignore };
        maska.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(maska);
    }

    public void Pokaz(float t, float kolo)
    {
        Visible = t > 0;
        if (!Visible) return;
        mat.SetShaderParameter("ciemno", 1 - Mathf.SmoothStep(0, 1, Mathf.Abs(2 * t - 1)));
        mat.SetShaderParameter("kolo", t > 0.5f ? kolo : 10f);   // przed zmianą powiększenia tylko ściemnienie
    }
}
