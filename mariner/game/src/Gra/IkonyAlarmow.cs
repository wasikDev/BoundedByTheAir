// Ikony alarmów w prawym górnym rogu, pod wierszem misji: duże z podpisem = sprawy mojego stanowiska i całej załogi,
// małe bez podpisu = u innych. Rysowane kreską w kodzie (bez plików graficznych). Stany: Sim/Alarmy.cs.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class IkonyAlarmow : Control
{
    public Alarmy? Stan;
    public string Stanowisko = "";
    public Font Czcionka = null!;
    const float Duza = 46, Mala = 28, Odstep = 8, KolumnaDuzej = 78;
    double czas;

    public static Color Kolor(PoziomAlarmu p) => p switch
    {
        PoziomAlarmu.Alarm => new Color(1f, 0.30f, 0.22f), PoziomAlarmu.Uwaga => new Color(1f, 0.74f, 0.22f), _ => new Color(0.55f, 0.85f, 1f),
    };

    /// <summary>Jasność 0…1: czerwone migają stale, żółte przez pierwsze 5 s, potem świecą równo.</summary>
    public static float Miganie(PoziomAlarmu p, double trwa, double czas) =>
        p == PoziomAlarmu.Alarm || p == PoziomAlarmu.Uwaga && trwa < 5 ? (czas % 0.8 < 0.5 ? 1f : 0.3f) : 1f;

    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Process(double delta) { czas += delta; if (Visible) QueueRedraw(); }

    public override void _Draw()
    {
        if (Stan == null) return;
        var moje = new List<Alarm>(); var inne = new List<Alarm>();
        for (int p = (int)PoziomAlarmu.Alarm; p >= (int)PoziomAlarmu.Info; p--)
            for (int i = 0; i < Alarmy.Ile; i++)
                if (Stan[(Alarm)i] == (PoziomAlarmu)p) (Alarmy.Moj((Alarm)i, Stanowisko) ? moje : inne).Add((Alarm)i);
        float x = Size.X, y = 0;
        int wRzedzie = Math.Max(1, (int)(Size.X / KolumnaDuzej));
        for (int k = 0; k < moje.Count; k++)
        {
            if (k > 0 && k % wRzedzie == 0) { x = Size.X; y += Duza + 26; }
            x -= KolumnaDuzej;
            var a = moje[k];
            var kol = Kolor(Stan[a]);
            Ikona(a, new Rect2(x + (KolumnaDuzej - Duza) / 2, y, Duza, Duza), kol, Miganie(Stan[a], Stan.Trwa(a), czas));
            var pod = new Vector2(x - 6, y + Duza + 14);
            string napis = Alarmy.Podpis(a);
            if (napis.EndsWith(" L") || napis.EndsWith(" P")) napis = napis[..^2];   // strona jest na ikonie
            DrawStringOutline(Czcionka, pod, napis, HorizontalAlignment.Center, KolumnaDuzej + 12, 12, 4, new Color(0, 0, 0, 0.8f));
            DrawString(Czcionka, pod, napis, HorizontalAlignment.Center, KolumnaDuzej + 12, 12, kol);
        }
        if (moje.Count > 0) y += Duza + 26;
        x = Size.X - (KolumnaDuzej - Duza) / 2;
        foreach (var a in inne)
        {
            x -= Mala;
            Ikona(a, new Rect2(x, y, Mala, Mala), Kolor(Stan[a]) with { A = 0.75f }, 1);   // cudze nie migają
            x -= Odstep;
        }
    }

    void Ikona(Alarm a, Rect2 r, Color kol, float jas)
    {
        float s = r.Size.X / 46f;
        DrawRect(r, new Color(0.05f, 0.06f, 0.05f, 0.72f));
        var k = kol with { A = kol.A * jas };
        DrawRect(r, k, false, 2 * s);
        Vector2 P(float x, float y) => r.Position + new Vector2(x, y) * s;
        void L(float g, params float[] p) { var v = new Vector2[p.Length / 2]; for (int i = 0; i < v.Length; i++) v[i] = P(p[2 * i], p[2 * i + 1]); DrawPolyline(v, k, g * s, true); }
        void W(params float[] p) { var v = new Vector2[p.Length / 2]; for (int i = 0; i < v.Length; i++) v[i] = P(p[2 * i], p[2 * i + 1]); DrawColoredPolygon(v, k); }
        void O(float x, float y, float pr, float g = 0) { if (g == 0) DrawCircle(P(x, y), pr * s, k); else DrawArc(P(x, y), pr * s, 0, Mathf.Tau, 24, k, g * s, true); }
        void Kropla(float x, float y, float w) { O(x, y, w); W(x - w * 0.92f, y - w * 0.4f, x, y - w * 2.5f, x + w * 0.92f, y - w * 0.4f); }
        void Termometr(float x) { L(3, x - 4, 27, x - 4, 9, x, 6, x + 4, 9, x + 4, 27); O(x, 32, 7); L(3, x, 30, x, 15); }
        void Zegar(float kat)
        {
            DrawArc(P(23, 25), 15 * s, Mathf.DegToRad(150), Mathf.DegToRad(390), 24, k, 3 * s, true);
            var d = Vector2.Right.Rotated(Mathf.DegToRad(kat)) * 13; L(3, 23, 25, 23 + d.X, 25 + d.Y); O(23, 25, 3);
        }
        void Plomien(float x) => W(x, 6, x + 6, 15, x + 9, 12, x + 12, 24, x + 10, 34, x + 4, 40, x - 4, 40, x - 10, 34, x - 12, 25, x - 7, 17, x - 4, 20);

        switch (a)
        {
            case Alarm.PozarL: case Alarm.PozarP: case Alarm.PozarKadluba: Plomien(23); break;
            case Alarm.Woda: for (int i = 0; i < 3; i++) L(3, 7, 15 + 9 * i, 12, 11 + 9 * i, 18, 15 + 9 * i, 23, 11 + 9 * i, 29, 15 + 9 * i, 34, 11 + 9 * i, 39, 15 + 9 * i); break;
            case Alarm.Zaloga: W(18, 8, 28, 8, 28, 18, 38, 18, 38, 28, 28, 28, 28, 38, 18, 38, 18, 28, 8, 28, 8, 18, 18, 18); break;
            case Alarm.GlowiceL: case Alarm.GlowiceP: Termometr(18); L(2.5f, 28, 11, 38, 11); L(2.5f, 28, 17, 35, 17); L(2.5f, 28, 23, 38, 23); break;
            case Alarm.OlejTempL: case Alarm.OlejTempP: Termometr(14); Kropla(31, 28, 6.5f); break;
            case Alarm.OlejCisnL: case Alarm.OlejCisnP:   // oliwiarka
                W(8, 22, 28, 22, 28, 34, 8, 34); L(3, 27, 24, 39, 14); L(3, 14, 22, 14, 17, 22, 17, 22, 22); Kropla(39, 25, 3); break;
            case Alarm.PaliwoCisnL: case Alarm.PaliwoCisnP: case Alarm.PaliwoMalo:   // dystrybutor; „mało” ma pusty zbiornik
                if (a == Alarm.PaliwoMalo) L(3, 11, 38, 11, 9, 26, 9, 26, 38, 11, 38); else W(10, 9, 26, 9, 26, 38, 10, 38);
                L(3, 7, 38, 30, 38); L(2.5f, 27, 14, 35, 18, 35, 32, 30, 32, 30, 24, 26, 24); break;
            case Alarm.PompaL: case Alarm.PompaP: O(23, 22, 13, 3); W(17, 15, 31, 22, 17, 29); break;
            case Alarm.LadowanieL: case Alarm.LadowanieP: Zegar(20); break;
            case Alarm.ObrotyL: case Alarm.ObrotyP:   // śmigło
                O(23, 23, 4); for (int i = 0; i < 3; i++) { var d = Vector2.Up.Rotated(Mathf.Tau * i / 3); var n = d.Orthogonal() * 3.6f; var c = new Vector2(23, 23);
                    var (q1, q2, q3) = (c + d * 3, c + d * 11 + n, c + d * 17); var q4 = c + d * 11 - n; W(q1.X, q1.Y, q2.X, q2.Y, q3.X, q3.Y, q4.X, q4.Y); } break;
            case Alarm.Prad: W(26, 6, 12, 25, 21, 25, 18, 40, 34, 19, 25, 19); break;
            case Alarm.PradnicaL: case Alarm.PradnicaP: O(23, 22, 14, 3); W(25, 11, 16, 23, 22, 23, 20, 33, 30, 20, 24, 20); break;
            case Alarm.Oblodzenie: for (int i = 0; i < 3; i++) { var d = Vector2.Up.Rotated(Mathf.Pi * i / 3) * 16; L(2.5f, 23 - d.X, 23 - d.Y, 23 + d.X, 23 + d.Y);
                    foreach (int z in new[] { -1, 1 }) { var c = new Vector2(23, 23) + d * 0.6f * z; foreach (float g in new[] { -0.7f, 0.7f }) { var e = c + (d * 0.35f * z).Rotated(g); L(2, c.X, c.Y, e.X, e.Y); } } } break;
            case Alarm.Predkosc: Zegar(-10); L(3, 23, 34, 23, 37); L(2.5f, 6, 10, 12, 10); L(2.5f, 34, 10, 40, 10); break;
            case Alarm.Podcisnienie: O(23, 23, 14, 3); L(3, 9, 27, 37, 19); O(23, 23, 2.5f); break;   // horyzont bez żyra
            case Alarm.KmZaciety: case Alarm.KmPusty:   // nabój
                if (a == Alarm.KmPusty) L(3, 17, 39, 17, 18, 20, 9, 23, 6, 26, 9, 29, 18, 29, 39, 17, 39); else { W(17, 39, 17, 18, 20, 9, 23, 6, 26, 9, 29, 18, 29, 39); L(4, 8, 36, 38, 12); } break;
            case Alarm.RadioOdbior: L(3, 23, 40, 23, 20); O(23, 18, 3.5f); foreach (float pr in new[] { 9f, 15f }) foreach (float kt in new[] { -45f, 135f }) DrawArc(P(23, 18), pr * s, Mathf.DegToRad(kt), Mathf.DegToRad(kt + 90), 12, k, 2.5f * s, true); break;
            case Alarm.RadarSlaby: O(23, 23, 15, 2.5f); L(2.5f, 23, 23, 33, 12); O(16, 18, 2.5f); break;
        }
        string pod = Alarmy.Podpis(a);
        if (pod.EndsWith(" L") || pod.EndsWith(" P"))   // strona także na małej ikonie bez podpisu
        {
            int roz = Math.Max(10, (int)(14 * s));
            var p = P(33, 43);
            DrawStringOutline(Czcionka, p, pod[^1..], HorizontalAlignment.Left, -1, roz, 5, new Color(0, 0, 0, 0.9f));
            DrawString(Czcionka, p, pod[^1..], HorizontalAlignment.Left, -1, roz, Colors.White);
        }
    }
}
