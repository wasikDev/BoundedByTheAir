// Wieżyczka dziobowa (Martin 250SH) z modelu GPT z 28.12.2026: assets/stanowiska/WIEZ_BOW.glb (tools/models/wiezyczka_dziobowa.py).
// Kula z ramami i szkłem zastępuje siatki WIEZ_BOW_EL i SZYBY_WIEZ_BOW_EL z PBM3D_gra.glb, więc obrót, dziury, pęknięcia i krople działają
// jak dotąd. Fotel, napisy, przełączniki, wskazówka i rękojeści dokłada Kokpit (KokpitWieze.cs). Cała kula jedzie razem ze strzelcem.
using Godot;

namespace Mariner.Gra;

public static class WiezyczkaDziobowa
{
    public const string Sciezka = "res://assets/stanowiska/WIEZ_BOW.glb";
    static readonly string[] Kula = { "WIEZ_BOW_EL", "SZYBY_WIEZ_BOW_EL" };
    static PackedScene? wzor;

    public static bool Jest => ResourceLoader.Exists(Sciezka);
    static Node3D Nowa() => (wzor ??= GD.Load<PackedScene>(Sciezka)).Instantiate<Node3D>();

    /// <summary>Przed zamianą materiałów płatowca: nowa kula w węzłach starej.</summary>
    public static void Podmien(Node3D model)
    {
        if (!Jest) { GD.PrintErr("Wieżyczka dziobowa: brak " + Sciezka); return; }
        var n = Nowa();
        foreach (var nazwa in Kula)
        {
            if (model.FindChild(nazwa, true, false) is not MeshInstance3D stara || n.FindChild(nazwa, true, false) is not MeshInstance3D nowa) { GD.PrintErr("Wieżyczka dziobowa: brak " + nazwa); continue; }
            Farby(nowa.Mesh);
            stara.Mesh = nowa.Mesh;
        }
        n.Free();
    }

    /// <summary>Wnętrze bez kuli: części do zawieszenia pod WIEZ_BOW_EL.</summary>
    public static Node3D? Wnetrze()
    {
        if (!Jest) return null;
        var n = Nowa(); n.Name = "WIEZ_BOW_WNETRZE";
        foreach (var nazwa in Kula) if (n.FindChild(nazwa, true, false) is { } k) { k.GetParent().RemoveChild(k); k.Free(); }
        return n;
    }

    /// <summary>Mapy farby z kokpitu (w pliku ich nie ma, żeby nie powielać 4 MB) i zacienienie z kolorów wierzchołków.</summary>
    public static void Farby(Mesh mesh)
    {
        for (int s = 0; s < mesh.GetSurfaceCount(); s++)
        {
            if (mesh.SurfaceGetMaterial(s) is not StandardMaterial3D m || m.Transparency != BaseMaterial3D.TransparencyEnum.Disabled) continue;
            m.VertexColorUseAsAlbedo = true;
            if (m.ResourceName is not ("KP_black" or "KP_rail" or "KP_green" or "MAT_Wieza_paint")) continue;
            m.AlbedoTexture = GD.Load<Texture2D>("res://assets/kokpit/KOKPIT_1_0_Paint.jpg");
            m.NormalEnabled = true; m.NormalScale = 0.48f; m.NormalTexture = GD.Load<Texture2D>("res://assets/kokpit/KOKPIT_1_0_Tooth.jpg");
            var orm = GD.Load<Texture2D>("res://assets/kokpit/KOKPIT_1_0_Gloss.jpg");
            m.RoughnessTexture = orm; m.RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Green;
            m.MetallicTexture = orm; m.MetallicTextureChannel = BaseMaterial3D.TextureChannel.Blue;
        }
    }
}

/// <summary>Poza strzelca w kuli, układ wieżyczki (początek w osi obrotu, −Z do dziobu). Policzona z siedziska i podnóżka modelu.
/// Zgadnięte: strzelec o 10% drobniejszy od reszty załogi, bo zwykła postać (1,75 m) nie mieści się między siedziskiem a szkłem.</summary>
public static class StrzelecDziobowy
{
    public static readonly Vector3 Os = new(0, 2.86f, 0.58f);
    public static readonly Vector3 Biodra = new(0, -0.295f, 0.24f);
    public const float Skala = 0.9f, Pochyl = 0.38f;
    public static readonly (float Uda, float Lydki) Nogi = (2.25f, -1.80f);
}
