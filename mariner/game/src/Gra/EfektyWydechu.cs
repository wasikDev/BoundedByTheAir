// Wydechy R-2600 (2026-12-21): płomienie z rur wydechowych, strzały przy rozruchu i przy gwałtownym odjęciu gazu,
// dym przy zimnym rozruchu, przy pełnej mocy (bogata mieszanka) i z uszkodzonego silnika; poświata na gondoli w nocy.
// Wszystko z telemetrii migawki (Obr, Mp, Dziala, DzwFlagi, Cht, Spraw) — klienci widzą to samo co host (strzały losowane
// u każdego osobno, tylko chwila, nie stan). Węzeł w układzie MODELU (jak EfektyWyciekow).
// ZGADNIĘTE: położenie wylotów (dwie krótkie rury w dolnej części gondoli, tuż za klapami osłony, z ~8,0 — brak rysunku
// wydechu PBM-3D w materiałach), długości i kolory płomieni, czasy dymu i częstość strzałów.
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class EfektyWydechu : Node3D
{
    sealed class Silnik
    {
        public CpuParticles3D Plomien = null!, Strzal = null!;
        public Slad Dym = null!;
        public OmniLight3D Swiatlo = null!;
        public Vector3 Srodek;               // środek między wylotami (model)
        public bool PoprzDziala, Pierwsza = true;
        public float OdStartu = 99, DymZimny, DymZgaszenie, StrzalT, DoStrzalu, PoprzMp, Odpalanie;
        public float DymTeraz, OdRozrusznika = 99;
    }

    readonly Geometria geo;
    readonly Silnik[] s = { new(), new() };
    readonly System.Random los = new(5);
    StandardMaterial3D matDym = null!;

    public EfektyWydechu(Geometria g) { geo = g; }
    public EfektyWydechu() { geo = new Geometria(); }

    static Color C(float r, float g, float b, float a) => new(r, g, b, a);

    public override void _Ready()
    {
        // płomień w biegu: niebiesko-fioletowy rdzeń przy rurze, pomarańczowy koniec (dodawany — widać go w nocy, w dzień ledwo)
        var grBieg = Czastki.Grad((0, C(0.35f, 0.45f, 1f, 0)), (0.1f, C(0.3f, 0.38f, 1f, 0.75f)), (0.45f, C(0.4f, 0.42f, 0.95f, 0.5f)),
            (0.75f, C(0.95f, 0.45f, 0.12f, 0.35f)), (1, C(0.6f, 0.15f, 0.04f, 0)));
        // strzał (rozruch, odjęcie gazu): żółto-pomarańczowy kłąb ognia, mieszany — widoczny też w dzień
        var grStrzal = Czastki.Grad((0, C(1f, 0.95f, 0.7f, 0)), (0.06f, C(1f, 0.85f, 0.4f, 1)), (0.4f, C(1f, 0.5f, 0.1f, 0.85f)),
            (0.8f, C(0.6f, 0.2f, 0.05f, 0.4f)), (1, C(0.15f, 0.1f, 0.08f, 0)));
        // dym: z rury szarawy, rozwiewa się w jasną, sinawą mgłę
        var grDym = Czastki.Grad((0, C(0.7f, 0.72f, 0.76f, 0)), (0.05f, C(0.62f, 0.64f, 0.68f, 0.55f)), (0.4f, C(0.72f, 0.74f, 0.78f, 0.35f)),
            (1, C(0.85f, 0.86f, 0.88f, 0)));
        var mBieg = Czastki.MatJezyk(true);
        var mStrzal = Czastki.MatJezyk();
        matDym = Czastki.Mat(Colors.White);

        for (int i = 0; i < 2; i++)
        {
            var sm = geo.Smigla.TryGetValue(i == 0 ? "L" : "R", out var g) ? g.Srodek : new[] { i == 0 ? -3.59 : 3.59, 4.34, 5.73 };
            float x = (float)sm[0], y = (float)sm[1];
            var e = s[i];
            // dwa wyloty: dolne boki gondoli (pierścień r ~0,95 wokół osi h 4,34), tuż za klapami osłony (z 7,6)
            var wyl = new[] { new Vector3(x - 0.68f, y - 0.72f, 8.0f), new Vector3(x + 0.68f, y - 0.72f, 8.0f) };
            e.Srodek = new Vector3(x, y - 0.78f, 8.1f);

            e.Plomien = new CpuParticles3D
            {
                Emitting = false, Amount = 36, Lifetime = 0.09f, LocalCoords = true,
                Mesh = new QuadMesh { Size = new Vector2(0.2f, 0.75f), Material = mBieg },
                EmissionShape = CpuParticles3D.EmissionShapeEnum.Points, EmissionPoints = wyl,
                Direction = new Vector3(0, -0.12f, 1), Spread = 6, InitialVelocityMin = 6, InitialVelocityMax = 10,
                Gravity = Vector3.Zero, ScaleAmountMin = 0.8f, ScaleAmountMax = 1.2f, ScaleAmountCurve = Czastki.Plomien(), ColorRamp = grBieg,
                ParticleFlagAlignY = true, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            e.Strzal = new CpuParticles3D
            {
                Emitting = false, Amount = 40, Lifetime = 0.22f, LocalCoords = true,
                Mesh = new QuadMesh { Size = new Vector2(0.38f, 1.0f), Material = mStrzal },
                EmissionShape = CpuParticles3D.EmissionShapeEnum.Points, EmissionPoints = wyl,
                Direction = new Vector3(0, -0.2f, 1), Spread = 18, InitialVelocityMin = 5, InitialVelocityMax = 11,
                Gravity = Vector3.Zero, ScaleAmountMin = 0.7f, ScaleAmountMax = 1.5f, ScaleAmountCurve = Czastki.Plomien(), ColorRamp = grStrzal,
                ParticleFlagAlignY = true, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(e.Plomien); AddChild(e.Strzal);

            var dym = new CpuParticles3D
            {
                Emitting = false, Amount = 260, Lifetime = 5.0f,
                Mesh = new QuadMesh { Size = new Vector2(3.2f, 3.2f), Material = matDym },
                Spread = 14, InitialVelocityMin = 4, InitialVelocityMax = 7, Gravity = new Vector3(0, 0.25f, 0),
                DampingMin = 1.2f, DampingMax = 2.5f, ScaleAmountMin = 0.7f, ScaleAmountMax = 1.3f, ScaleAmountCurve = Czastki.Rosnie(0.12f),
                ColorRamp = grDym, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            Czastki.Obrot(dym, 20);
            e.Dym = new Slad(dym, true);

            e.Swiatlo = new OmniLight3D
            {
                Position = e.Srodek + new Vector3(0, -0.1f, 0.5f), LightColor = new Color(1f, 0.55f, 0.25f), LightEnergy = 0,
                OmniRange = 2.2f, OmniAttenuation = 2.0f, ShadowEnabled = false, Visible = false, LightVolumetricFogEnergy = 0, LightSpecular = 0.2f,
            };
            AddChild(e.Swiatlo);
        }
    }

    float L() => (float)los.NextDouble();

    /// <summary>Co klatkę z telemetrii (host i klienci).</summary>
    public void Aktualizuj(float[]? t, double dtd)
    {
        if (t == null || t.Length < Tel.Ile) return;
        float dt = (float)System.Math.Clamp(dtd, 0, 0.5);
        float dzien = Mathf.Clamp(Swiat.DzienTeraz, 0, 1);
        float ciemno = 1 - Mathf.SmoothStep(0.05f, 0.75f, dzien);
        float jasSw = 0.1f + 0.9f * dzien;   // dym jest nieoświetlony (unshaded) — w nocy ciemny, nie świecący
        int flagi = (int)t[Tel.DzwFlagi];
        for (int i = 0; i < 2; i++)
        {
            var e = s[i];
            bool dziala = t[Tel.Dziala0 + i] > 0.5f;
            bool rozr = (flagi & (i == 0 ? Tel.DzRozrL : Tel.DzRozrP)) != 0;
            float obr = t[Tel.Obr0 + i], mp = t[Tel.Mp0 + i], cht = t[Tel.Cht0 + i], spraw = t[Tel.Spraw0 + i];

            if (e.Pierwsza) { e.PoprzDziala = dziala; e.PoprzMp = mp; e.Pierwsza = false; }   // wczytanie w locie: bez „rozruchu”
            // rozruch: zapłon po kręceniu — seria strzałów przez ~3 s i kłąb dymu, tym gęstszy, im zimniejszy silnik.
            // Tylko po kręceniu rozrusznikiem (nie przy wczytaniu stanu w locie ani dołączeniu do gry)
            e.OdRozrusznika = rozr ? 0 : e.OdRozrusznika + dt;
            if (dziala && !e.PoprzDziala && e.OdRozrusznika < 5)
            {
                e.OdStartu = 0; e.Odpalanie = 3.0f; e.DoStrzalu = 0;
                e.DymZimny = Mathf.Clamp((170 - cht) / 120, 0.35f, 1);
            }
            if (!dziala && e.PoprzDziala) { e.DymZgaszenie = 0.5f; if (L() < 0.4f) e.StrzalT = 0.15f; }
            e.PoprzDziala = dziala;
            e.OdStartu += dt;

            // strzały: przy odpalaniu losowo co 0,15–0,6 s; przy gwałtownym odjęciu gazu na wysokich obrotach (dopalanie w wydechu)
            float dMp = (mp - e.PoprzMp) / System.Math.Max(dt, 1e-3f);
            e.PoprzMp = mp;
            if (dziala && obr > 1400 && dMp < -10 && e.Odpalanie <= 0) { e.Odpalanie = 0.9f; e.DoStrzalu = 0.1f; }
            if (dziala && spraw < 0.5f && L() < dt * (0.5f - spraw) * 2.5f) e.StrzalT = 0.1f + 0.1f * L();   // przerywa, strzela
            if (e.Odpalanie > 0)
            {
                e.Odpalanie -= dt; e.DoStrzalu -= dt;
                if (e.DoStrzalu <= 0) { e.StrzalT = 0.08f + 0.14f * L(); e.DoStrzalu = 0.15f + 0.45f * L(); }
            }
            if (e.StrzalT > 0) e.StrzalT -= dt;
            bool strzal = e.StrzalT > 0;
            if (e.Strzal.Emitting != strzal) e.Strzal.Emitting = strzal;

            // płomień w biegu: długość z ciśnienia doładowania, kolor z mieszanki (przy mocy startowej bogata → więcej pomarańczu)
            float moc = dziala && obr > 250 ? Mathf.Clamp((mp - 15) / 35, 0.15f, 1.2f) : 0;
            float widac = moc * (0.08f + 0.92f * ciemno) * Mathf.Lerp(0.6f, 1f, spraw);
            bool plomien = widac > 0.01f;
            if (e.Plomien.Emitting != plomien) e.Plomien.Emitting = plomien;
            if (plomien)
            {
                float migot = 0.85f + 0.3f * L();
                e.Plomien.Color = new Color(widac * migot, widac * migot, widac * migot, 1);
                e.Plomien.ScaleAmountMin = 0.55f + 0.6f * moc; e.Plomien.ScaleAmountMax = 0.8f + 0.9f * moc;
                e.Plomien.InitialVelocityMax = 8 + 6 * moc;
            }

            // poświata na gondoli i skrzydle w nocy; strzał rozświetla też o zmierzchu
            float sw = ciemno * (0.08f * moc * (0.8f + 0.4f * L())) + (strzal ? 0.9f * (0.3f + 0.7f * ciemno) * (0.7f + 0.6f * L()) : 0);
            e.Swiatlo.Visible = sw > 0.01f;
            e.Swiatlo.LightEnergy = sw;

            // dym: zimny rozruch (gaśnie z nagrzewaniem i czasem), kręcenie (niespalone paliwo), wyłączenie,
            // bogata mieszanka przy pełnej mocy (lekki), uszkodzony silnik (ciemny)
            e.DymZimny *= Mathf.Exp(-dt / (cht < 100 ? 9f : 5f));
            e.DymZgaszenie *= Mathf.Exp(-dt / 1.5f);
            float dymUszk = dziala ? Mathf.Clamp((0.75f - spraw) * 1.2f, 0, 0.9f) : 0;
            float dym = (dziala ? e.DymZimny * (e.OdStartu < 2.5f ? 1f : 0.6f) : 0) + (rozr ? 0.25f + (strzal ? 0.4f : 0) : 0)
                + e.DymZgaszenie + (dziala && mp > 42 ? 0.08f : 0) + dymUszk + (strzal ? 0.5f : 0);
            dym = Mathf.Clamp(dym, 0, 1);
            e.DymTeraz += (dym - e.DymTeraz) * Mathf.Min(1, dt * 6);
            bool dymWl = e.DymTeraz > 0.02f;
            if (e.Dym.P.Emitting != dymWl) e.Dym.P.Emitting = dymWl;
            if (dymWl)
            {
                float szary = Mathf.Lerp(1f, 0.3f, Mathf.Clamp(dymUszk + (strzal ? 0.3f : 0), 0, 1)) * jasSw;
                e.Dym.P.Color = new Color(szary, szary, szary, e.DymTeraz);
                // podmuch śmigła niesie dym do tyłu; w locie struga i tak zostawia go za samolotem
                float podmuch = 2 + 14 * Mathf.Clamp(obr / 2600, 0, 1);
                e.Dym.P.InitialVelocityMin = podmuch * 0.7f; e.Dym.P.InitialVelocityMax = podmuch;
                e.Dym.Krok(this, e.Srodek, new Vector3(0.7f, 0.08f, 0.15f), new Vector3(0, -0.05f, 1));
            }
            else e.Dym.Przerwij();
        }
    }
}
