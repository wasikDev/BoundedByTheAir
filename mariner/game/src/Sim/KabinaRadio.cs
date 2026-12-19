// Stanowisko radiooperatora — elementy klikalne. Źródło: AN 01-35ED-1, rozdz. V par. 6 (RAX, GO-9, DZ, LM-7, RL-24).
// Model: STATION_RADIO.glb (GPT RADIOOPERATOR v11 po porządkach v10); węzły PIV_RAX_*, PIV_GO9_*, PIV_DZ_*, PIV_LM7_*.
// RAX: funkcje jak na tabliczkach modelu i w opisie RAX-1 (AN 01-35ED-1 s. 78: odbiorniki CG-46115/6/7 z detektorem AVC
// i generatorem dudnień; s. 74: wyłącznik odbiornika i przełącznik „TEL B”): MCW–OFF–CW, AVC–MAN, ANT. TRIM, TEL A–OFF–TEL B.
// Napęd ramy DZ to osobny wał z tarczą pod sufitem (s. 74: „extension drive … calibrated loop indicator”), nie gałka LM-7.
// Zakresy częstotliwości i kanały nadajnika to założenia gry (opis: docs/STANOWISKO_RADIA.md).
using System;

namespace Mariner.Sim;

public static partial class Kabina
{
    /// <summary>Stan kabiny, z którego opisy biorą położenie innych przełączników (np. zakres do opisu strojenia).</summary>
    public static StanKabiny? DoOpisu;
    static int ZakresDoOpisu(string id) => DoOpisu == null ? 0 : DoOpisu.Poz(I(id));

