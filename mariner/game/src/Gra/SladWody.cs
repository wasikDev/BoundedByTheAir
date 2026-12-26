// Ślad samolotu na wodzie: fala od burt i pływaków oraz piana, która zostaje, rwie się i gaśnie (shadery/slad_wody/slad.glsl).
// Mapa na karcie graficznej (okno ok. 600 m wokół samolotu), czytana przez shadery/ocean.gdshader. Tylko obraz: hydrodynamika kadłuba
// i sieć zostają bez zmian, a każdy gracz liczy ślad u siebie z tej samej pozycji samolotu.
// ZGADNIĘTE: wysokość fali, siła piany i zasięg bryzgu w zależności od prędkości, czasy zaniku piany.
using System;
using Godot;
using Godot.Collections;
using Mariner.Sim;

namespace Mariner.Gra;

public sealed class SladWody
{
    /// <summary>Zanurzona część kadłuba albo pływaka: przód i tył przy wodzie (świat), połowa szerokości, wysokość fali [m], piana 0…1, bryzg na boki [m].</summary>
    public struct Cialo { public W3 Przod, Tyl; public float Pol, Fala, Piana, Bryzg; }

    const int N = 1024, Mipy = 5;
    const double Dx = 0.6;                  // m na teksel
    const double Podkrok = 0.1;             // s; dłuższa klatka liczy się w kilku podkrokach
    const double Pamiec = 100;              // s bez nowej piany, po których nie ma już czego liczyć
    public const float Bok = (float)(N * Dx);

    RenderingDevice? rd;
    Rid shader, potok, shMip, plMip, dane;
    readonly Rid[] tex = new Rid[2], zestaw = new Rid[2];
    readonly Rid[][] mipy = { new Rid[Mipy - 1], new Rid[Mipy - 1] };
    readonly Texture2Drd[] mapa = new Texture2Drd[2];
    int akt;                                // tekstura z ostatnim wynikiem
    int okX, okZ; bool jestOkno;
    W3 poprz; double poprzCzas = double.NaN, ostatniaPiana = double.NegativeInfinity;
    readonly float[] buf = new float[12 + 3 * 8];
    readonly byte[] bufB = new byte[(12 + 3 * 8) * 4];

    public bool Dziala => rd != null;
    /// <summary>Jest co pokazać: ocean może pominąć odczyt mapy.</summary>
    public bool Widoczny { get; private set; }
    public Texture2D Mapa => mapa[akt];
    /// <summary>Środek okna w świecie x, z.</summary>
    public Vector2 Srodek => new((float)((okX + N / 2) * Dx), (float)((okZ + N / 2) * Dx));

    public SladWody()
    {
        rd = RenderingServer.GetRenderingDevice();   // null w trybie Compatibility: ocean rysuje wtedy prosty ślad z punktów
        if (rd == null) return;
        try { Zbuduj(); }
        catch (Exception e) { GD.PrintErr("SLAD WODY: " + e.Message); rd = null; }
    }

    static RDUniform U(RenderingDevice.UniformType t, int binding, Rid r)
    {
        var u = new RDUniform { UniformType = t, Binding = binding };
        u.AddId(r);
        return u;
    }

    Rid Shader(string plik)
    {
        var spirv = GD.Load<RDShaderFile>(plik).GetSpirV();
        if (!string.IsNullOrEmpty(spirv.CompileErrorCompute)) throw new Exception(plik + ": " + spirv.CompileErrorCompute);
        return rd!.ShaderCreateFromSpirV(spirv);
    }

    void Zbuduj()
    {
        const RenderingDevice.UniformType Obraz = RenderingDevice.UniformType.Image;
        shader = Shader("res://shadery/slad_wody/slad.glsl"); potok = rd!.ComputePipelineCreate(shader);
        shMip = Shader("res://shadery/ocean_fft/mip.glsl"); plMip = rd.ComputePipelineCreate(shMip);
        dane = rd.StorageBufferCreate((uint)bufB.Length);
        var fmt = new RDTextureFormat
        {
            Format = RenderingDevice.DataFormat.R16G16B16A16Sfloat, Width = N, Height = N, Depth = 1, ArrayLayers = 1, Mipmaps = Mipy,
            TextureType = RenderingDevice.TextureType.Type2D,
            UsageBits = RenderingDevice.TextureUsageBits.StorageBit | RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.CanCopyToBit,
        };
        var w0 = new Rid[2];
        for (int i = 0; i < 2; i++)
        {
            tex[i] = rd.TextureCreate(fmt, new RDTextureView());
            mapa[i] = new Texture2Drd { TextureRdRid = tex[i] };
            var pop = w0[i] = Widok(i, 0);
            for (int m = 1; m < Mipy; m++)
            {
                var w = Widok(i, m);
                mipy[i][m - 1] = rd.UniformSetCreate(new Array<RDUniform> { U(Obraz, 0, pop), U(Obraz, 1, w) }, shMip, 0);
                pop = w;
            }
        }
        for (int i = 0; i < 2; i++)   // zestaw[i]: czyta i, pisze 1 − i
            zestaw[i] = rd.UniformSetCreate(new Array<RDUniform> { U(Obraz, 0, w0[i]), U(Obraz, 1, w0[1 - i]), U(RenderingDevice.UniformType.StorageBuffer, 2, dane) }, shader, 0);
        Wyczysc();
    }

