// Bryzgi wody z kadłuba na rozbiegu, przy wodowaniu i kołowaniu (2026-12-21):
// - z dziobu (bryzg „pęcherzowy” spod obła): miejsce styku wody z kadłubem szukane co klatkę po stacjach kadłuba
//   (z geometrii modelu), więc przy małej prędkości bryzga spod dziobu, na „garbie” oporu (20–40 kt) najmocniej
//   i najwyżej (do śmigieł), a gdy łódź wchodzi w ślizg, miejsce przesuwa się do tyłu i bryzg słabnie;
// - spod redanu (ślizg): niskie, płaskie wachlarze na boki;
// - „koguci ogon” za redanem w ślizgu.
// Wszystko z położenia, prędkości i telemetrii migawki, więc klienci widzą to samo co host.
// ZGADNIĘTE (brak pomiarów dla PBM): progi prędkości, wysokość i kąty bryzgu, gęstość, czas życia kropel.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public sealed class BryzgiWody
{
    sealed class Strumien
    {
        public CpuParticles3D P = null!;
        readonly Vector3[] pkt = new Vector3[10];
        Vector3 poprz; bool maPoprz;
        public float Sila;
        public void Krok(Vector3 glob, Vector3 kier, Vector3 bok, float rozrzut, Random los)
        {
            var k = Czastki.Kotwica!;
            var a = k.ToLocal(glob);
            if (!maPoprz || (a - poprz).Length() > 30) poprz = a;
            for (int i = 0; i < pkt.Length; i++)
                pkt[i] = poprz.Lerp(a, (float)los.NextDouble()) + bok * ((float)los.NextDouble() * 2 - 1) * rozrzut;
            P.EmissionPoints = pkt;
            P.Direction = kier.Normalized();
            poprz = a; maPoprz = true;
        }
        public void Przerwij() => maPoprz = false;
    }

    readonly Geometria geo;
    readonly Strumien[] dziob = new Strumien[2], redan = new Strumien[2];
    readonly Strumien ogon;
    readonly Random los = new(17);
    const double Kt = 0.514444;
    const double ZRedanu = 11.5;   // stacja redanu (jak kilwater i rozbryzg przy przyziemieniu w Gra.cs)

    public BryzgiWody(Geometria g)
    {
        geo = g;
        var mat = Czastki.Mat(Colors.White);
        // kropelki i strzępy piany: białe, półprzezroczyste, rozwiewają się w mgiełkę
        Strumien Nowy(int ile, float zycie, float rozmiar, float start, float krycie = 0.7f)
        {
            var gr = Czastki.Grad((0, new Color(0.9f, 0.94f, 1f, 0)), (0.06f, new Color(0.93f, 0.96f, 1f, krycie)),
                (0.5f, new Color(0.95f, 0.97f, 1f, 0.55f * krycie)), (1, new Color(1, 1, 1, 0)));
            var p = new CpuParticles3D
            {
                Emitting = false, Amount = ile, Lifetime = zycie, LocalCoords = true,
                Mesh = new QuadMesh { Size = new Vector2(rozmiar, rozmiar), Material = mat },
                EmissionShape = CpuParticles3D.EmissionShapeEnum.Points, EmissionPoints = new Vector3[1],
                Spread = 16, Gravity = new Vector3(0, -9.8f, 0), DampingMin = 0.3f, DampingMax = 1.2f,
                ScaleAmountMin = 0.6f, ScaleAmountMax = 1.4f, ScaleAmountCurve = Czastki.Rosnie(start), ColorRamp = gr,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            Czastki.Obrot(p, 40);
            (Czastki.Kotwica ?? throw new InvalidOperationException("brak kotwicy cząstek")).AddChild(p);
            return new Strumien { P = p };
        }
        for (int i = 0; i < 2; i++)
        {
            dziob[i] = Nowy(620, 1.7f, 1.9f, 0.4f, 0.85f);
            redan[i] = Nowy(240, 1.1f, 1.2f, 0.35f, 0.85f);
            redan[i].P.Spread = 10;
        }
        ogon = Nowy(140, 1.4f, 1.4f, 0.4f);
        ogon.P.Spread = 12;
    }

    float wybuch; double poprzCzas;
    /// <summary>Dno uderzyło o falę (Drgania.Dno): przez ułamek sekundy bryzgi spod dziobu i redanu biją wyżej i gęściej.</summary>
    public void Uderzenie(float sila) => wybuch = Mathf.Min(1.2f, Mathf.Max(wybuch, 0.35f + sila));

    static float Rampa(double x, double a, double b) => (float)Math.Clamp((x - a) / (b - a), 0, 1);

    /// <summary>Połowa szerokości kadłuba na stacji st na wysokości h nad kilem (m).</summary>
    double Polszer(GeoStacja st, double h)
    {
        var p = st.Polszerokosc;
        if (p.Length == 0) return 1.2;
        var poz = geo.Kadlub.Poziomy;
        double krok = poz.Length > 1 ? poz[1] - poz[0] : 0.2;
        int j = (int)Math.Clamp(Math.Round(h / krok), 0, p.Length - 1);
        return p[j];
    }

    public void Aktualizuj(float[]? t, W3 poz, Kw q, W3 srodekM, W3 v, W3 poczatek, double czas)
    {
        bool naWodzie = t != null && t.Length > Tel.NaWodzie && t[Tel.NaWodzie] > 0.5f;
        double vPoz = Math.Sqrt(v.X * v.X + v.Z * v.Z), kt = vPoz / Kt;
        float jas = 0.03f + 0.97f * Mathf.Clamp(Swiat.DzienTeraz, 0, 1);
        float morze = t != null && t.Length > Tel.Morze ? Mathf.Clamp(t[Tel.Morze], 0.3f, 2.5f) : 1;
        W3 Swiat_(double x, double y, double z) => poz + q.Obroc(new W3(x, y, z) - srodekM);
        Vector3 G(W3 w) => SamolotWizual.Wek(w - poczatek);
        var gora = Vector3.Up;
        var przod = SamolotWizual.Wek(q.Obroc(new W3(0, 0, -1)));
        var prawo = SamolotWizual.Wek(q.Obroc(new W3(1, 0, 0)));
        przod.Y = 0; prawo.Y = 0;
        if (przod.LengthSquared() > 1e-4f) przod = przod.Normalized();
        if (prawo.LengthSquared() > 1e-4f) prawo = prawo.Normalized();

        float dt = (float)Math.Clamp(czas - poprzCzas, 0, 0.1); poprzCzas = czas;
        wybuch *= Mathf.Exp(-dt / 0.28f);
        // --- dziób: najbardziej wysunięta do przodu stacja, której kil jest pod wodą (przed redanem) ---
        float silaDziob = 0; double zStyk = 0, glebStyk = 0; GeoStacja? stStyk = null;
        if (naWodzie && kt > 2)
            foreach (var st in geo.Kadlub.Stacje)
            {
                if (st.Z < 1.0 || st.Z > ZRedanu - 0.5) continue;
                var k = Swiat_(0, st.Kil, st.Z);
                double gl = Ocean.Wysokosc(k.X, k.Z, czas) - k.Y;
                // Bryzg wychodzi tam, gdzie dno jest już ok. 0,3 m pod wodą. Wcześniej brana była pierwsza mokra stacja, z definicji
                // ledwo zanurzona, więc siła wychodziła bliska zera i na garbie bryzgu prawie nie było widać.
                if (gl > 0.05 && gl > glebStyk) { zStyk = st.Z; glebStyk = gl; stStyk = st; }
                if (gl > 0.30) break;
            }
        if (stStyk != null)
        {
            // garb oporu: najmocniej 20–40 kt; dalej łódź wchodzi w ślizg i dziób wychodzi z wody (styk sam idzie do tyłu)
            silaDziob = Rampa(kt, 2, 20) * (1 - 0.8f * Rampa(kt, 42, 70)) * Rampa(glebStyk, 0.05, 0.35);
        }
        for (int s = 0; s < 2; s++)
        {
            var e = dziob[s];
            float sila = silaDziob * Mathf.Lerp(0.8f, 1.25f, Mathf.Clamp(morze - 0.5f, 0, 1));
            if (stStyk != null) sila += 0.7f * wybuch;
            e.Sila += (sila - e.Sila) * 0.25f;
            bool wl = e.Sila > 0.03f && stStyk != null;   // po oderwaniu Sila jeszcze opada, a styku z wodą już nie ma
            if (e.P.Emitting != wl) e.P.Emitting = wl;
            if (!wl) { e.Przerwij(); continue; }
            double zn = s == 0 ? -1 : 1;
            double pol = Polszer(stStyk!, glebStyk) + 0.05;
            var k = Swiat_(zn * pol, stStyk!.Kil, zStyk);
            var punkt = G(new W3(k.X, Ocean.Wysokosc(k.X, k.Z, czas), k.Z));
            var bok = prawo * (float)zn;
            // na boki i w górę, lekko do przodu (kadłub wbiega w niego: na garbie dolatuje do śmigieł)
            e.Krok(punkt - przod * 0.8f, bok * 0.66f + gora * 0.74f + przod * 0.10f, przod, 1.4f, los);
            float vm = (float)vPoz;
            e.P.InitialVelocityMin = 1 + 0.32f * vm * e.Sila; e.P.InitialVelocityMax = 2 + 0.78f * vm * e.Sila;
            e.P.Color = new Color(jas, jas, jas, Mathf.Clamp(e.Sila, 0, 1));
        }

        // --- redan: ślizg (≥ ~20 kt), dopóki stopień jest w wodzie ---
        var red = Swiat_(0, 0, ZRedanu - 0.3);
        double glRed = Ocean.Wysokosc(red.X, red.Z, czas) - red.Y;
        float silaRed = naWodzie ? Rampa(kt, 18, 38) * Rampa(glRed, -0.05, 0.2) : 0;
        GeoStacja? stRed = null;
        foreach (var st in geo.Kadlub.Stacje) if (st.Z <= ZRedanu - 0.3) stRed = st;
        for (int s = 0; s < 2; s++)
        {
            var e = redan[s];
            e.Sila += (silaRed - e.Sila) * 0.25f;
            bool wl = e.Sila > 0.03f;
            if (e.P.Emitting != wl) e.P.Emitting = wl;
            if (!wl) { e.Przerwij(); continue; }
            double zn = s == 0 ? -1 : 1;
            double pol = (stRed != null ? Polszer(stRed, Math.Max(glRed, 0)) : 1.2) + 0.05;
            var k = Swiat_(zn * pol, 0, ZRedanu - 0.3);
            var punkt = G(new W3(k.X, Ocean.Wysokosc(k.X, k.Z, czas), k.Z));
            e.Krok(punkt, prawo * (float)zn * 0.9f + gora * 0.3f - przod * 0.15f, przod, 0.5f, los);
            float vm = (float)vPoz;
            e.P.InitialVelocityMin = 1 + (0.15f + 0.08f * wybuch) * vm; e.P.InitialVelocityMax = 2 + (0.3f + 0.22f * wybuch) * vm;
            e.P.Color = new Color(jas, jas, jas, Mathf.Clamp(e.Sila * 0.85f, 0, 1));
        }

        // --- koguci ogon za redanem w ślizgu ---
        {
            float sila = silaRed * Rampa(kt, 25, 45) * (1 - Rampa(kt, 75, 92));
            ogon.Sila += (sila - ogon.Sila) * 0.25f;
            bool wl = ogon.Sila > 0.03f;
            if (ogon.P.Emitting != wl) ogon.P.Emitting = wl;
            if (!wl) ogon.Przerwij();
            else
            {
                var k = Swiat_(0, 0, ZRedanu + 1.2);
                var punkt = G(new W3(k.X, Ocean.Wysokosc(k.X, k.Z, czas), k.Z));
                ogon.Krok(punkt, gora * 0.8f - przod * 0.55f, prawo, 0.35f, los);
                ogon.P.InitialVelocityMin = 3 + 3 * ogon.Sila; ogon.P.InitialVelocityMax = 5 + 6 * ogon.Sila;
                ogon.P.Color = new Color(jas, jas, jas, Mathf.Clamp(ogon.Sila * 0.7f, 0, 1));
            }
        }
    }
}