    static void DodajRadio()
    {
        int od = Def.Count;
        foreach (var (r, n) in new[] { ("LOW", "200–1500 kHz"), ("MEDIUM", "1,5–9 MHz"), ("HIGH", "7–27 MHz") })
        {
            int k = Array.IndexOf(Radio.Odbiorniki, r);
            P($"RAX_{r}_WL", $"Odbiornik RAX {n} — wyłącznik i rodzaj odbioru", 1, "MCW (ton, fonia)", "OFF", "CW (generator dudnień)");
            P($"RAX_{r}_TEL", $"Odbiornik RAX {n} — wyjście", 2, "TEL A", "OFF", "TEL B (słuchawki radiooperatora)");
            P($"RAX_{r}_ARW", $"Odbiornik RAX {n} — automatyczna regulacja wzmocnienia", 0, "AVC (wyrównana głośność)", "MAN (głośność wg siły sygnału)");
            var zak = new string[Radio.LiczbaZakresow(k)];
            for (int z = 0; z < zak.Length; z++) zak[z] = Radio.OpisZakresu(k, z);
            P($"RAX_{r}_ZAKRES", $"Odbiornik RAX {n} — zakres (BAND CHANGE)", 0, zak);
            int kk = k; string rr = r;
            C($"RAX_{r}_STROJ", $"Odbiornik RAX {n} — strojenie", 0, 1, 0.5f, v => $"{Radio.Czestotliwosc(kk, ZakresDoOpisu($"RAX_{rr}_ZAKRES"), v):F0} kHz");
            C($"RAX_{r}_TRYM", $"Odbiornik RAX {n} — dostrojenie anteny (ANT. TRIM: kręć na najgłośniej)", 0, 1, 0.5f, Proc);
            P($"RAX_{r}_GNIAZDO", $"Odbiornik RAX {n} — gniazdo PHONES", 1, "wtyczka wyjęta", "wtyczka w gnieździe");
        }
        // radionamiernik DZ z ramą (pętlą) na dachu
        P("DZ_ZAS", "Radionamiernik DZ — POWER", 0, "OFF", "ON");
        P("DZ_TRYB", "Radionamiernik DZ — SELECTOR", 0, "ANT (odbiór)", "LOOP (namiar ramą)");
        P("DZ_ZAKRES", "Radionamiernik DZ — zakres", 0, "200–400 kHz", "400–800 kHz", "800–1600 kHz");
        C("DZ_STROJ", "Radionamiernik DZ — strojenie", 0, 1, 0.5f, v => $"{Radio.CzestDz(ZakresDoOpisu("DZ_ZAKRES"), v):F0} kHz");
        C("DZ_GLOS", "Radionamiernik DZ — głośność", 0, 1, 0.6f, Proc);
        P("DZ_BFO", "Radionamiernik DZ — CW (generator dudnień)", 0, "OFF", "ON");
        P("DZ_AUDIO", "Radionamiernik DZ — AUDIO", 0, "OFF", "ON");
        M("DZ_SENS", "Radionamiernik DZ — UNILATERAL (antena pomocnicza rozstrzyga 180°)");
        C("DZ_RAMA", "Napęd ramy radionamiernika (LOOP DRIVE, wał pod sufitem)", 0, 359.9f, 0, v => $"rama {v:000}° od dziobu");
        // nadajnik GO-9 (MCW / CW)
        P("GO9_ZAS", "Nadajnik GO-9 — zasilanie (żarzenie)", 0, "OFF", "ON");
        P("GO9_KANAL", "Nadajnik GO-9 — kanał", 1, Radio.OpisKanalu(0), Radio.OpisKanalu(1), Radio.OpisKanalu(2), Radio.OpisKanalu(3));
        C("GO9_PA", "Nadajnik GO-9 — strojenie stopnia mocy (szukaj spadku prądu anody)", 0, 1, 0.2f, v => "skala " + (v * 100).ToString("F0"));
        C("GO9_ANT", "Nadajnik GO-9 — strojenie anteny (szukaj największego prądu anteny)", 0, 1, 0.2f, v => "skala " + (v * 100).ToString("F0"));
        P("GO9_EMISJA", "Nadajnik GO-9 — emisja", 0, "CW", "MCW (ton)");
        P("GO9_WN", "Nadajnik GO-9 — wysokie napięcie", 0, "OFF", "ON");
        P("GO9_ANTENA", "Nadajnik GO-9 — antena (przewód z koralikami)", 0, "STAŁA „V”", "WLECZONA");
        M("RADIO_KLUCZ", "Klucz telegraficzny");
        C("RADIO_ANTENA_WL", "Bęben anteny wleczonej (wypuść / zwiń)", 0, 1, 0, v => v < 0.01f ? "zwinięta" : $"{v * 250:F0} ft linki");
        // przeznaczenie pokręteł pomocniczych przypuszczalne (jak nadruki w modelu)
        foreach (var (x, opis) in new[] { ("S1_DOL_1", "strojenie generatora (M.O.)"), ("S1_DOL_2", "strojenie wzmacniacza pośredniego (I.P.A.)"),
                     ("S1_DOL_3", "przełącznik miernika"), ("S2_DOL_1", "nastawa kanału 1"), ("S2_DOL_2", "nastawa kanału 2"), ("S2_DOL_3", "nastawa kanału 3"),
                     ("S3_GORA_1", "sprzężenie anteny"), ("S3_GORA_2", "obciążenie"), ("S3_SROD_1", "zakres stopnia mocy"), ("S3_SROD_2", "zakres generatora"),
                     ("S3_ZAKRES", "zakres"), ("S3_DOL_1", "ton"), ("S3_DOL_2", "podsłuch własny"), ("S3_DOL_SW", "test") })
            P($"GO9_{x}", $"Nadajnik GO-9 — {opis} (przypuszczalnie)", 0, "1", "2", "3");
        P("LM7_ZAS", "Falomierz LM-7 — POWER", 0, "OFF", "ON");
        C("LM7_STROJ", "Falomierz LM-7 — strojenie", 0, 1, 0.5f, Proc);
        P("LM7_KWARC", "Falomierz LM-7 — kwarc kalibracyjny", 0, "OFF", "ON");
        P("LM7_ZAKRES", "Falomierz LM-7 — zakres", 0, "1", "2");
        C("LM7_KOREKTA", "Falomierz LM-7 — korektor", 0, 1, 0.5f, Proc);
        M("RL24_PTT", "Interkom RL-24 — nadawanie i wywołanie (brzęczyk u załogi)");

        for (int i = od; i < Def.Count; i++)
        {
            var d = Def[i];
            d.Stanowisko = "radio";
            d.Nieaktywny = d.Id.Contains("_GNIAZDO") || d.Id is "DZ_AUDIO"
                           || d.Id.StartsWith("LM7_") || d.Id.StartsWith("GO9_S");
        }
    }
}