    Rid Widok(int i, int mip) => rd!.TextureCreateSharedFromSlice(new RDTextureView(), tex[i], 0, (uint)mip, 1, RenderingDevice.TextureSliceType.Slice2D);

    void Wyczysc()
    {
        foreach (var t in tex) rd!.TextureClear(t, new Color(0, 0, 0, 0), 0, Mipy, 0, 1);
        jestOkno = false; Widoczny = false; ostatniaPiana = double.NegativeInfinity;
    }

    /// <summary>Co klatkę: ciała w wodzie (pusta lista = samolot w powietrzu), położenie i prędkość samolotu, czas symulacji.</summary>
    public void Licz(ReadOnlySpan<Cialo> ciala, W3 poz, W3 v, double czas)
    {
        if (rd == null) return;
        double dt = czas - poprzCzas;
        if (dt == 0) return;   // pauza
        var ruch = poz - poprz;
        poprzCzas = czas; poprz = poz;
        if (double.IsNaN(dt)) return;
        if (dt < 0 || dt > 5 || Math.Abs(ruch.X) + Math.Abs(ruch.Z) > 400) { Wyczysc(); return; }   // nowa misja albo przeniesienie samolotu
        foreach (var c in ciala) if (c.Piana > 0.01f || c.Fala > 0.01f) ostatniaPiana = czas;
        Widoczny = czas - ostatniaPiana < Pamiec;
        if (!Widoczny) { jestOkno = false; return; }

        // okno: samolot z przodu, ślad za nim; w powietrzu zostaje tam, gdzie był ślad
        int staryX = okX, staryZ = okZ;
        if (ciala.Length > 0 || !jestOkno)
        {
            double vp = Math.Sqrt(v.X * v.X + v.Z * v.Z), cof = vp > 1 ? Math.Min(vp * 12, 0.5 * Bok - 60) / vp : 0;
            okX = (int)Math.Floor((poz.X - v.X * cof) / Dx) - N / 2;
            okZ = (int)Math.Floor((poz.Z - v.Z * cof) / Dx) - N / 2;
            if (!jestOkno) { staryX = okX + 2 * N; staryZ = okZ + 2 * N; jestOkno = true; }   // całe okno od zera
        }
        int ile = Math.Clamp((int)Math.Ceiling(dt / Podkrok), 1, 10);
        Zapisz(ciala, ruch, czas, staryX, staryZ);
        Podkroki(ile, Math.Min(dt, 0.5) / ile);
    }

    void Zapisz(ReadOnlySpan<Cialo> ciala, W3 ruch, double czas, int staryX, int staryZ)
    {
        double rx = okX * Dx, rz = okZ * Dx;
        System.Array.Clear(buf);
        buf[4] = (float)ruch.X; buf[5] = (float)ruch.Z; buf[6] = (float)Dx; buf[7] = Math.Min(3, ciala.Length);
        buf[8] = (float)(czas % 3600);
        for (int i = 0; i < ciala.Length && i < 3; i++)
        {
            int o = 12 + i * 8; var c = ciala[i];
            buf[o] = (float)(c.Przod.X - rx); buf[o + 1] = (float)(c.Przod.Z - rz); buf[o + 2] = (float)(c.Tyl.X - rx); buf[o + 3] = (float)(c.Tyl.Z - rz);
            buf[o + 4] = c.Pol; buf[o + 5] = c.Fala; buf[o + 6] = c.Piana; buf[o + 7] = c.Bryzg;
        }
        Buffer.BlockCopy(buf, 0, bufB, 0, bufB.Length);
        Buffer.BlockCopy(new[] { okX, okZ, staryX, staryZ }, 0, bufB, 0, 16);
        rd!.BufferUpdate(dane, 0, (uint)bufB.Length, bufB);
    }

    static byte[] Stale(params float[] v)
    {
        var b = new byte[16];
        Buffer.BlockCopy(v, 0, b, 0, v.Length * 4);
        return b;
    }

    void Podkroki(int ile, double dt)
    {
        var r = rd!;
        long cl = r.ComputeListBegin();
        r.ComputeListBindComputePipeline(cl, potok);
        for (int k = 0; k < ile; k++)
        {
            r.ComputeListBindUniformSet(cl, zestaw[akt], 0);
            r.ComputeListSetPushConstant(cl, Stale((float)dt, 1 - (k + 1f) / ile, k == 0 ? 1 : 0, 0), 16);
            r.ComputeListDispatch(cl, N / 8, N / 8, 1);
            r.ComputeListAddBarrier(cl);
            akt = 1 - akt;
        }
        r.ComputeListBindComputePipeline(cl, plMip);
        for (int m = 1; m < Mipy; m++)
        {
            uint g = (uint)((N >> m) + 7) / 8;
            r.ComputeListBindUniformSet(cl, mipy[akt][m - 1], 0);
            r.ComputeListSetPushConstant(cl, Stale(0.25f, 0, 0, 0), 16);
            r.ComputeListDispatch(cl, g, g, 1);
            r.ComputeListAddBarrier(cl);
        }
        r.ComputeListEnd();
    }
}
