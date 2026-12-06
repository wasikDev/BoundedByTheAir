// Matematyka podwójnej precyzji dla symulacji (bez zależności od Godota, testowalna w konsoli).
// Układ ciała = układ Godota: +X w prawo, +Y w górę, +Z do tyłu (przód to −Z).
using System;
using System.Runtime.CompilerServices;

namespace Mariner.Sim;

public struct W3
{
    public double X, Y, Z;
    public W3(double x, double y, double z) { X = x; Y = y; Z = z; }
    public static readonly W3 Zero = new(0, 0, 0);
    public static readonly W3 Gora = new(0, 1, 0);
    public static readonly W3 Przod = new(0, 0, -1);
    public static readonly W3 Prawo = new(1, 0, 0);

    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static W3 operator +(W3 a, W3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static W3 operator -(W3 a, W3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static W3 operator -(W3 a) => new(-a.X, -a.Y, -a.Z);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static W3 operator *(W3 a, double s) => new(a.X * s, a.Y * s, a.Z * s);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static W3 operator *(double s, W3 a) => new(a.X * s, a.Y * s, a.Z * s);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static W3 operator /(W3 a, double s) => new(a.X / s, a.Y / s, a.Z / s);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static double Dot(W3 a, W3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static W3 Cross(W3 a, W3 b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    public double Dl => Math.Sqrt(X * X + Y * Y + Z * Z);
    public double Dl2 => X * X + Y * Y + Z * Z;
    public W3 Norm() { double l = Dl; return l > 1e-12 ? this / l : Zero; }
    public override string ToString() => $"({X:F2}, {Y:F2}, {Z:F2})";
}

public struct Kw
{
    public double W, X, Y, Z;
    public Kw(double w, double x, double y, double z) { W = w; X = x; Y = y; Z = z; }
    public static readonly Kw I = new(1, 0, 0, 0);

    public static Kw Os(W3 os, double kat)
    {
        os = os.Norm(); double s = Math.Sin(kat * 0.5);
        return new Kw(Math.Cos(kat * 0.5), os.X * s, os.Y * s, os.Z * s);
    }

    public static Kw operator *(Kw a, Kw b) => new(
        a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z,
        a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
        a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
        a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W);

    public Kw Sprzezony => new(W, -X, -Y, -Z);

    public Kw Norm()
    {
        double l = Math.Sqrt(W * W + X * X + Y * Y + Z * Z);
        return new Kw(W / l, X / l, Y / l, Z / l);
    }

    /// <summary>Obraca wektor z układu ciała do świata.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public W3 Obroc(W3 v)
    {
        // v' = v + 2w(q×v) + 2q×(q×v)
        var q = new W3(X, Y, Z);
        var t = 2.0 * W3.Cross(q, v);
        return v + W * t + W3.Cross(q, t);
    }

    /// <summary>Obraca wektor ze świata do układu ciała.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public W3 OdwrocObroc(W3 v) => Sprzezony.Obroc(v);

    /// <summary>Kąty: kurs (0 = północ = −Z, w prawo dodatnio), pochylenie, przechylenie [rad].</summary>
    public void Katy(out double kurs, out double pochylenie, out double przechylenie)
    {
        var przod = Obroc(W3.Przod);
        var gora = Obroc(W3.Gora);
        var prawo = Obroc(W3.Prawo);
        pochylenie = Math.Asin(Math.Clamp(przod.Y, -1, 1));
        kurs = Math.Atan2(przod.X, -przod.Z);
        if (kurs < 0) kurs += 2 * Math.PI;
        // przechylenie: dodatnie, gdy prawe skrzydło idzie w dół
        przechylenie = Math.Atan2(-W3.Dot(prawo, W3.Gora), W3.Dot(gora, W3.Gora));
    }

    public static Kw ZKatow(double kurs, double pochylenie, double przechylenie)
    {
        // kurs wokół −Y (w prawo dodatnio), potem pochylenie wokół +X, potem przechylenie wokół −Z
        var qk = Os(W3.Gora, -kurs);
        var qp = Os(W3.Prawo, pochylenie);
        var qr = Os(W3.Przod, przechylenie);
        return (qk * qp * qr).Norm();
    }
}

public static class Jedn
{
    public const double Kt = 0.514444;          // m/s na węzeł
    public const double Ft = 0.3048;            // m na stopę
    public const double Lb = 0.45359237;        // kg na funt
    public const double Hp = 745.7;             // W na KM (hp)
    public const double InHg = 3386.39;         // Pa na cal Hg
    public const double G = 9.80665;
    public const double Deg = Math.PI / 180.0;
    public static double Lerp(double a, double b, double t) => a + (b - a) * t;
    public static double Smooth(double e0, double e1, double x)
    {
        double t = Math.Clamp((x - e0) / (e1 - e0), 0, 1);
        return t * t * (3 - 2 * t);
    }
    /// <summary>Ruch w stronę celu z ograniczoną prędkością.</summary>
    public static double Ku(double v, double cel, double maxKrok) => v + Math.Clamp(cel - v, -maxKrok, maxKrok);
}
