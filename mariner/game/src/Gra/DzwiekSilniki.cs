// Silniki R-2600 z pętli policzonych poza grą (tools/audio/generuj_silniki_m2.py → assets/audio/silniki/, 2026-12-22;
// użytkownik wybrał je po odsłuchu zamiast nagrań, które miały tę samą wysokość przy każdych obrotach).
// Siedem zakresów obrotów × lekki/mocny gaz × kabina/zewnątrz; wydech i śmigło są w jednej pętli. Grają tylko sąsiednie
// zakresy, strojone o najwyżej ~25 % (poniżej 700 obr/min mocniej: rozruch i dobieg). Pętle nieużywane stoją.
// Szarpanie, przerywanie, wiatrak, rozrusznik i zdarzenia dalej grają nagrania z DzwiekBiblioteka.cs.
using System;
using Godot;
using Mariner.Audio;

namespace Mariner.Gra;

public partial class Dzwiek
{
    // te same liczby co OBROTY w generuj_silniki_m2.py; mocny gaz < 0 = brak osobnej pętli
    static readonly double[] PetObr = { 700, 1000, 1400, 1800, 2200, 2500, 2800 };
    static readonly double[] PetLekko = { 0.05, 0.07, 0.12, 0.14, 0.18, 0.20, 0.25 };
    static readonly double[] PetMocno = { -1, -1, 0.35, 0.50, 0.68, 0.85, 1.0 };
    // Rozstrój prawego silnika (powolne dudnienie) liczy Drgania.RozstrojPrawego, żeby kabina drżała w tym samym rytmie.

    // Głośność w kabinie. Godot tnie głośność źródła PO uwzględnieniu odległości na MaxDb (+6 dB), a przy UnitSize 25 i silniku 5 m od
    // pilota samo zbliżenie daje +14 dB: wszystko powyżej ok. 45 % mocy grało równie głośno i dodanie gazu do startu nie robiło różnicy
    // (zmierzone 2026-12-22). Pętle kabinowe mają więc mały UnitSize, start zostaje tak głośny jak był, a mniejszy gaz jest cichszy.
    const float JednKabiny = 8;
    const double GlosStart = 0.8, DbStart = 1.0, Rozpietosc = 0.75;   // głośność przy pełnej mocy przed zmianą; dB źródła; ściśnięcie skali
    static double GlosKabiny(double g) => g <= 1e-4 ? 0 : Math.Pow(10, DbStart / 20) * Math.Pow(g / GlosStart, Rozpietosc);

    // [silnik, 0 kabina / 1 zewnątrz, zakres, 0 lekko / 1 mocno]
    readonly AudioStreamPlayer3D?[,,,] petla = new AudioStreamPlayer3D?[2, 2, 7, 2];
    readonly double[,,,] glP = new double[2, 2, 7, 2];
    bool petleSilnika;

    void ZbudujPetleSilnika(int i, Vector3 poz)
    {
        string[] persp = { "kab", "zewn" }, gaz = { "lekko", "mocno" };
        for (int w = 0; w < 2; w++)
            for (int k = 0; k < PetObr.Length; k++)
                for (int m = 0; m < 2; m++)
                    if (petleSilnika && (m == 0 || PetMocno[k] > 0) && PetlaR2600($"r2600_{persp[w]}_{(int)PetObr[k]}_{gaz[m]}") is AudioStream s)
                        petla[i, w, k, m] = Gracz3DB(s, poz, Ustawienia.SzynaSamolot, w == 0 ? JednKabiny : 25);
    }

    static AudioStream? PetlaR2600(string nazwa)
    {
        string p = $"res://assets/audio/silniki/{nazwa}.ogg";
        if (!ResourceLoader.Exists(p)) return null;
        var s = GD.Load<AudioStream>(p);
        if (s is AudioStreamOggVorbis o) o.Loop = true;
        return s;
    }

    /// <summary>Pracujący silnik ze śmigłem: glos = głośność całości, kabina = słuchacz w środku.</summary>
    void PetleSilnika(int i, double obr, double mocHp, double glos, bool kabina, double dt)
    {
        double obc = Math.Clamp(mocHp / Mariner.Sim.Silnik.MocStartowaHp, 0, 1.1);
        double zZewn = kabina ? 0.5 * Przewiew : 1;   // otwarta szybka albo właz wpuszcza dźwięk z zewnątrz
        for (int k = 0; k < PetObr.Length; k++)
        {
            double waga = Waga(PetObr, k, obr);
            double mocno = PetMocno[k] > 0 ? Math.Clamp((obc - PetLekko[k]) / (PetMocno[k] - PetLekko[k]), 0, 1) : 0;
            double wys = Math.Clamp(obr / PetObr[k], 0.3, 1.5) * (i == 1 ? Drgania.RozstrojPrawego : 1);
            for (int w = 0; w < 2; w++)
                for (int m = 0; m < 2; m++)
                {
                    var p = petla[i, w, k, m];
                    if (p == null) continue;
                    double cel = (w == 0 ? GlosKabiny(glos) : glos) * waga * Math.Sqrt((w == 1 ? zZewn : 1 - zZewn) * (m == 1 ? mocno : 1 - mocno));
                    ref double g = ref glP[i, w, k, m];
                    g += (cel - g) * Math.Min(1, dt * 8);
                    if (g < 1e-4 && cel < 1e-4)
                    {
                        if (p.Playing) p.Stop();
                        continue;
                    }
                    p.PitchScale = (float)wys;
                    p.VolumeDb = Db(g);
                    if (!p.Playing) p.Play((float)(losKrok.NextDouble() * p.Stream.GetLength()));
                }
        }
    }
}
