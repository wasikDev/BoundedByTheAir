// Ostatnie martwe przełączniki (2026-12-20): wyłączniki D8–D10, gniazda PHONES, DZ AUDIO, pokrętła GO-9, falomierz LM-7, sektor radaru.
// dotnet run -c Release -- przelaczniki
using System;
using Mariner.Sim;

static class PrzelacznikiTest
{
    const double Dt = 1.0 / 120;
    public static int Bledy;

    static void S(string co, double v, double min, double max, string j = "")
    {
        bool ok = v >= min && v <= max;
        if (!ok) Bledy++;
        Console.WriteLine($"  [{(ok ? "OK" : "!!")}] {co}: {v:F3} {j} (oczekiwane {min}…{max})");
    }

    static void Krok(Samolot s, Systemy y, double sek)
    {
        for (int i = 0; i < sek * 120; i++) { y.Krok(Dt, s); s.Krok(Dt); }
    }

    public static void Uruchom(Geometria geo)
    {
        int I(string id) => Kabina.I(id);
        var s = new Samolot(geo, 50000);
        s.Wiatr.Turbulencja = 0; s.Wiatr.PredkoscKt = 0;
        var y = new Systemy { LosoweAwarie = false, MechanikAI = false };
        s.UstawNaWodzie(new W3(0, 0, 0), 70 * Jedn.Deg);
        y.PoUstawieniu(s, false);
        void U(string id, float v) => y.K.Ustaw(I(id), v);

        // 1. wyłączniki obwodów D8–D10 odcinają odbiorniki pulpitu
        U("CELOWNIK", 1); U("BEZP12_2", 1); U("WYCIER_L", 1); U("GNIAZDO", 1);
        S("D8 ON: celownik zasilany", y.K.Wl(I("CELOWNIK")) ? 1 : 0, 1, 1);
        U("FE_OBW_D8", 0); U("FE_OBW_D9", 0); U("FE_OBW_D10", 0);
        S("D8 OFF: celownik odcięty", y.K.Wl(I("CELOWNIK")) ? 1 : 0, 0, 0);
        S("D9 OFF: interkom odcięty", y.K.Wl(I("BEZP12_2")) ? 1 : 0, 0, 0);
        S("D10 OFF: wycieraczka odcięta", y.K.Wl(I("WYCIER_L")) ? 1 : 0, 0, 0);
        S("D10 OFF: gniazdo odcięte", y.K.Wl(I("GNIAZDO")) ? 1 : 0, 0, 0);
        U("FE_OBW_D8", 1); U("FE_OBW_D9", 1); U("FE_OBW_D10", 1);
        S("D8 znów ON: celownik wraca", y.K.Wl(I("CELOWNIK")) ? 1 : 0, 1, 1);
        S("D8–D10 nie są już martwe", Kabina.Def[I("FE_OBW_D8")].Nieaktywny ? 1 : 0, 0, 0);

        // 2. radio: wtyczka PHONES i DZ AUDIO
        U("FE_AKU", 1); U("FE_RADIO", 1);
        for (int i = 1; i <= 12; i++) if (Kabina.Jest($"FE_SZYNA_{i}")) U($"FE_SZYNA_{i}", 1);
        Krok(s, y, 3);
        S("szyna ma prąd", y.Napiecie, 18, 40, "V");
        U("RAX_MEDIUM_WL", 0); U("RAX_MEDIUM_TEL", 2); U("RAX_MEDIUM_GNIAZDO", 1);
        Krok(s, y, 1);
        S("RAX z wtyczką: szum w słuchawkach", y.RadioSzum, 0.1, 1);
        U("RAX_MEDIUM_GNIAZDO", 0);
        Krok(s, y, 1);
        S("RAX bez wtyczki: cisza", y.RadioSzum, 0, 0.001);
        U("RAX_MEDIUM_GNIAZDO", 1); U("RAX_MEDIUM_WL", 1);
        U("DZ_ZAS", 1); U("DZ_AUDIO", 1);
        Krok(s, y, 1);
        S("DZ AUDIO ON: szum DZ", y.RadioSzum, 0.05, 1);
        U("DZ_AUDIO", 0);
        Krok(s, y, 1);
        S("DZ AUDIO OFF: DZ nie gra", y.RadioSzum, 0, 0.001);
        U("DZ_ZAS", 0);

        // 2a. osprzęt przy fotelach pilotów (KabinaPiloci.cs): przycisk na wolancie nadaje tylko z wtyczką mikrofonu
        U("WOLANT_PRZYCISK_L", 1); Krok(s, y, 0.1);
        S("przycisk na wolancie: piloci mówią", y.IcsMowi & 1, 1, 1);
        U("WTYK_MIC_L", 0); Krok(s, y, 0.1);
        S("wtyczka mikrofonu wyjęta: cisza", y.IcsMowi & 1, 0, 0);
        U("WOLANT_PRZYCISK_P", 1); Krok(s, y, 0.1);
        S("drugi pilot ma własną wtyczkę", y.IcsMowi & 1, 1, 1);
        U("WOLANT_PRZYCISK_L", 0); U("WOLANT_PRZYCISK_P", 0); U("WTYK_MIC_L", 1);

        // 3. GO-9: pokrętła pomocnicze i falomierz LM-7
        U("GO9_ZAS", 1); U("GO9_WN", 1); U("GO9_KANAL", 1);
        Krok(s, y, 40);
        U("GO9_PA", (float)Systemy.Pa(1)); U("GO9_ANT", (float)Systemy.Ant(1, false, 0));
        U("RADIO_KLUCZ", 1);
        Krok(s, y, 1.5);
        double pelna = y.Go9PradAnteny;
        S("GO-9 kluczowany: prąd anteny", pelna, 0.5, 1);
        U("GO9_S3_GORA_1", 1);
        Krok(s, y, 1.5);
        S("sprzężenie poza 1: prąd −10 %", y.Go9PradAnteny / pelna, 0.88, 0.92);
        U("GO9_S3_GORA_1", 0); U("GO9_S3_DOL_SW", 1);
        Krok(s, y, 1.5);
        S("TEST (sztuczna antena): prąd anteny 0", y.Go9PradAnteny, 0, 0.01);
        U("GO9_S3_DOL_SW", 0);
        Krok(s, y, 1.5);
        int nr = y.RadioKomunikatNr;
        U("LM7_ZAS", 1); U("LM7_ZAKRES", 0); U("LM7_STROJ", (float)((4235.0 - 400) / 4600));
        Krok(s, y, 0.5);
        S("LM-7 w rezonansie: komunikat", y.RadioKomunikatNr - nr, 1, 1);
        S("LM-7: treść komunikatu", Array.IndexOf(Radio.Komunikaty, "LM-7: rezonans z kluczowanym nadajnikiem GO-9 — tarcza pokazuje jego częstotliwość") == y.RadioKomunikat ? 1 : 0, 1, 1);
        U("RADIO_KLUCZ", 0);

        // 4. radar: sektor i AFC
        S("sektor 0 = pełny obrót", Kabina.PolSektoraRadaru(0) / Jedn.Deg, 179.9, 180.1, "°");
        S("sektor max ≈ ±27°", Kabina.PolSektoraRadaru(1) / Jedn.Deg, 26, 28, "°");
        S("AFC szerzej niż ręcznie", Kabina.SzerokoscStrojeniaRadaru(true) / Kabina.SzerokoscStrojeniaRadaru(false), 1.5, 1.8);
    }
}
