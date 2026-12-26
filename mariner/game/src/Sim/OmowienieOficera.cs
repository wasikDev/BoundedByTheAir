// Omówienie lotu przez oficera w baraku po powrocie do bazy: kilka zdań z raportu (Sim/Omowienie.cs) i ocena całości.
// Bez Godota (test: baza). Każdy gracz układa je sam z tego samego raportu, więc wszyscy słyszą to samo.
// Nagrania: assets/audio/glosy/oficer/om_*.ogg (cięcie: tools/audio/tnij_glosy.py). Nowe zdanie = dograć kawałek.
using System.Collections.Generic;

namespace Mariner.Sim;

public static class OmowienieOficera
{
    /// <summary>Wszystkie kwestie: nazwa nagrania i polski napis.</summary>
    public static readonly Dictionary<string, string> Kwestie = new()
    {
        ["om_powrot"] = "Dobrze was widzieć, panowie. Siadajcie, kawa stoi na stole. Omówmy ten lot.",
        ["om_dumbo"] = "Załoga Dumbo mówi, że morze kazało wam poczekać. Żyjecie i to się liczy. Omówmy ten lot.",
        ["om_zatopiony"] = "Nieprzyjacielski okręt leży na dnie. Dokładnie po to was tam wysłaliśmy.",
        ["om_uszkodzony"] = "Trafiliście go, ale dalej pływa. Ktoś będzie musiał dokończyć robotę.",
        ["om_chybiony"] = "Zaatakowaliście, ale bez trafień. Okręt dalej tam jest i teraz wie, że go szukamy.",
        ["om_zaniechany"] = "Znaleźliście go i nie zaatakowaliście. Będę to musiał wytłumaczyć na górze.",
        ["om_bez_meldunku"] = "Znaleźliście okręt i nie zameldowaliście o nim. Z kontaktu, o którym nikt nie wie, nikt nie ma pożytku.",
        ["om_brak_kontaktu"] = "Kontaktu nie było. Okręt dalej gdzieś tam jest i będzie go musiała szukać inna załoga.",
        ["om_wynik_radiem"] = "A następnym razem nadajcie wynik przez radio. My tu mogliśmy tylko zgadywać.",
        ["om_zabity"] = "Straciliśmy dziś człowieka. Sam napiszę do rodziny.",
        ["om_zabici"] = "Straciliśmy dziś dobrych ludzi. Sam napiszę do rodzin.",
        ["om_ranni"] = "Ranni są w izbie chorych. Zajmuje się nimi lekarz.",
        ["om_wodowanie_1"] = "Piękne wodowanie. Jak po szkle.",
        ["om_wodowanie_2"] = "Wodowanie dobre. Nie mam nic do dodania.",
        ["om_wodowanie_3"] = "Wodowanie było twarde. Wyrównajcie trochę wcześniej i pozwólcie jej usiąść.",
        ["om_wodowanie_4"] = "Tym wodowaniem prawie połamaliście łódź. Szkutnicy nie będą dziś spali.",
        ["om_na_morzu"] = "Posadziliście ją na otwartym morzu i nie zatonęła. Przyholujemy ją.",
        ["om_samolot_stracony"] = "Samolot stracony. Samolot dostaniemy drugi. Drugiej takiej załogi nie.",
        ["om_radio"] = "Radio: meldunek o kontakcie przyszedł późno. Sprzęt ma być rozgrzany i dostrojony, zanim dolecicie do sektora.",
        ["om_radar"] = "Radar: obserwatorzy zobaczyli okręt wcześniej niż ekran. Zaczynajcie szukać wcześniej.",
        ["om_nawigator"] = "Nawigator: zliczenie za bardzo odpłynęło. Częściej ustalajcie pozycję.",
        ["om_mechanik"] = "Mechanik: za dużo usterek zostało bez opieki. Naprawiać albo meldować.",
        ["om_ocena_1"] = "Całość: znakomicie. Z tą załogą poleciałbym w każdy dzień.",
        ["om_ocena_2"] = "Całość: dobra robota.",
        ["om_ocena_3"] = "Całość: dostatecznie. Stać was na więcej i tego oczekuję.",
        ["om_ocena_4"] = "Całość: za słabo. Jutro omówimy to jeszcze raz.",
        ["om_koniec"] = "Tu jest pełny raport. Przeczytajcie i idźcie odpocząć. To wszystko.",
    };

