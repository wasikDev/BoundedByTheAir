// Ikony alarmów w prawym górnym rogu, pod wierszem misji: papierowe zawieszki z rysunkiem tuszem i obrączką kredką
// (czerwona = alarm, żółta = uwaga, niebieska = informacja). Duże z podpisem = sprawy mojego stanowiska i całej załogi,
// małe bez podpisu = u innych. Nowa zawieszka chwilę się kołysze, obrączka alarmu wolno pulsuje; nic nie miga.
// Rysunki: assets/hud, z tools/hud/ikony.js. Stany: Sim/Alarmy.cs.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class IkonyAlarmow : Control
{
    public Alarmy? Stan;
    public string Stanowisko = "";
    const float Szer = 92, Wys = 106, Odstep = 12, Mala = 0.58f;
    static readonly Vector2 Dziurka = new(46, 12);
    static readonly Color Tusz = new(0.17f, 0.13f, 0.08f);
    readonly Dictionary<string, Texture2D> grafiki = new();
    Font druk = null!;
    double czas;

    /// <summary>Miganie kontrolek w kabinie, 0…1: czerwone stale, żółte przez pierwsze 5 s, potem świecą równo.</summary>
    public static float Miganie(PoziomAlarmu p, double trwa, double czas) =>
        p == PoziomAlarmu.Alarm || p == PoziomAlarmu.Uwaga && trwa < 5 ? (czas % 0.8 < 0.5 ? 1f : 0.3f) : 1f;

    static string Rysunek(Alarm a) => a switch
    {
        Alarm.PozarL or Alarm.PozarP => "pozar_silnika", Alarm.PozarKadluba => "pozar", Alarm.Woda => "woda", Alarm.Zaloga => "zaloga",
        Alarm.GlowiceL or Alarm.GlowiceP => "glowice", Alarm.OlejCisnL or Alarm.OlejCisnP => "olej_cisn", Alarm.OlejTempL or Alarm.OlejTempP => "olej_temp",
        Alarm.PaliwoCisnL or Alarm.PaliwoCisnP => "paliwo_cisn", Alarm.LadowanieL or Alarm.LadowanieP => "ladowanie", Alarm.ObrotyL or Alarm.ObrotyP => "obroty",
        Alarm.PaliwoMalo => "paliwo_malo", Alarm.PompaL or Alarm.PompaP => "pompa", Alarm.Prad => "prad", Alarm.PradnicaL or Alarm.PradnicaP => "pradnica",
        Alarm.Oblodzenie => "lod", Alarm.Predkosc => "predkosc", Alarm.Podcisnienie => "podcisnienie", Alarm.KmZaciety => "km_zaciecie",
        Alarm.KmPusty => "km_pusty", Alarm.RadioOdbior => "radio", _ => "radar",
    };

    /// <summary>Krój maszyny do pisania (Courier Prime, licencja OFL obok pliku); polskie znaki są w osobnym pliku „latin-ext”.</summary>
    public static Font Maszyna(bool gruby)
    {
        int w = gruby ? 700 : 400;
        return new FontVariation { BaseFont = GD.Load<Font>($"res://assets/hud/courier-prime-latin-{w}-normal.woff2"),
            Fallbacks = new() { GD.Load<Font>($"res://assets/hud/courier-prime-latin-ext-{w}-normal.woff2") } };
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        druk = Maszyna(true);
        void Wczytaj(string n)
        {
            if (grafiki.ContainsKey(n)) return;
            var o = GD.Load<Texture2D>($"res://assets/hud/{n}.png").GetImage();
            o.GenerateMipmaps();   // rysowane 2–4 razy mniejsze niż plik
            grafiki[n] = ImageTexture.CreateFromImage(o);
        }
        foreach (var n in new[] { "zawieszka", "krag_czerwony", "krag_zolty", "krag_niebieski" }) Wczytaj(n);
        foreach (var a in Enum.GetValues<Alarm>()) Wczytaj(Rysunek(a));
    }

    public override void _Process(double delta) { czas += delta; if (Visible) QueueRedraw(); }

    public override void _Draw()
    {
        if (Stan == null) return;
        var moje = new List<Alarm>(); var inne = new List<Alarm>();
        for (int p = (int)PoziomAlarmu.Alarm; p >= (int)PoziomAlarmu.Info; p--)
            for (int i = 0; i < Alarmy.Ile; i++)
                if (Stan[(Alarm)i] == (PoziomAlarmu)p) (Alarmy.Moj((Alarm)i, Stanowisko) ? moje : inne).Add((Alarm)i);
        float y = Rzad(moje, 0, 1);
        Rzad(inne, y, Mala);
        DrawSetTransform(Vector2.Zero);
    }

    /// <summary>Zawieszki od prawej do lewej, z zawijaniem; zwraca wysokość pod nimi.</summary>
    float Rzad(List<Alarm> lista, float y, float skala)
    {
        float krok = Szer * skala + Odstep;
        int wRzedzie = Math.Max(1, (int)((Size.X + Odstep) / krok));
        for (int k = 0; k < lista.Count; k++)
            Zawieszka(lista[k], new Vector2(Size.X - (k % wRzedzie + 1) * krok + Odstep, y + k / wRzedzie * (Wys * skala + Odstep)), skala);
        return y + (lista.Count + wRzedzie - 1) / wRzedzie * (Wys * skala + Odstep);
    }

    void Zawieszka(Alarm a, Vector2 r, float skala)
    {
        var poziom = Stan![a];
        double trwa = Stan.Trwa(a);
        bool duza = skala == 1;
        float kat = Mathf.DegToRad((int)a % 3 - 1) + 0.12f * (float)(Math.Exp(-1.6 * trwa) * Math.Cos(7 * trwa));
        DrawSetTransform(r + Dziurka * skala - (Dziurka * skala).Rotated(kat), kat, Vector2.One * skala);
        DrawTextureRect(grafiki["zawieszka"], new Rect2(-8, -8, 108, 122), false);
        float pow = duza ? 1 : 1.18f;   // mała nie ma podpisu, więc rysunek zajmuje jego miejsce
        var srodek = new Vector2(46, duza ? 51 : 60);
        void Srodkiem(string n, Vector2 roz, Color k) => DrawTextureRect(grafiki[n], new Rect2(srodek - roz * pow / 2, roz * pow), false, k);
        Srodkiem(Rysunek(a), new Vector2(42, 42), Colors.White);
        float moc = poziom == PoziomAlarmu.Alarm && duza ? 0.72f + 0.28f * (float)Math.Cos(czas * 4) : 0.9f;
        Srodkiem(poziom switch { PoziomAlarmu.Alarm => "krag_czerwony", PoziomAlarmu.Uwaga => "krag_zolty", _ => "krag_niebieski" }, new Vector2(74, 68), new Color(1, 1, 1, moc));
        string napis = Alarmy.Podpis(a);
        if (napis.EndsWith(" L") || napis.EndsWith(" P"))
        {
            DrawString(druk, new Vector2(77, duza ? 84 : 98), napis[^1..], HorizontalAlignment.Left, -1, duza ? 15 : 22, Tusz);
            napis = napis[..^2];
        }
        if (duza) DrawString(druk, new Vector2(0, 98), napis, HorizontalAlignment.Center, Szer, 11, Tusz);
    }
}
