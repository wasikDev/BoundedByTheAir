// Krótkie fale oceanu (6 cm … 3 m) liczone co klatkę odwrotnym FFT na GPU (shadery/ocean_fft/*.glsl).
// Widmo z OceanWidmo (JONSWAP od wiatru z pogody), czas = czas symulacji hosta, więc wszyscy gracze widzą to samo morze.
// Wynik: dwie tablice tekstur (kaskady) z mipmapami: przesunięcie+piana i nachylenie+jakobian — czyta je shadery/ocean.gdshader.
// Dłuższe fale (≥ 3 m) zostają przy Gerstnerze z fizyki (Sim/Srodowisko.cs), żeby obraz zgadzał się z tym, co czuje kadłub.
using System;
using Godot;
using Godot.Collections;
using Mariner.Sim;

namespace Mariner.Gra;

public class OceanFft
{
    const int N = OceanWidmo.N, C = OceanWidmo.Kaskady;
    readonly int mipy = (int)Math.Log2(N) + 1;
    RenderingDevice? rd;
    Rid shWidmo, shFft, shZloz, shMip, plWidmo, plFft, plZloz, plMip;
    Rid texH0, texA, texB;
    readonly Rid[] texPrz = new Rid[C], texNach = new Rid[C];
    Rid setWidmo, setFft, setZloz;
    readonly System.Collections.Generic.List<Rid> setyMip = new(), widoki = new();
    public readonly Texture2Drd[] Przesuniecie = new Texture2Drd[C], Nachylenie = new Texture2Drd[C];
    bool gotowe;
    public OceanWidmo.Stat[] Stat = new OceanWidmo.Stat[C];
    public bool Dziala => rd != null && gotowe;
    double wiatrUst = -1, kierUst = -1, czasPoprz = double.NaN;

    public OceanFft()
    {
        rd = RenderingServer.GetRenderingDevice();   // null w trybie Compatibility (OpenGL) — wtedy ocean bez krótkich fal FFT
        if (rd == null) { GD.Print("OCEAN FFT: brak RenderingDevice, krótkie fale z szumu"); return; }
        try { Zbuduj(); }
        catch (Exception e) { GD.PrintErr("OCEAN FFT: " + e.Message); rd = null; gotowe = false; }
    }

    Rid Shader(string plik)
    {
        var spirv = GD.Load<RDShaderFile>(plik).GetSpirV();
        if (!string.IsNullOrEmpty(spirv.CompileErrorCompute)) throw new Exception(plik + ": " + spirv.CompileErrorCompute);
        return rd!.ShaderCreateFromSpirV(spirv);
    }

    Rid Tekstura(RenderingDevice.DataFormat f, int mipow, int warstw)
    {
        var fmt = new RDTextureFormat
        {
            Format = f, Width = N, Height = N, Depth = 1, ArrayLayers = (uint)warstw, Mipmaps = (uint)mipow,
            TextureType = warstw > 1 ? RenderingDevice.TextureType.Type2DArray : RenderingDevice.TextureType.Type2D,
            UsageBits = RenderingDevice.TextureUsageBits.StorageBit | RenderingDevice.TextureUsageBits.SamplingBit
                | RenderingDevice.TextureUsageBits.CanUpdateBit | RenderingDevice.TextureUsageBits.CanCopyFromBit | RenderingDevice.TextureUsageBits.CanCopyToBit,
        };
        return rd!.TextureCreate(fmt, new RDTextureView());
    }

    static RDUniform Obraz(int binding, params Rid[] tex)
    {
        var u = new RDUniform { UniformType = RenderingDevice.UniformType.Image, Binding = binding };
        foreach (var t in tex) u.AddId(t);
        return u;
    }

    Rid Zestaw(Rid sh, params RDUniform[] u) => rd!.UniformSetCreate(new Array<RDUniform>(u), sh, 0);

    Rid Widok(Rid tex, int mip)
    {
        var w = rd!.TextureCreateSharedFromSlice(new RDTextureView(), tex, 0, (uint)mip, 1, RenderingDevice.TextureSliceType.Slice2D);
        widoki.Add(w);
        return w;
    }