    static bool Slabo(RaportMisji.Ocena o) => o >= RaportMisji.Ocena.Dostatecznie;

    public static List<ZdanieOdprawy> Zdania(RaportMisji r)
    {
        var l = new List<ZdanieOdprawy>();
        void D(string n, WskazanieOdprawy w = WskazanieOdprawy.Nic) => l.Add(new(Kwestie[n], w) { Glos = [n] });
        D(r.Uratowani ? "om_dumbo" : "om_powrot");
        int zabici = r.IluWStanie(RanyZalogi.Zabity, RanyZalogi.Zabity);
        if (zabici > 0) D(zabici == 1 ? "om_zabity" : "om_zabici");
        if (r.IluWStanie(RanyZalogi.Ranny, RanyZalogi.Ciezko) > 0) D("om_ranni");
        // zadanie; lot przerwany przed startem nie ma czego oceniać
        if (r.OcenaZadania() != RaportMisji.Ocena.Brak)
        {
            D(r.CzasKontaktu < 0 ? "om_brak_kontaktu" : r.CzasMeldunku < 0 ? "om_bez_meldunku" : r.Atak switch
            {
                StanAtaku.Zatopiony => "om_zatopiony", StanAtaku.Uszkodzony => "om_uszkodzony", StanAtaku.Chybiony => "om_chybiony", _ => "om_zaniechany",
            }, WskazanieOdprawy.Sektor);
            if (r.CzasMeldunku >= 0 && !r.WynikZameldowany && (r.Atak is StanAtaku.Zatopiony or StanAtaku.Uszkodzony or StanAtaku.Chybiony)) D("om_wynik_radiem", WskazanieOdprawy.Tablica);
        }
        // samolot
        if (r.Zatonal || r.KadlubRozbity || r.SkrzydloUrwane) D("om_samolot_stracony");
        else if (r.Awaryjne) D("om_na_morzu");
        else if (r.OcenaWodowania() is var w && w != RaportMisji.Ocena.Brak) D($"om_wodowanie_{(int)w}");
        // jedna uwaga do stanowiska z najgorszą oceną
        string uwaga = ""; int naj = (int)RaportMisji.Ocena.Dobrze;
        void U(string n, RaportMisji.Ocena o) { if (Slabo(o) && (int)o > naj) { naj = (int)o; uwaga = n; } }
        if (r.CzasMeldunku >= 0) U("om_radio", r.OcenaMeldunku());
        if (r.Wykrycie == "wzrok") U("om_radar", r.OcenaWykrycia());
        U("om_nawigator", r.OcenaNawigacji()); U("om_mechanik", r.OcenaAwarii("MECH"));
        if (uwaga != "") D(uwaga);
        if (r.OcenaLotu() is var o && o != RaportMisji.Ocena.Brak) D($"om_ocena_{(int)o}");
        D("om_koniec", WskazanieOdprawy.Tablica);
        return l;
    }

    /// <summary>Napis kredą na tablicy po locie (≤ 8 wierszy po 33 znaki).</summary>
    public static string Tablica(RaportMisji r)
    {
        int st = r.IluWStanie(RanyZalogi.Zabity, RanyZalogi.Zabity), ra = r.IluWStanie(RanyZalogi.Ranny, RanyZalogi.Ciezko);
        return $"SEKTOR   {r.SektorNam:000}° / {r.SektorOdlKm / 1.852:F0} Mm\n"
            + $"KONTAKT  {(r.CzasKontaktu < 0 ? "BRAK" : r.Wykrycie == "radar" ? "RADAR" : "WZROK")}\n"
            + $"MELDUNEK {(r.CzasMeldunku < 0 ? "BRAK" : "JEST")}\n"
            + $"OKRĘT    {r.Atak switch { StanAtaku.Zatopiony => "ZATOPIONY", StanAtaku.Uszkodzony => "USZKODZONY", StanAtaku.Chybiony => "BEZ TRAFIEŃ", _ => "NIEATAKOWANY" }}\n"
            + $"SAMOLOT  {(r.Zatonal || r.KadlubRozbity || r.SkrzydloUrwane ? "STRACONY" : r.Awaryjne ? "NA MORZU" : "NA KOTWICY")}\n"
            + $"ZAŁOGA   {(st + ra == 0 ? "CAŁA" : $"ZABICI {st}, RANNI {ra}")}\n"
            + $"OCENA    {RaportMisji.Slownie(r.OcenaLotu())}";
    }
}
