// Co załoga mówi przez interkom, gdy się boi, złości, cieszy albo nudzi (Sim/EmocjeZalogi.cs wybiera chwilę i osobę).
// Każda kwestia ma nagranie po angielsku: assets/audio/glosy/<glos>/<plik>.ogg (ElevenLabs, 2026-12-26); test `emocje` sprawdza, czy pliki są.
// Bez słów, które Komunikaty.cs uznaje za alarm („POŻAR”, „Dostajemy!”, „nie żyje”), żeby rozmowa nie świeciła na czerwono.
using System;
using System.Collections.Generic;

namespace Mariner.Sim;

public enum Okazja { Strach, Zlosc, Zastygl, Strata, Zestrzelony, Zatopiony, Pudlo, Ulga, Kawa, Przybity, Spokoj }

public partial class EmocjeZalogi
{
    public readonly record struct Kwestia(Okazja Kiedy, string Glos, string Plik, string Tekst);
    const string S = "strzelec", M = "mechanik", Z = "bombardier";   // glosy: strzelcy, mechanik, reszta zalogi

    public static readonly Kwestia[] Kwestie =
    {
        new(Okazja.Strach, S, "emo_strach_1", "są wszędzie! Nie nadążam za nimi!"),
        new(Okazja.Strach, S, "emo_strach_2", "za blisko… to przeszło tuż obok mnie!"),
        new(Okazja.Zlosc, S, "emo_zlosc", "no chodź, draniu! Chodź tu bliżej!"),
        new(Okazja.Zastygl, S, "emo_zastygl", "ja… nie mogę… ręce mi się trzęsą…"),
        new(Okazja.Strata, S, "emo_strata", "o Boże… trafili go. Trafili naszego!"),
        new(Okazja.Zestrzelony, S, "emo_radosc", "widzieliście to?! Leci w dół!"),
        new(Okazja.Ulga, S, "emo_ulga", "czysto… chyba odpuścili. Oddychamy, panowie."),
        new(Okazja.Przybity, S, "emo_przybity", "ja tylko chcę wrócić do domu."),
        new(Okazja.Spokoj, S, "emo_spokoj", "sama woda, jak okiem sięgnąć. Prawie ładnie."),
        new(Okazja.Strach, M, "emo_strach", "długo tak nie pociągniemy, ona się rozlatuje!"),
        new(Okazja.Zlosc, M, "emo_zlosc", "nie pozwolę im rozwalić moich silników!"),
        new(Okazja.Zastygl, M, "emo_zastygl", "chwila… dajcie mi chwilę… nie mogę myśleć…"),
        new(Okazja.Ulga, M, "emo_ulga", "uff. Trzyma się w kupie. Dobra stara dziewczyna."),
        new(Okazja.Spokoj, M, "emo_spokoj", "silniki mruczą jak koty, aż miło słuchać."),
        new(Okazja.Strach, Z, "emo_strach", "wynośmy się stąd! Zabierzcie nas stąd!"),
        new(Okazja.Zlosc, Z, "emo_zlosc", "niech ktoś wreszcie strąci tych drani!"),
        new(Okazja.Zastygl, Z, "emo_zastygl", "nie słyszę was… ja nie… przepraszam…"),
        new(Okazja.Strata, Z, "emo_strata", "trzymaj się, kolego. Wracamy do domu, słyszysz?"),
        new(Okazja.Zatopiony, Z, "emo_radosc", "mamy go! Dobra robota, chłopaki!"),
        new(Okazja.Pudlo, Z, "emo_pudlo", "cholera. Taki kawał drogi i nic."),
        new(Okazja.Ulga, Z, "emo_ulga", "już po wszystkim. Wszyscy cali?"),
        new(Okazja.Kawa, Z, "emo_kawa", "kawa! Najlepsza wiadomość dzisiaj."),
        new(Okazja.Przybity, Z, "emo_przybity", "mam złe przeczucia co do tego lotu."),
        new(Okazja.Spokoj, Z, "emo_spokoj", "jak wrócimy, stawiam pierwszą kolejkę."),
    };

    static string GlosStanowiska(string st) => BotyZalogi.Strzelec(st) ? S : st == "engineer" ? M : Z;

    /// <summary>Nagranie do meldunku „Kto: kwestia”; null = to nie jest rozmowa o nastroju.</summary>
    public static (string Glos, string Plik)? Nagranie(string t)
    {
        int d = t.IndexOf(": ", StringComparison.Ordinal);
        if (d <= 0) return null;
        string tresc = t[(d + 2)..];
        foreach (var k in Kwestie) if (k.Tekst == tresc && GlosMowcy(t[..d]) == k.Glos) return (k.Glos, k.Plik);
        return null;
    }
    static string GlosMowcy(string m) => m == "Mechanik" ? M : m.StartsWith("Strzelec") || m.StartsWith("Burtowy") ? S : Z;

    /// <summary>Ktoś z podanych mówi kwestię na tę okazję; wazne = mimo niedawnej wypowiedzi innego (ale nie przy ciszy na rozkaz).</summary>
    bool Powiedz(List<string> kto, Systemy y, Okazja o, bool wazne = false)
    {
        if (Cisza || !wazne && czas - mowaOd < PrzerwaMowy) return false;
        var mozliwe = new List<(string St, int Nr)>();
        foreach (var st in kto)
        {
            if (!wazne && (czas - mowilOd.GetValueOrDefault(st, -999) < PrzerwaOsoby || Boty[st].Zastygl > 0)) continue;
            for (int i = 0; i < Kwestie.Length; i++)
                if (Kwestie[i].Kiedy == o && Kwestie[i].Glos == GlosStanowiska(st)) mozliwe.Add((st, i));
        }
        if (mozliwe.Count == 0) return false;
        var nowe = mozliwe.FindAll(m => ostatnie.GetValueOrDefault(m.Nr, -999) < czas - 180);   // ta sama kwestia nie częściej niż co 3 min
        if (nowe.Count == 0 && !wazne) return false;
        var (kt, nr) = nowe.Count > 0 ? nowe[los.Next(nowe.Count)] : mozliwe[los.Next(mozliwe.Count)];
        ostatnie[nr] = mowaOd = mowilOd[kt] = czas;
        y.Meldunki.Add($"{Mowca(kt)}: {Kwestie[nr].Tekst}");
        return true;
    }
    readonly Dictionary<int, double> ostatnie = new();

    /// <summary>Zmiana nastroju na gorszy i rzadka pogawędka w spokoju.</summary>
    void Mowa(List<string> ob, Systemy y, Samolot s)
    {
        foreach (var st in ob)
        {
            var n = Boty[st].Nastroj; var byl = powiedziane.GetValueOrDefault(st);
            if (n == byl) continue;
            Okazja? o = n switch { Nastroj.Przerazony => Okazja.Strach, Nastroj.Zaciety => Okazja.Zlosc, Nastroj.Przybity => Okazja.Przybity, _ => null };
            if (o == null || Powiedz(new() { st }, y, o.Value)) powiedziane[st] = n;   // nie doszedł do głosu: spróbuje, dopóki tak się czuje
        }
        if (s.NaWodzie || y.Misja.Etap is EtapMisji.Odprawa or EtapMisji.Koniec) return;
        foreach (var st in ob) if (Boty[st].Strach > 0.2) { pogawedka = Math.Max(pogawedka, czas + 120); return; }
        if (czas < pogawedka) return;
        pogawedka = czas + 360 + 300 * los.NextDouble();
        Powiedz(ob, y, Okazja.Spokoj);
    }
}