    void Zbuduj()
    {
        shWidmo = Shader("res://shadery/ocean_fft/widmo.glsl"); plWidmo = rd!.ComputePipelineCreate(shWidmo);
        shFft = Shader("res://shadery/ocean_fft/fft.glsl"); plFft = rd.ComputePipelineCreate(shFft);
        shZloz = Shader("res://shadery/ocean_fft/zloz.glsl"); plZloz = rd.ComputePipelineCreate(shZloz);
        shMip = Shader("res://shadery/ocean_fft/mip.glsl"); plMip = rd.ComputePipelineCreate(shMip);
        var f32 = RenderingDevice.DataFormat.R32G32B32A32Sfloat; var f16 = RenderingDevice.DataFormat.R16G16B16A16Sfloat;
        texH0 = Tekstura(f32, 1, C); texA = Tekstura(f32, 1, C); texB = Tekstura(f32, 1, C);
        setWidmo = Zestaw(shWidmo, Obraz(0, texH0), Obraz(1, texA), Obraz(2, texB));
        setFft = Zestaw(shFft, Obraz(0, texA), Obraz(1, texB));
        var prz0 = new Rid[C]; var nach0 = new Rid[C];
        for (int c = 0; c < C; c++)
        {
            texPrz[c] = Tekstura(f16, mipy, 1); texNach[c] = Tekstura(f16, mipy, 1);
            rd.TextureClear(texPrz[c], new Color(0, 0, 0, 0), 0, (uint)mipy, 0, 1);   // piana startuje od zera
            rd.TextureClear(texNach[c], new Color(0, 0, 1, 0), 0, (uint)mipy, 0, 1);
            prz0[c] = Widok(texPrz[c], 0); nach0[c] = Widok(texNach[c], 0);
            Rid pPrz = prz0[c], pNach = nach0[c];
            for (int m = 1; m < mipy; m++)
            {
                Rid w1 = Widok(texPrz[c], m), w2 = Widok(texNach[c], m);
                setyMip.Add(Zestaw(shMip, Obraz(0, pPrz), Obraz(1, w1)));
                setyMip.Add(Zestaw(shMip, Obraz(0, pNach), Obraz(1, w2)));
                pPrz = w1; pNach = w2;
            }
            Przesuniecie[c] = new Texture2Drd { TextureRdRid = texPrz[c] };
            Nachylenie[c] = new Texture2Drd { TextureRdRid = texNach[c] };
        }
        setZloz = Zestaw(shZloz, Obraz(0, texA), Obraz(1, texB), Obraz(2, prz0), Obraz(3, nach0));
        gotowe = true;
    }

    /// <summary>Nowe widmo, gdy zmienia się wiatr (pogoda) albo stan morza (wpływa na kalibrację nachyleń).</summary>
    public void UstawWiatr(double wiatrKt, double zKierunku, bool zawsze = false)
    {
        if (!Dziala || (!zawsze && Math.Abs(wiatrKt - wiatrUst) < 0.01 && Math.Abs(zKierunku - kierUst) < 0.01)) return;
        wiatrUst = wiatrKt; kierUst = zKierunku;
        var h0 = OceanWidmo.Zbuduj(wiatrKt, zKierunku, 1944, out Stat);
        for (int c = 0; c < C; c++)
        {
            var b = new byte[h0[c].Length * 4];
            Buffer.BlockCopy(h0[c], 0, b, 0, b.Length);
            rd!.TextureUpdate(texH0, (uint)c, b);
        }
    }

    static byte[] Floaty(params float[] v)
    {
        var b = new byte[((v.Length * 4 + 15) / 16) * 16];
        Buffer.BlockCopy(v, 0, b, 0, v.Length * 4);
        return b;
    }

    /// <summary>Co klatkę: widmo w chwili czas → 4 odwrotne FFT (wiersze, kolumny) → mapy + piana → mipmapy.</summary>
    public void Licz(double czas)
    {
        if (!Dziala) return;
        double dt = double.IsNaN(czasPoprz) ? 0 : Math.Clamp(czas - czasPoprz, 0, 0.25);
        czasPoprz = czas;
        var r = rd!;
        float t = (float)(czas % 3600.0);   // float: okres godziny wystarcza, skok raz na godzinę niewidoczny w zmarszczkach
        long cl = r.ComputeListBegin();
        r.ComputeListBindComputePipeline(cl, plWidmo);
        r.ComputeListBindUniformSet(cl, setWidmo, 0);
        var pc = Floaty((float)OceanWidmo.Kafel[0], (float)OceanWidmo.Kafel[1], 1, 1, t, N, 0, 0);
        r.ComputeListSetPushConstant(cl, pc, (uint)pc.Length);
        r.ComputeListDispatch(cl, N / 8, N / 8, C);
        r.ComputeListAddBarrier(cl);
        r.ComputeListBindComputePipeline(cl, plFft);
        r.ComputeListBindUniformSet(cl, setFft, 0);
        foreach (float kol in new[] { 0f, 1f })
        {
            var p = Floaty(kol, 0, 0, 0);
            r.ComputeListSetPushConstant(cl, p, (uint)p.Length);
            r.ComputeListDispatch(cl, 1, N, C);
            r.ComputeListAddBarrier(cl);
        }
        r.ComputeListBindComputePipeline(cl, plZloz);
        r.ComputeListBindUniformSet(cl, setZloz, 0);
        // λ (poziome „zaostrzenie”): krótkie fale wiatrowe są strome, ale nie łamią się w kaskadzie zmarszczek
        var pz = Floaty(1.0f, 0.8f, 1, 1, (float)dt, 2.5f, 0.55f, 0);
        r.ComputeListSetPushConstant(cl, pz, (uint)pz.Length);
        r.ComputeListDispatch(cl, N / 8, N / 8, C);
        r.ComputeListAddBarrier(cl);
        r.ComputeListBindComputePipeline(cl, plMip);
        var pm = Floaty(0.25f, 0, 0, 0);
        for (int m = 1; m < mipy; m++)
        {
            uint roz = (uint)Math.Max(1, N >> m), g = (roz + 7) / 8;
            for (int c = 0; c < C; c++)
                for (int k = 0; k < 2; k++)
                {
                    r.ComputeListBindUniformSet(cl, setyMip[(c * (mipy - 1) + m - 1) * 2 + k], 0);
                    r.ComputeListSetPushConstant(cl, pm, (uint)pm.Length);
                    r.ComputeListDispatch(cl, g, g, 1);
                }
            r.ComputeListAddBarrier(cl);
        }
        r.ComputeListEnd();
    }
}
