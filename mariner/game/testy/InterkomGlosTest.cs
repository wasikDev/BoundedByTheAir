// Rozmowa głosowa przez interkom (Sim/InterkomGlos.cs): kodek µ-law, decymacja, zasady nadawania i słyszalności.
// dotnet run -c Release -- interkom_glos
using System;
using System.Collections.Generic;
using Mariner.Sim;

static class InterkomGlosTest
{
    public static int Bledy;
    static void Spr(string co, bool ok) { if (!ok) Bledy++; Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}"); }

    public static void Uruchom(Geometria geo)
    {
        // kodek: błąd względny µ-law ≤ ~4 % amplitudy (8 bit), cisza zostaje ciszą, znak zachowany
        double maxBlad = 0; bool znak = true;
        for (float x = -0.99f; x <= 0.99f; x += 0.01f)
        {
            float d = InterkomGlos.DekodujMu(InterkomGlos.KodujMu(x));
            maxBlad = Math.Max(maxBlad, Math.Abs(d - x) / Math.Max(0.03, Math.Abs(x)));
            if (Math.Abs(x) > 0.02f && Math.Sign(d) != Math.Sign(x)) znak = false;
        }
        Spr($"µ-law: największy błąd względny {maxBlad:P1} (≤ 6 %)", maxBlad < 0.06);
        Spr("µ-law: znak zachowany", znak);
        Spr("µ-law: cisza", Math.Abs(InterkomGlos.DekodujMu(InterkomGlos.KodujMu(0))) < 0.001f);

        // decymacja 48 kHz → 8 kHz: sinus 440 Hz zachowuje amplitudę, 20 ms = 160 próbek
        foreach (double f in new[] { 44100.0, 48000.0 })
        {
            var d = new InterkomGlos.Decymator(f); var wy = new List<float>();
            for (int i = 0; i < (int)(f * 0.5); i++) d.Dodaj((float)(0.5 * Math.Sin(2 * Math.PI * 440 * i / f)), wy);
            float szczyt = 0; for (int i = 50; i < wy.Count; i++) szczyt = Math.Max(szczyt, Math.Abs(wy[i]));
            Spr($"decymacja {f / 1000:F1} kHz: {wy.Count} próbek z 0,5 s (3990…4010), szczyt {szczyt:F2} (0,45…0,5)", wy.Count is >= 3990 and <= 4010 && szczyt is > 0.45f and < 0.51f);
        }

        // zasady: zasilony interkom, wtyczki pilotów
        var s = new Samolot(geo, 50000);
        var y = new Systemy { LosoweAwarie = false, MechanikAI = false };
        s.UstawNaWodzie(new W3(0, 0, 0), 70 * Jedn.Deg);
        y.PoUstawieniu(s, false);
        var k = y.K;
        void U(string id, float v) => k.Ustaw(Kabina.I(id), v);
        U("FE_OBW_D9", 0);
        Spr("bez bezpiecznika: nie nadaje i nie słyszy", InterkomGlos.BrakNadawania(k, "radio", 24) != "" && InterkomGlos.Slyszalnosc(k, "radio", 24) == 0);
        U("FE_OBW_D9", 1);
        Spr("bez napięcia: nie nadaje", InterkomGlos.BrakNadawania(k, "radio", 0) != "");
        Spr("radio z prądem: nadaje, słyszy 0,8", InterkomGlos.BrakNadawania(k, "radio", 24) == "" && Math.Abs(InterkomGlos.Slyszalnosc(k, "radio", 24) - 0.8f) < 0.01f);
        Spr("niesiedzący: nie nadaje", InterkomGlos.BrakNadawania(k, "", 24) != "");
        U("WTYK_MIC_L", 0); U("WTYK_TEL_L", 0);
        Spr("pilot z wyjętym mikrofonem: nie nadaje", InterkomGlos.BrakNadawania(k, "pilot", 24) != "");
        Spr("pilot z wyjętymi słuchawkami: nic nie słyszy", InterkomGlos.Slyszalnosc(k, "pilot", 24) == 0);
        U("WTYK_MIC_L", 1); U("WTYK_TEL_L", 1);
        Spr("pilot z wtyczkami: nadaje", InterkomGlos.BrakNadawania(k, "pilot", 24) == "");
        U("WOLANT_PRZYCISK_L", 1);
        Spr("przycisk na wolancie nadaje", InterkomGlos.PrzyciskFizyczny(k, "pilot"));
        U("WTYK_MIC_L", 0);
        Spr("przycisk na wolancie bez mikrofonu nie nadaje", !InterkomGlos.PrzyciskFizyczny(k, "pilot"));
    }
}
