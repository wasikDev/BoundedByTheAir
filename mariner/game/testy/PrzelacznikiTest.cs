// Ostatnie martwe przełączniki (2026-12-20): wyłączniki U10, L8, L11, gniazda PHONES, DZ AUDIO, pokrętła GO-9, falomierz LM-7, sektor radaru.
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

        // 1. wyłączniki obwodów U10, L8, L11 odcinają odbiorniki pulpitu
        U("BOM_GLOWNY", 1); U("WYCIER_L", 1); U("GNIAZDO_L", 1); Krok(s, y, 0.1);
        S("D8 ON: celownik i P.D.I. zasilone z tablicy bomb", y.CelownikZasilony && y.PdiZasilony ? 1 : 0, 1, 1);
        S("D9 ON: interkom działa", y.InterkomZasilony ? 1 : 0, 1, 1);
        U("FE_OBW_U10", 0); U("FE_OBW_L8", 0); U("FE_OBW_L11", 0); Krok(s, y, 0.1);
        S("D8 OFF: celownik odcięty", y.CelownikZasilony ? 1 : 0, 0, 0);
        S("D9 OFF: interkom odcięty", y.InterkomZasilony ? 1 : 0, 0, 0);
        S("D10 OFF: wycieraczka odcięta", y.K.Wl(I("WYCIER_L")) ? 1 : 0, 0, 0);
        S("D10 OFF: gniazdo odcięte", y.K.Wl(I("GNIAZDO_L")) ? 1 : 0, 0, 0);
        S("D10 OFF: grzanie Pitota odcięte", y.K.Wl(I("BEZP_PITOT_L")) ? 1 : 0, 0, 0);
        U("FE_OBW_U10", 1); U("FE_OBW_L8", 1); U("FE_OBW_L11", 1); Krok(s, y, 0.1);
        S("D8 znów ON: celownik wraca", y.CelownikZasilony ? 1 : 0, 1, 1);
        S("U10, L8, L11 nie są już martwe", Kabina.Def[I("FE_OBW_U10")].Nieaktywny ? 1 : 0, 0, 0);

        // 1a. pulpit PBM-3D: światła za swoimi wyłącznikami, lampki paliwa, interkom, ATA
        U("SWIATLA_7", 0); S("RUN. LIGHTS BRIGHT", Kabina.Swiatlo(y.K, 7), 1, 1);
        U("SWIATLA_7", 2); S("RUN. LIGHTS DIM", Kabina.Swiatlo(y.K, 7), 0.05, 0.6);
        U("BEZP_SWIATLA", 0); S("EXT. LIGHTS OFF gasi pozycyjne", Kabina.Swiatlo(y.K, 7), 0, 0); U("BEZP_SWIATLA", 1);
        U("SWIATLA_1", 2); S("reflektor lądowania DOWN", Kabina.Swiatlo(y.K, 1), 1, 1);
        U("BEZP_REFL", 0); S("LAND. LIGHTS OFF gasi reflektor", Kabina.Swiatlo(y.K, 1), 0, 0); U("BEZP_REFL", 1); U("SWIATLA_1", 1); U("SWIATLA_7", 1);
        U("SWIATLA_3", 0); U("SWIATLA_4", 2); S("sekcja błyska przy FLASH", Kabina.Swiatlo(y.K, 3), -1, -1);
        U("SWIATLA_4", 1); S("środkowy OFF gasi sekcję", Kabina.Swiatlo(y.K, 3), 0, 0); U("SWIATLA_4", 0); U("SWIATLA_3", 1);
        double pal = y.ZbiornikGal[0]; y.ZbiornikGal[0] = 5; s.MasaPaliwaKg = y.SumaPaliwaKg; Krok(s, y, 0.1);
        S("lampka lewego zbiornika skrzydła", y.LampkiPaliwa[0] && !y.LampkiPaliwa[2] ? 1 : 0, 1, 1); y.ZbiornikGal[0] = pal; s.MasaPaliwaKg = y.SumaPaliwaKg;
        U("TEST_PALIWA", 1); Krok(s, y, 0.1); S("TEST zapala wszystkie osiem", Array.TrueForAll(y.LampkiPaliwa, l => l) ? 1 : 0, 1, 1); U("TEST_PALIWA", 0);
        U("WOLANT_PRZYCISK_L", 1); U("ICS_SUWAK", 0); Krok(s, y, 0.1); S("suwak 1: pilot na radiostacji, nie na interkomie", y.IcsMowi & 1, 0, 0);
        U("ICS_SUWAK", 2); Krok(s, y, 0.1); S("suwak 3: pilot na interkomie", y.IcsMowi & 1, 1, 1); U("WOLANT_PRZYCISK_L", 0);
        int woln = y.IcsNr; U("ICS_PRZYCISK", 1); Krok(s, y, 0.1); S("RADIOMAN RECALL wzywa", y.IcsNr - woln, 1, 1); U("ICS_PRZYCISK", 0);
        bool Ata() { y.Meldunki.Clear(); U("ATA_KANAL", 1); Krok(s, y, 1); return y.Meldunki.Exists(m => m.StartsWith("ATA 2")); }
        U("ATA_EMISJA", 1); Krok(s, y, 241); S("ATA na CW: głosu nie słychać", Ata() ? 1 : 0, 0, 0);
        U("ATA_EMISJA", 2); U("ICS_SUWAK", 3); S("ATA przy suwaku 4: cisza", Ata() ? 1 : 0, 0, 0);
        U("ICS_SUWAK", 2); S("ATA na VOICE, suwak 3: patrol mówi", Ata() ? 1 : 0, 1, 1); U("ATA_KANAL", 0);

        // 2. radio: wtyczka PHONES i DZ AUDIO
        U("FE_AKU", 1); U("FE_RADIO", 1);
        foreach (var (id, _) in Kabina.SzynaGlowna) U(id, 1);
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

        // tablica elektryczna mechanika (rys. 15 PBM-3D): automat dolewania, TRANSFER PUMP STARTER, akumulatory, chłodnica bez prądu
        {
            var s3 = new Samolot(geo, 50000); s3.Wiatr.Turbulencja = 0; s3.Wiatr.PredkoscKt = 0; var y3 = new Systemy { LosoweAwarie = false, MechanikAI = false };
            s3.UstawWPowietrzu(new W3(0, 3000 * Jedn.Ft, 0), 70 * Jedn.Deg, 140); y3.PoUstawieniu(s3, true); void V(string id, float v) => y3.K.Ustaw(I(id), v);
            y3.ZbiornikGal[0] = 200; s3.MasaPaliwaKg = y3.SumaPaliwaKg; Krok(s3, y3, 1);
            V("FE_ZBIORNIK_L", 1); y3.ZbiornikGal[0] = 160; s3.MasaPaliwaKg = y3.SumaPaliwaKg; Krok(s3, y3, 1);
            V("FE_ZBIORNIK_L", 2); Krok(s3, y3, 1);
            S("175 gal minęło przy OFF: automat nie rusza", y3.PompaPrzetlPracuje[0] ? 1 : 0, 0, 0);
            V("FE_PRZETL_START", 2); Krok(s3, y3, 0.2); V("FE_PRZETL_START", 1); Krok(s3, y3, 1);
            S("STARTER w prawo: lewa dalej stoi", y3.PompaPrzetlPracuje[0] ? 1 : 0, 0, 0);
            V("FE_PRZETL_START", 0); Krok(s3, y3, 0.2); V("FE_PRZETL_START", 1); Krok(s3, y3, 1);
            S("STARTER w lewo: pompa dolewa do lewego", y3.PompaPrzetlPracuje[0] ? 1 : 0, 1, 1);
            V("FE_OBW_L3", 0); Krok(s3, y3, 0.2); S("obwód FUEL TRANSFER OFF: pompa stoi", y3.PompaPrzetlPracuje[0] ? 1 : 0, 0, 0); V("FE_OBW_L3", 1);
            y3.Wywolaj(Awaria.PompaPaliwaL, s3); Krok(s3, y3, 1.5); S("bez pompy silnikowej ciśnienie paliwa spada", y3.CisnPaliwa[0], 0, 5, "psi");
            V("FE_PAL_SIL_L", 2); Krok(s3, y3, 1.5); S("HULL TANK: karmi pompa przetłaczająca", y3.CisnPaliwa[0], 16, 19, "psi");
            V("FE_VOLT", 2); S("woltomierz na OFF", y3.Woltomierz, 0, 0); V("FE_VOLT", 5); S("woltomierz MAIN BUS", y3.Woltomierz, 24, 30, "V");
            foreach (var id in new[] { "FE_GEN_L", "FE_GEN_P", "FE_SZ_BATERIA" }) V(id, 0); Krok(s3, y3, 4);
            S("bez prądnic i POWER BATTERY szyna martwa", y3.Napiecie, 0, 1, "V");
        }

        // 4. radar: sektor i AFC
        S("sektor 0 = pełny obrót", Kabina.PolSektoraRadaru(0) / Jedn.Deg, 179.9, 180.1, "°");
        S("sektor max ≈ ±27°", Kabina.PolSektoraRadaru(1) / Jedn.Deg, 26, 28, "°");
        S("AFC szerzej niż ręcznie", Kabina.SzerokoscStrojeniaRadaru(true) / Kabina.SzerokoscStrojeniaRadaru(false), 1.5, 1.8);
    }
}
