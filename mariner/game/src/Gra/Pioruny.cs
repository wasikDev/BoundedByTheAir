// Widoczne pioruny: kanał wyładowania z odgałęzieniami (siatka losowana z numeru błysku, więc u każdego gracza ta sama)
// i światło w chmurze wokół niego. Kiedy, gdzie i jaki: Sim/Pogoda.Blysk; jasność w czasie: BlyskTeraz (SwiatPogoda.cs).
// Do wody: od wnętrza chmury do morza. Pod chmurą: kanał pełznący 2–4 km tuż pod podstawą. W chmurze: samo światło.
// Zgadnięte: grubość na ekranie, jasność, liczba odgałęzień, kształt łamania (dobrane na oko, nie z pomiaru).
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Swiat
{
    /// <summary>Zrzuty: wyładowanie zatrzymane w szczycie błysku (GraUjeciaWalki.cs).</summary>
    public Pogoda.Piorun? PiorunProba;
    MeshInstance3D piorunSiatka = null!;
    ShaderMaterial matPioruna = null!;
    W3 piorunSw;            // punkt na morzu pod wyładowaniem (świat)
    bool piorunKanal;

    void ZbudujPiorun()
    {
        // rysowany po chmurach (−100), przed szybami i deszczem; ile chmury go zasłania, liczy sam shader
        matPioruna = new ShaderMaterial { Shader = GD.Load<Shader>("res://shadery/piorun.gdshader"), RenderPriority = -90 };
        piorunSiatka = new MeshInstance3D { MaterialOverride = matPioruna, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 300 };
        AddChild(piorunSiatka);
    }

    void NowyPiorun(Pogoda.Piorun p, W3 kam)
    {
        piorunSw = new W3(kam.X + Math.Sin(p.Az) * p.Odl, 0, kam.Z - Math.Cos(p.Az) * p.Odl);
        piorunKanal = p.Typ != Pogoda.TypPioruna.WChmurze;
        if (piorunKanal) piorunSiatka.Mesh = SiatkaPioruna(p, (float)Pogoda.PodstawaW(piorunSw.X, piorunSw.Z));
    }

    void AktualizujPiorun(Vector3 kameraLok, W3 kamSw, float gestMgly)
    {
        bool swieci = BlyskTeraz > 0.01f;
        piorunSiatka.Visible = swieci && piorunKanal;
        var lok = kameraLok + new Vector3((float)(piorunSw.X - kamSw.X), (float)-kamSw.Y, (float)(piorunSw.Z - kamSw.Z));   // morze pod piorunem w układzie sceny
        float podst = lok.Y + (float)Pogoda.PodstawaW(piorunSw.X, piorunSw.Z);
        // z daleka kanał ginie w deszczu, a widać całą wieżę rozświetloną od środka: dalej niż 3 km światło sięga szerzej i wyżej (zgadnięte)
        float odl = new Vector2(lok.X - kameraLok.X, lok.Z - kameraLok.Z).Length(), prom = Mathf.Clamp(odl * 0.2f, 650, 3500), dal = Mathf.Clamp((odl - 3000) / 9000, 0, 1);
        matChmury.SetShaderParameter("blysk_kol", swieci ? new Vector3(0.80f, 0.86f, 1f) * (4f + 8f * dal) * BlyskTeraz / adaptacja : Vector3.Zero);
        if (!swieci) return;
        matChmury.SetShaderParameter("blysk_poz", new Vector3(lok.X, podst + 250 + 1300 * dal, lok.Z)); matChmury.SetShaderParameter("blysk_prom", prom);
        if (!piorunKanal) return;
        piorunSiatka.Position = lok;
        matPioruna.SetShaderParameter("podstawa", podst);
        matPioruna.SetShaderParameter("mgla", gestMgly);
        matPioruna.SetShaderParameter("jasnosc", BlyskTeraz);
    }

    /// <summary>Wstęgi: VERTEX = punkt osi, NORMAL = kierunek kanału, UV = (strona ±1, jasność), UV2.x = względna szerokość.</summary>
    static ArrayMesh SiatkaPioruna(Pogoda.Piorun p, float podstawa)
    {
        var los = new Random(p.Nr * 7919 + 17);
        float R(float a, float b) => a + (b - a) * los.NextSingle();
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var uv2 = new List<Vector2>(); var idx = new List<int>();

        // łamana przez wielokrotne dzielenie odcinka na pół z odchyleniem proporcjonalnym do długości
        List<Vector3> Lamana(Vector3 a, Vector3 b, float krok, float odchyl)
        {
            var l = new List<Vector3> { a, b };
            while ((l[1] - l[0]).Length() > krok && l.Count < 600)
            {
                var m = new List<Vector3>(l.Count * 2) { l[0] };
                for (int i = 1; i < l.Count; i++)
                {
                    float d = (l[i] - l[i - 1]).Length() * odchyl;
                    m.Add((l[i] + l[i - 1]) / 2 + new Vector3(R(-d, d), R(-d, d) * 0.5f, R(-d, d)));
                    m.Add(l[i]);
                }
                l = m;
            }
            return l;
        }
        void Wstega(List<Vector3> l, float szer, float jas0, float jas1)
        {
            int b0 = v.Count;
            for (int i = 0; i < l.Count; i++)
            {
                var kier = (l[Math.Min(i + 1, l.Count - 1)] - l[Math.Max(i - 1, 0)]).Normalized();
                float t = i / (float)(l.Count - 1);
                for (int s = -1; s <= 1; s += 2) { v.Add(l[i]); n.Add(kier); uv.Add(new Vector2(s, Mathf.Lerp(jas0, jas1, t))); uv2.Add(new Vector2(szer * Mathf.Lerp(1, 0.55f + 0.45f * jas1, t), 0)); }
                if (i > 0) { int k = b0 + 2 * i; idx.AddRange(new[] { k - 2, k - 1, k, k - 1, k + 1, k }); }
            }
        }
        void Galaz(Vector3 od, Vector3 kier, float dl, float szer, float jas, int poziom)
        {
            var l = Lamana(od, od + kier * dl, 14, 0.2f);
            for (int i = 0; i < l.Count; i++) l[i] = new Vector3(l[i].X, Math.Max(l[i].Y, 4), l[i].Z);
            Wstega(l, szer, jas, 0);
            if (poziom > 0)
                for (int i = 0, ile = los.Next(1, 4); i < ile; i++)
                    Galaz(l[los.Next(l.Count / 5, l.Count * 4 / 5)], (kier + new Vector3(R(-0.8f, 0.8f), R(-0.5f, 0.3f), R(-0.8f, 0.8f))).Normalized(), dl * R(0.3f, 0.55f), szer * 0.6f, jas * 0.55f, poziom - 1);
        }

        if (p.Typ == Pogoda.TypPioruna.DoWody)
        {
            float h = podstawa + 350;
            var gl = Lamana(new Vector3(R(-0.35f, 0.35f) * h, h, R(-0.35f, 0.35f) * h), Vector3.Zero, 14, 0.2f);
            Wstega(gl, 1, 1, 1);
            for (int i = 0, ile = los.Next(5, 10); i < ile; i++)
            {
                var od = gl[los.Next(gl.Count / 10, gl.Count * 3 / 4)];
                float a = R(0, Mathf.Tau);
                Galaz(od, new Vector3(Mathf.Cos(a), R(-1.3f, -0.25f), Mathf.Sin(a)).Normalized(), R(0.25f, 0.8f) * Math.Max(od.Y, 60), 0.75f, 0.6f, 1);
            }
        }
        else
        {   // mniej więcej w poprzek patrzenia (±40°), żeby było go widać na całej długości
            float dl = R(1000, 2000), y = podstawa - 45, sk = (float)p.Az + R(-0.7f, 0.7f);
            var bok = new Vector3(Mathf.Cos(sk), 0, Mathf.Sin(sk));
            var gl = Lamana(-bok * dl + new Vector3(0, y, 0), bok * dl + new Vector3(0, y, 0), 30, 0.23f);
            for (int i = 0; i < gl.Count; i++) gl[i] = new Vector3(gl[i].X, y + 80 * MathF.Tanh((gl[i].Y - y) / 150), gl[i].Z);
            Wstega(gl, 0.8f, 0.8f, 0.8f);
            for (int i = 0, ile = los.Next(6, 11); i < ile; i++)
            {
                float a = R(0, Mathf.Tau);
                Galaz(gl[los.Next(gl.Count)], new Vector3(Mathf.Cos(a), R(-0.2f, 0.1f), Mathf.Sin(a)).Normalized(), R(250, 800), 0.65f, 0.55f, 1);
            }
        }
        var t2 = new Godot.Collections.Array(); t2.Resize((int)Mesh.ArrayType.Max);
        t2[(int)Mesh.ArrayType.Vertex] = v.ToArray(); t2[(int)Mesh.ArrayType.Normal] = n.ToArray();
        t2[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); t2[(int)Mesh.ArrayType.TexUV2] = uv2.ToArray(); t2[(int)Mesh.ArrayType.Index] = idx.ToArray();
        var siatka = new ArrayMesh(); siatka.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, t2);
        return siatka;
    }
}
