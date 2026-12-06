using System;
using Mariner.Sim;
static class Debug
{
    static double SX(Samolot s){double x=0;foreach(var p in s.Pasy)x+=p.Sila.X;return x;}
    public static void Swobodny(Geometria geo)
    {
        var s = new Samolot(geo, 50000); s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        s.UstawWPowietrzu(new W3(0, 1000, 0), 0, 140);
        for (int i = 0; i <= 120 * 6; i++)
        {
            if (i % 30 == 0)
            {
                s.Q.Katy(out _, out double p, out double r);
                double lw = 0; foreach (var x in s.Pasy) lw += x.Sila.Y;
                double lt = 0; foreach (var x in s.Usterzenie) lt += x.Sila.Y;
                Console.WriteLine($"t={i/120.0:F2} IAS {s.IasKt:F0} poch {p/Jedn.Deg:F1} prze {r/Jedn.Deg:F1} α {s.Alfa/Jedn.Deg:F1} Nz {s.Nz:F2} Lw {lw/1000:F0}kN Lt {lt/1000:F1}kN Om {s.Om} Vy {s.Vy:F1} β {s.Beta/Jedn.Deg:F2} finX {s.Usterzenie[4].Sila.X/1000:F2},{s.Usterzenie[5].Sila.X/1000:F2} finα {s.Usterzenie[4].Alfa/Jedn.Deg:F2} Mw {s.DbgSkrzydlo/1000} Mu {(s.DbgUsterzenie)/1000}");
            }
            s.Krok(1.0/120);
        }
        Debug2.Dump(s);
    }
}
static class Debug2
{
    public static void Dump(Samolot s)
    {
        foreach (var p in s.Usterzenie) Console.WriteLine($"  nr {p.Nr} st {p.Strona} poz {p.Poz} F {p.Sila/1000} M {W3.Cross(p.Poz,p.Sila)/1000}");
    }
}
