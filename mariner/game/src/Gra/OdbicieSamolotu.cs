// Odbicie samolotu w wodzie: druga kamera pod lustrem wody rysuje samo poszycie (bez wnętrza, nieba i cieni) do małego obrazu,
// a shadery/ocean.gdshader rozbija go na falach. Działa tylko nisko i blisko; dalej i wyżej odbicia i tak nie widać.
// ZGADNIĘTE (dobrane na oko): rozdzielczość obrazu, odległości zaniku.
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class OdbicieSamolotu : Node
{
    /// <summary>Warstwa rysowania, którą widzi kamera odbicia (ta sama liczba co WARSTWA_ODBICIA w samolot.gdshader).</summary>
    public const uint Warstwa = 1u << 17;
    const float ZanikOd = 120, ZanikDo = 260;    // m od kamery do samolotu
    const float WysOd = 15, WysDo = 45;          // m samolotu nad wodą

    public ShaderMaterial MatOceanu = null!;
    /// <summary>Szczegóły oceanu z ustawień: 0 = bez odbicia, 1 = 1/3, 2 = 1/2 rozdzielczości ekranu.</summary>
    public int Jakosc = 2;
    SubViewport obraz = null!; Camera3D kam = null!; Godot.Environment oto = null!;
    bool oznaczone, wl;

    public override void _Ready()
    {
        obraz = new SubViewport
        {
            Name = "Obraz", TransparentBg = true, UseHdr2D = true, Size = new Vector2I(64, 64),
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, PositionalShadowAtlasSize = 0, Msaa3D = Viewport.Msaa.Disabled,
        };
        AddChild(obraz);
        // własne otoczenie: bez nieba, mgły i poświaty; jasność liniowa, bo ekspozycję nakłada dopiero główny obraz
        oto = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Black,
            AmbientLightSource = Godot.Environment.AmbientSource.Color, ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
            TonemapMode = Godot.Environment.ToneMapper.Linear,
        };
        kam = new Camera3D { Environment = oto, CullMask = Warstwa, Near = 0.3f, Far = 400 };
        obraz.AddChild(kam);
        kam.Current = true;
        MatOceanu.SetShaderParameter("odbicie", obraz.GetTexture());
        MatOceanu.SetShaderParameter("odbicie_jest", false);
    }

    /// <summary>Po ustawieniu kamery gracza: lustrzana kamera względem średniego poziomu wody przy samolocie.</summary>
    public void Aktualizuj(Camera3D oczy, SamolotWizual wiz, W3 poz, double woda, Color nieboKolor)
    {
        float lustro = (float)woda;
        var ob = oczy.GlobalTransform;
        float odl = ob.Origin.DistanceTo(wiz.GlobalPosition);
        float sila = (1 - Mathf.SmoothStep(ZanikOd, ZanikDo, odl)) * (1 - Mathf.SmoothStep(WysOd, WysDo, (float)(poz.Y - woda)));
        bool ma = Jakosc > 0 && sila > 0.01f && ob.Origin.Y > lustro + 0.1f;
        if (ma != wl)
        {
            wl = ma;
            obraz.RenderTargetUpdateMode = ma ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
            MatOceanu.SetShaderParameter("odbicie_jest", ma);
        }
        if (!ma) return;
        if (!oznaczone) { oznaczone = true; wiz.OznaczPoszycie(Warstwa); }

        var ekran = GetTree().Root.Size;
        var roz = ekran / (Jakosc >= 2 ? 2 : 3);
        if (obraz.Size != roz) obraz.Size = roz;
        // odbicie w płaszczyźnie y = lustro zmienia skrętność, więc oś X kamery jest odwrócona (odbicie_vp to uwzględnia)
        Vector3 L(Vector3 w) => new(w.X, -w.Y, w.Z);
        kam.GlobalTransform = new Transform3D(new Basis(-L(ob.Basis.X), L(ob.Basis.Y), L(ob.Basis.Z)).Orthonormalized(), new Vector3(ob.Origin.X, 2 * lustro - ob.Origin.Y, ob.Origin.Z));
        kam.Fov = oczy.Fov; kam.KeepAspect = oczy.KeepAspect;
        // światło na spodzie płatowca: niebo odbite i rozproszone od wody
        oto.AmbientLightColor = nieboKolor; oto.AmbientLightEnergy = 0.8f;
        wiz.UstawLustro(lustro); wiz.LustroCzesci(Warstwa, lustro, poz.Y - woda < 0.8);
        MatOceanu.SetShaderParameter("odbicie_vp", kam.GetCameraProjection() * new Projection(kam.GlobalTransform.AffineInverse()));
        MatOceanu.SetShaderParameter("odbicie_sila", sila);
    }
}
