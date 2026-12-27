// Załoga poza samolotem (od 2026-12-22; spadochron od 2026-12-24, GraSpadochron.cs): wyjście włazem na skrzydło i grzbiet kadłuba, skok, pływanie, łowienie linką ręczną
// i powrót na pokład. Ruch i zasady: Sim/PozaSamolotem.cs, Sim/Wedkowanie.cs. Każdy gracz liczy siebie; do innych idzie
// zwykła poza (InfoGracza): Postawa 10 stoi na zewnątrz, 11 łowi (Srodek = haczyk), 12 pływa (Poz = woda przy głowie),
// 13 trzyma rybę (GraRyby.cs).
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    PozaSamolotem? zew;
    readonly Wedkowanie wed = new(new Random());
    double czasFal;                       // czas fal w tej klatce (jak ocean)
    float kursPoprz;                      // kurs samolotu w poprzedniej klatce — pływak nie obraca się razem z nim
    ColorRect? zaslona; double przejscieT = -1; Action? przejscie;
    double plywDroga;
    string pozaTest = "";                 // zrzuty i próby: --poza=stoi|lowi|plywa,x,z
    readonly Dictionary<long, MeshInstance3D> linki = new();
    StandardMaterial3D? matLinki;

    bool NaZewnatrz => zew is { Na: true };
    /// <summary>Kamera poza kadłubem: widok z zewnątrz albo gracz wyszedł włazem (światło, dźwięk, deszcz, ocean).</summary>
    bool KameraPoza => Zewnatrz || NaZewnatrz;

    void PozaPrzygotuj()
    {
        const string plik = "res://assets/samolot/PBM3D_gora.bin";
        if (wn.Jest && FileAccess.FileExists(plik)) zew = new PozaSamolotem(new PowierzchniaGory(FileAccess.GetFileAsBytes(plik)), geo, wn) { Wiatr = h => sim.Wiatr.Sredni(h), Lad = Atole.WysokoscDna, Brak = p => wiz.Brak(V3(p)) };
        else GD.PushWarning("Brak PBM3D_gora.bin — wyjście na skrzydło wyłączone (tools/models/powierzchnia_gora.py)");
    }

    /// <summary>Nowy lot, menu, miejsce w fotelu: z powrotem w kadłubie.</summary>
    void PozaReset()
    {
        przejscieT = -1; przejscie = null; rejs = null; wed.Schowaj(); SprzatnijSpadochrony();
        if (zaslona != null) zaslona.Visible = false;
        if (!NaZewnatrz) return;
        var w = zew!.Wlazy.Find(x => x.DoWody) ?? zew.Wlazy[0];
        ja.Poz = V3(zew.Wejdz(w)); postawa.Reset(); oczyDojscie = Vector3.Zero;
    }

    Rama RamaKlatki() => new(pozKlatki, qKlatki, sim.SrodekMasyModelu, vKlatki);
    double Fala(double x, double z) => Ocean.Wysokosc(x, z, czasFal);
    /// <summary>Kurs samolotu jako obrót wokół pionu, zgodny ze znakiem ja.Yaw.</summary>
    float KursKlatki() { var d = qKlatki.Obroc(new W3(0, 0, -1)); return (float)Math.Atan2(-d.X, -d.Z); }

    void Meldunek(string t) { meldunki.Add((t, czasGry)); while (meldunki.Count > MaksKomunikatow) meldunki.RemoveAt(0); }

    /// <summary>Przejście przez właz: ekran gaśnie na chwilę (otwartego włazu w dachu nie ma w modelu).</summary>
    void ZacznijPrzejscie(Action co)
    {
        if (przejscieT >= 0) return;
        if (zaslona == null)
        {
            var war = new CanvasLayer { Layer = 5 }; AddChild(war);
            zaslona = new ColorRect { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore };
            zaslona.SetAnchorsPreset(Control.LayoutPreset.FullRect); war.AddChild(zaslona);
        }
        przejscie = co; przejscieT = 0; dzwiek.Efekt("wlaz", 0.7);
    }

    void KrokPrzejscia(double dt)
    {
        if (przejscieT < 0 || zaslona == null) return;
        przejscieT += dt;
        if (przejscieT > 0.45 && przejscie != null) { var p = przejscie; przejscie = null; p(); }
        zaslona.Visible = true;
        zaslona.Color = new Color(0, 0, 0, Mathf.Clamp((float)(przejscieT < 0.5 ? przejscieT / 0.4 : (1.0 - przejscieT) / 0.45), 0, 1));
        if (przejscieT > 1.0) { przejscieT = -1; zaslona.Visible = false; }
    }

    /// <summary>Wywoływane co klatkę po ruchu w kadłubie.</summary>
    void KrokPoza(double dt)
    {
        if (zew == null) return;
        KrokPrzejscia(dt);
        PozaProba();
        if (!NaZewnatrz) dzwiek.PozaPokladem(0, 0);
        if (KrokTratwy(dt)) return;   // GraTratwa.cs
        float kurs = KursKlatki(), dKurs = Mathf.Wrap(kurs - kursPoprz, -Mathf.Pi, Mathf.Pi); kursPoprz = kurs;
        if (MojFotel() >= 0)
        {
            if (NaZewnatrz) { zew.Reset(); wed.Schowaj(); }
            else if (MojFotel() < KluczeFoteli.Count && KluczeFoteli[MojFotel()].StartsWith("waist") && !hud.Pisze && !hud.MenuWidoczne && Input.IsActionJustPressed("wlaz")) Meldunek("Najpierw odejdź od karabinu (F), potem E przy włazie.");
            return;
        }
        bool klawisze = !hud.Pisze && !hud.MenuWidoczne && !Zewnatrz && przejscieT < 0 && Sprawny();
        if (!NaZewnatrz)
        {
            if (klawisze && WsiadzPrzezWlaz()) return;
            // także przewrócony i rzucany po kadłubie: z walącego się samolotu trzeba móc wyskoczyć
            if (!klawisze || !Input.IsActionJustPressed("wlaz") || WlazPrzyMnie() is not { } w || ZejdzDoLodzi(w)) return;
            OtworzWlaz(w);
            ZacznijPrzejscie(() =>
            {
                bool wLocie = ostatniaTel is { } tw && tw.Length >= Tel.Ile && tw[Tel.NaWodzie] < 0.5f;
                zew.Wyjdz(w, RamaKlatki()); GlowaPrzes = Vector2.Zero; postawa.Reset(); oczyDojscie = Vector3.Zero;
                if (w.DoWody) { ja.Yaw = w.Zewn.X < 0 ? Mathf.Pi / 2 : -Mathf.Pi / 2; ja.Pitch = 0; }
                if (wLocie)
                {
                    siec.WyslijPolecenie(Siec.PolSkok, 0);
                    Meldunek("Jesteś za burtą! Spacja — wyrwij linkę spadochronu.");
                }
            });
            return;
        }
        if (ostatniaTel is not { } t || t.Length < Tel.Ile || t[Tel.Pauza] > 0.5f) return;
        if (KrokRejsu(dt, klawisze)) { ja.Poz = V3(zew.M); return; }   // GraRejs.cs: stoi w płynącej motorówce
        var r = RamaKlatki();
        var stan = zew.S;
        if (zew.WSwiecie) ja.Yaw = Mathf.Wrap(ja.Yaw - dKurs, -Mathf.Pi, Mathf.Pi);
        var c = klawisze ? Wejscie.Chod() : Vector2.Zero;
        if (wed.E is Wedkowanie.Etap.Branie or Wedkowanie.Etap.Hol) c = Vector2.Zero;   // stoi i trzyma linkę
        float yaw = ja.Yaw + (zew.WSwiecie ? kurs : 0);
        var ruch = new Basis(Vector3.Up, yaw) * new Vector3(c.X, 0, c.Y);
        zew.Krok(dt, r, W(ruch), klawisze && stan == PozaSamolotem.Stan.Stoi && Input.IsActionJustPressed("skok"), Input.IsActionPressed("chwyt"), klawisze ? MojChod() : 0, Fala);
        ja.Poz = V3(zew.M);
        if (zew.Zrzucony) Meldunek("Pęd powietrza zrywa cię z samolotu!");
        KrokSkoku(dt, stan);
        if (zew.Plusk > 0)
        {
            Rozbryzg(new W3(zew.Swiat.X, Fala(zew.Swiat.X, zew.Swiat.Z), zew.Swiat.Z), 0.05f); dzwiek.Efekt("woda_uderzenie", Math.Clamp(zew.Plusk / 12, 0.2, 0.7));
            Meldunek(DalekoOdSamolotu() ? "Jesteś w wodzie, kamizelka cię trzyma. E — ratownicy odwiozą cię na pokład." : "Jesteś w wodzie. Płyń (WASD, Shift szybciej) do otwartego włazu burtowego za skrzydłem i wejdź: E.");
        }
        if (stan != PozaSamolotem.Stan.Plywa && zew.S == PozaSamolotem.Stan.Plywa) ja.Yaw = Mathf.Wrap(ja.Yaw, -Mathf.Pi, Mathf.Pi);
        if (zew.S == PozaSamolotem.Stan.Stoi)
        {
            droga += (float)zew.Droga; if (droga > 0.7f) { droga = 0; dzwiek.Krok(); }
            KrokLowienia(dt, klawisze, t);
        }
        else if (wed.E != Wedkowanie.Etap.Brak) wed.Schowaj();
        if (zew.S == PozaSamolotem.Stan.Plywa)
        {
            plywDroga += zew.Droga; if (plywDroga > 1.6) { plywDroga = 0; dzwiek.Efekt("wiosla", 0.3); }
        }
        if (zew.S == PozaSamolotem.Stan.NaLadzie) KrokiNaLadzie();
        KrokSiedzeniaWBazie(klawisze);   // GraWnetrza.cs
        if (klawisze && Input.IsActionJustPressed("wlaz") && WejdzDoLodzi()) return;
        if (klawisze && Input.IsActionJustPressed("wlaz") && DoTratwyZWody()) { ZacznijPrzejscie(WsiadzDoTratwy); return; }
        if (klawisze && SamolotZatonal && Input.IsActionJustPressed("wlaz")) return;
        if (klawisze && !naBazie && DalekoOdSamolotu() && Input.IsActionJustPressed("wlaz"))
        {
            ZacznijPrzejscie(() => { PozaReset(); Meldunek("Ratownicy odwieźli cię na pokład."); });
            return;
        }
        if (klawisze && Input.IsActionJustPressed("wlaz") && zew.WlazObok(zew.M, Wzrok()) is { } we)
        {
            if (Math.Sqrt(vKlatki.X * vKlatki.X + vKlatki.Z * vKlatki.Z) > PozaSamolotem.PredkoscWlazu && zew.S != PozaSamolotem.Stan.Stoi) Meldunek("Samolot płynie za szybko, nie dasz rady się chwycić.");
            else ZacznijPrzejscie(() =>
            {
                bool zWody = zew.S != PozaSamolotem.Stan.Stoi; if (zWody) OtworzWlaz(we);
                ja.Poz = V3(zew.Wejdz(we)); wed.Schowaj(); postawa.Reset(); oczyDojscie = Vector3.Zero; ja.Pitch = 0;
                if (zWody) Meldunek("Wciągasz się przez właz na pokład. Kapie z ciebie.");
            });
        }
    }

    /// <summary>Wychodzący otwiera pokrywę włazu, jeśli jest zamknięta (Sim/Wlazy.cs); przy s 9,5 i 13,0 model pokryw nie ma.</summary>
    void OtworzWlaz(WlazZalogi w)
    {
        string id = w.DoWody ? w.Zewn.Z < 5 ? "WLAZ_DZIOB_" : "WLAZ_BURTA_" : w.Zewn.Z < 4.5 ? "WLAZ_62_" : "";
        if (id == "") return;
        id += (w.DoWody ? w.Zewn.X : ja.Poz.X) < 0 ? "L" : "P";
        if (sys.K.Poz(Kabina.I(id)) == 0) UstawElement(Kabina.I(id), 1);
    }

    /// <summary>Poziomy kierunek patrzenia w układzie modelu (pływak ma yaw w świecie: bez kierunku).</summary>
    W3 Wzrok() => WSwiecie ? W3.Zero : W(new Basis(Vector3.Up, ja.Yaw) * Vector3.Forward);

    /// <summary>Właz, którym wyjdzie stojący, leżący albo rzucany po kadłubie; null = żaden w zasięgu.</summary>
    WlazZalogi? WlazPrzyMnie() => zew!.WlazObok(W(ja.Poz), Wzrok(), postawa.S != PostawaZalogi.Stan.Stoi);

    /// <summary>W wodzie albo na wysepce, a samolot jest za daleko, żeby do niego dopłynąć.</summary>
    bool DalekoOdSamolotu()
    {
        if (zew is not { S: PozaSamolotem.Stan.Plywa or PozaSamolotem.Stan.NaLadzie }) return false;
        return (zew.Swiat - pozKlatki).Dl > PozaSamolotem.ZaDaleko;
    }

    /// <summary>Spadanie i spadochron: linka (Spacja, także w widoku z zewnątrz), dźwięk, uderzenie.</summary>
    void KrokSkoku(double dt, PozaSamolotem.Stan przed)
    {
        dzwiek.PozaPokladem(WSwiecie ? (zew!.Swiat - pozKlatki).Dl : 0, zew!.S == PozaSamolotem.Stan.Spada ? (zew.V - sim.Wiatr.Sredni(zew.Swiat.Y)).Dl : 0);
        if (zew.S == PozaSamolotem.Stan.Spada)
        {
            if (przed == PozaSamolotem.Stan.Spada && !hud.Pisze && !hud.MenuWidoczne && Sprawny() && Input.IsActionJustPressed("skok") && zew.Pociagnij()) dzwiek.Efekt("klik_dzwignia_0", 0.6);
            if (zew.Otwarty && !otwartaPrzed) { dzwiek.Efekt("spadochron_otwarcie", 0.9); yawCzaszy = ja.Yaw; }
            yawCzaszy = Mathf.LerpAngle(yawCzaszy, ja.Yaw, 1 - Mathf.Exp(-(float)dt / 2.5f));
        }
        otwartaPrzed = zew.Otwarty;
        if (zew.Uderzenie > 0) siec.WyslijPolecenie(Siec.PolSkok, Math.Max(1, (int)(zew.Uderzenie * 100)));
        if (przed == PozaSamolotem.Stan.Spada && zew.S == PozaSamolotem.Stan.NaLadzie)
        {
            dzwiek.Efekt("upadek_stek", 0.4);
            Meldunek(DalekoOdSamolotu() ? "Jesteś na lądzie. E — ratownicy odwiozą cię na pokład." : "Jesteś na lądzie.");
        }
    }
    bool otwartaPrzed;

    // ---------------- łowienie ----------------

    /// <summary>Prawa dłoń stojącego (układ modelu): nieco przed ciałem, na wysokości piersi.</summary>
    static Vector3 DlonModel(Vector3 stopy, float yaw) => stopy + new Basis(Vector3.Up, yaw) * new Vector3(0.24f, 1.22f, -0.45f);

    void KrokLowienia(double dt, bool klawisze, float[] t)
    {
        if (klawisze && Input.IsActionJustPressed("km_obsluga"))
        {
            wed.Przelacz();
            if (wed.E == Wedkowanie.Etap.Gotowa && wed.Zlowione == 0) Meldunek("Linka ręczna z zestawu ratunkowego. Stań przy krawędzi, przytrzymaj LPM — zamach, puść — rzut.");
        }
        if (wed.E == Wedkowanie.Etap.Brak) return;
        var r = RamaKlatki();
        var reka = r.Swiat(W(DlonModel(ja.Poz, ja.Yaw)));
        var kier = r.Q.Obroc(W(new Basis(Vector3.Up, ja.Yaw) * Vector3.Forward)); kier.Y = 0; kier = kier.Norm();
        bool lpm = klawisze && Input.MouseMode == Input.MouseModeEnum.Captured && Input.IsMouseButtonPressed(MouseButton.Left);
        var ryba = wed.Ryba; double kg = wed.Kg;
        var z = wed.Krok(dt, reka, kier, lpm, t[Tel.Zegar] / 3600 % 24, Fala);
        // rzut na skrzydło albo kadłub: linka nie wpadła do wody
        if (wed.E == Wedkowanie.Etap.Leci && zew!.NaPoszyciu(r.Model(wed.Haczyk))) { wed.Przelacz(); Meldunek("Haczyk uderzył o poszycie. Stań bliżej krawędzi i rzuć w stronę wody."); }
        switch (z)
        {
            case Wedkowanie.Zdarzenie.Plusk: dzwiek.Efekt("zero_plusk", 0.08); break;
            case Wedkowanie.Zdarzenie.Branie: dzwiek.Efekt("lina_napieta", 0.15); break;
            case Wedkowanie.Zdarzenie.Uciekla: Meldunek("Ryba skubnęła przynętę i odpłynęła. Zacinaj (LPM), gdy linka szarpie."); break;
            case Wedkowanie.Zdarzenie.Spadla: Meldunek("Luźna linka — ryba spadła z haczyka."); break;
            case Wedkowanie.Zdarzenie.Zerwana: Meldunek($"Linka pękła{(ryba != null && kg > 3 ? " — to była duża sztuka" : "")}. Popuszczaj, gdy ryba odjeżdża."); dzwiek.Efekt("lina_napieta", 0.4); break;
            case Wedkowanie.Zdarzenie.Zlowiona:
                dzwiek.Efekt("zero_plusk", 0.12);
                rybaNr = Array.IndexOf(Wedkowanie.Ryby, wed.Ryba); rybaKg = wed.Kg; rybaT = CzasRyby;
                siec.WyslijPolecenie(Siec.PolRyba, Array.IndexOf(Wedkowanie.Ryby, wed.Ryba) * 10000 + (int)Math.Round(wed.Kg * 100)); break;
        }
    }

    /// <summary>Host: ktoś złowił rybę — wiadomość dla całej załogi.</summary>
    void RybaHost(long kto, int arg)
    {
        int i = arg / 10000; double kg = arg % 10000 / 100.0;
        if (i < 0 || i >= Wedkowanie.Ryby.Length || !siec.Gracze.TryGetValue(kto, out var g)) return;
        var r = Wedkowanie.Ryby[i];
        siec.WyslijMeldunek($"{g.Nazwa} wyciąga rybę: {r.Nazwa} ({r.Lacina}), {kg.ToString("F1", System.Globalization.CultureInfo.GetCultureInfo("pl-PL"))} kg. {(r.Trujaca ? "Bywa trująca (ciguatera) — za burtę." : "Będzie kolacja z kuchenki.")}");
    }

    /// <summary>Ilu ludzi jest poza samolotem (host, ostrzeżenie przy podnoszeniu kotwicy).</summary>
    string KtoNaZewnatrz()
    {
        var l = new List<string>();
        foreach (var g in siec.Gracze.Values) if (g.Fotel < 0 && g.Postawa >= PozaSamolotem.KodStoi) l.Add(g.Nazwa);
        return string.Join(", ", l);
    }

    // ---------------- podpowiedzi ----------------
    static string Pasek(double v) { int n = (int)Math.Round(Math.Clamp(v, 0, 1) * 12); return new string('█', n) + new string('░', 12 - n); }

    void PodpowiedzPoza()
    {
        if (zew == null || MojFotel() >= 0) return;
        if (!NaZewnatrz)
        {
            if (hud.NaprawaOpis != "" || WlazPrzyMnie() is not { } w) return;
            if (WlazDoTratwy(w)) { hud.Podpowiedz(TratwaJest ? "E — wsiądź do tratwy" : "E — skocz do wody   ·   5 — wyrzuć tratwę ratunkową"); return; }
            int bf = BliskiFotel(); bool wLocie = ostatniaTel is { } t && t.Length >= Tel.Ile && t[Tel.NaWodzie] < 0.5f;
            hud.Podpowiedz((WlazDoLodzi(w) ? podjazd is { Doplynal: false } ? "Motorówka zaraz podejdzie do burty" : "E — zejdź do motorówki, powrót do bazy" : wLocie ? $"E — skocz ze spadochronem: {w.Nazwa}" : $"E — wyjdź: {w.Nazwa}{(w.DoWody ? " (do wody)" : "")}") + (bf >= 0 ? $"   ·   F — {NazwyFoteli[bf]}" : ""));
            return;
        }
        if (PodpowiedzTratwy() is { } pt) { hud.Podpowiedz(pt); return; }
        var wl = zew.WlazObok(zew.M, Wzrok());
        string wej = wl != null ? $"E — wejdź: {wl.Nazwa}   ·   " : "";
        if (zew.S == PozaSamolotem.Stan.Spada)
        {
            hud.Podpowiedz(zew.Wypelnienie > 0.5 ? $"Spadochron otwarty, {zew.Wysokosc:F0} m. WASD — ściąganie linek" : zew.Linka ? "Linka wyrwana, czasza wychodzi…"
                : zew.Wysokosc < PozaSamolotem.MinWysokosc ? "" : zew.Wysokosc < 300 ? $"{zew.Wysokosc:F0} m!  SPACJA — SPADOCHRON!" : "Spadasz: Spacja — spadochron"); return;
        }
        if (PodpowiedzBazy() is { } pb) { hud.Podpowiedz(PodpowiedzSiedzenia() + pb); return; }
        if (DalekoOdSamolotu()) { hud.Podpowiedz($"E — ratownicy odwiozą cię na pokład   ·   WASD — {(zew.S == PozaSamolotem.Stan.Plywa ? "płyń" : "idź")}"); return; }
        if (zew.S == PozaSamolotem.Stan.NaLadzie) { hud.Podpowiedz(wej + "WASD — idź"); return; }
        if (zew.S == PozaSamolotem.Stan.Plywa)
        {
            var m = zew.M; double d = 1e9;
            foreach (var x in zew.Wlazy) if (x.DoWody) d = Math.Min(d, Math.Sqrt((x.Zewn.X - m.X) * (x.Zewn.X - m.X) + (x.Zewn.Z - m.Z) * (x.Zewn.Z - m.Z)));
            hud.Podpowiedz(wej + $"Płyniesz: WASD, Shift — szybciej.{(wl == null ? $"  Do najbliższego włazu {d:F0} m." : "")}"); return;
        }
        hud.Podpowiedz(wed.E switch
        {
            Wedkowanie.Etap.Gotowa when wed.Zamach > 0 => $"Zamach {Pasek(wed.Zamach)}  puść LPM — rzut",
            Wedkowanie.Etap.Gotowa => wej + "LPM (trzymaj) — zamach   ·   R — schowaj linkę",
            Wedkowanie.Etap.Czeka => $"Linka w wodzie, {wed.Odleglosc:F0} m. LPM — podciągnij przynętę   ·   R — zwiń",
            Wedkowanie.Etap.Branie => "BIERZE!  LPM — zatnij!",
            Wedkowanie.Etap.Hol => $"NAPIĘCIE {Pasek(wed.Napiecie)}  {wed.Odleglosc:F0} m   {(wed.RybaIdzie ? "Ryba odjeżdża — popuść!" : "LPM (trzymaj) — ciągnij")}",
            Wedkowanie.Etap.Leci => "",
            _ => wej + (zew.PrzyKrawedzi ? "Krawędź: Spacja — skok do wody   ·   " : "") + "R — linka na ryby   ·   Spacja — skok",
        });
    }

    // ---------------- obraz ----------------

    Vector3 OczyPoza() => WSwiecie ? V3(RamaKlatki().Model(zew!.Swiat + new W3(0, zew.S == PozaSamolotem.Stan.Plywa ? PozaSamolotem.OczyPlywaka : zew.S == PozaSamolotem.Stan.Tratwa ? BiodraOczy : zew.OczyNadStopami(Oczy, BiodraOczy), 0)))
        : ja.Poz + new Vector3(0, Oczy, 0);

    /// <summary>Pływak, skoczek i człowiek na wysepce patrzą poziomo w świecie, nie przechylają się z samolotem; pod czaszą obraz się kołysze.</summary>
    Basis KameraPlywaka() => (zew!.Otwarty ? new Basis(Quaternion.Identity.Slerp(Przechyl(Kolysanie(zew.CzasOtwarcia, (float)zew.Wypelnienie, siec.MojeId)).GetRotationQuaternion(), Ustawienia.D.KomfortKamery ? 0 : 0.6f)) : Basis.Identity)
        * PrzechylLodzi() * new Basis(Vector3.Up, KursKlatki() + ja.Yaw) * new Basis(Vector3.Right, ja.Pitch);

    /// <summary>Ktoś pływa przy włazie burtowym: właz stoi otworem (Gra.AktualizujBron).</summary>
    bool WlazDlaPlywaka(bool lewy)
    {
        if (zew == null) return false;
        var w = zew.Wlazy.Find(x => x.DoWody && x.Zewn.X < 0 == lewy); if (w == null) return false;
        bool Blisko(Vector3 p) => new Vector2(p.X - (float)w.Zewn.X, p.Z - (float)w.Zewn.Z).Length() < 6;
        if (NaZewnatrz && zew.S != PozaSamolotem.Stan.Stoi && Blisko(ja.Poz)) return true;
        foreach (var g in siec.Gracze.Values) if (g.Id != siec.MojeId && g.Fotel < 0 && g.Postawa == PozaSamolotem.KodPlywa && Blisko(g.Poz)) return true;
        return false;
    }

    /// <summary>Awatar na skrzydle albo grzbiecie: stoi / łowi (ręce z linką przed sobą).</summary>
    void AwatarPoza(Node3D a, byte postawa, Vector3 poz, float yaw, float pitch)
    {
        if (ragdolle.Remove(a)) PrzywrocCzesci(a);
        var przed = a.Position; float dt = (float)GetProcessDeltaTime();
        UstawAwatar(a, -1, poz, yaw, pitch, true);
        if (przed.DistanceTo(poz) < 2) a.Position = przed.Lerp(poz, 1 - Mathf.Exp(-14f * dt));
        KrokiAwatara(a, przed.DistanceTo(a.Position) < 2 ? przed.DistanceTo(a.Position) : 0);
        if (postawa is PozaSamolotem.KodLowi or PozaSamolotem.KodRyba)
            foreach (var (n, k) in new[] { ("Biodra/RekaP", 1.15f), ("Biodra/RekaL", 0.8f) })
                if (a.GetNodeOrNull<Node3D>(n) is Node3D rk) rk.Rotation = new Vector3(k, 0, 0);
    }

    /// <summary>Pływak o prędkości v (m/s): ciało kładzie się na wodzie, gdy płynie. Początek układu = głowa na powierzchni.</summary>
    void UlozPlywaka(Node3D a, float yaw, float v, float dt)
    {
        var (faza, plynie) = plywacy.GetValueOrDefault(a);
        plynie += (Mathf.Clamp(v / 0.7f, 0, 1) - plynie) * Mathf.Min(1, dt / 0.4f);
        faza = Mathf.Wrap(faza + dt * Mathf.Lerp(2.0f, 3.6f, plynie), 0, Mathf.Tau * 2);
        plywacy[a] = (faza, plynie);
        a.Basis = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, -Mathf.Lerp(0.25f, 1.35f, plynie));
        a.Position = new Vector3(0, 0.10f, 0) - a.Basis * new Vector3(0, Oczy, 0);
        foreach (var (lit, przes) in new[] { ("L", 0f), ("P", Mathf.Pi) })
        {
            float kraul = Mathf.Wrap(-faza + przes, -Mathf.Pi, Mathf.Pi), wMiejscu = 1.1f + 0.35f * Mathf.Sin(faza * 2 + przes);
            if (a.GetNodeOrNull<Node3D>("Biodra/Reka" + lit) is Node3D rk) rk.Rotation = new Vector3(plynie > 0.4f ? kraul : wMiejscu, 0, 0);
            float n = Mathf.Sin(faza * (plynie > 0.4f ? 3 : 1.5f) + przes) * 0.25f;
            if (a.GetNodeOrNull<Node3D>("Udo" + lit) is Node3D ud) ud.Rotation = new Vector3(n, 0, 0);
            if (a.GetNodeOrNull<Node3D>("Udo" + lit + "/Lydka") is Node3D ly) ly.Rotation = new Vector3(-0.25f - n * 0.5f, 0, 0);
        }
        if (a.GetNodeOrNull<Node3D>("Biodra/Glowa") is Node3D g) g.Rotation = new Vector3(Mathf.Lerp(0.25f, 1.0f, plynie), 0, 0);   // twarz nad wodą
    }
    readonly Dictionary<Node3D, (float Faza, float Plynie)> plywacy = new();

    /// <summary>Linki wszystkich łowiących: od dłoni do miejsca, gdzie wchodzą w wodę, ze zwisem zależnym od napięcia.</summary>
    void RysujLinki()
    {
        var teraz = new HashSet<long>();
        void Linka(long id, Vector3 a, Vector3 b, float nap, float szarp)
        {
            teraz.Add(id);
            if (!linki.TryGetValue(id, out var mi))
            {
                matLinki ??= new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.80f, 0.76f, 0.62f), DisableReceiveShadows = true };
                mi = new MeshInstance3D { Mesh = new ImmediateMesh(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                wnetrze.AddChild(mi); linki[id] = mi;
            }
            matLinki!.AlbedoColor = new Color(0.80f, 0.76f, 0.62f) * Mathf.Clamp(swiat.SwiatloNieba.Luminance * 1.5f, 0.02f, 1f);
            var im = (ImmediateMesh)mi.Mesh; im.ClearSurfaces(); im.SurfaceBegin(Mesh.PrimitiveType.LineStrip, matLinki);
            float zwis = a.DistanceTo(b) * 0.04f * (1 - Mathf.Clamp(nap * 1.6f, 0, 1));
            for (int i = 0; i <= 20; i++)
            {
                float u = i / 20f; var p = a.Lerp(b, u);
                p.Y -= zwis * 4 * u * (1 - u);
                p.Y += szarp * 0.05f * Mathf.Sin((float)czasGry * 55 + u * 9) * u * (1 - u) * 4;
                im.SurfaceAddVertex(p);
            }
            im.SurfaceEnd();
        }
        if (NaZewnatrz && wed.E is not (Wedkowanie.Etap.Brak or Wedkowanie.Etap.Gotowa))
        {
            var dlon = Zewnatrz ? DlonModel(ja.Poz, ja.Yaw)
                : OczyPoza() + new Basis(Vector3.Up, ja.Yaw) * new Vector3(0.22f, -0.38f, -0.50f);
            Linka(siec.MojeId, dlon, V3(RamaKlatki().Model(wed.Haczyk)), (float)wed.Napiecie, (float)wed.Szarpniecie);
        }
        foreach (var (kod, p, yaw) in pozaObok) if (kod == PozaSamolotem.KodLowi) Linka(-100 - p.GetHashCode(), DlonModel(p, yaw), p + new Basis(Vector3.Up, yaw) * new Vector3(0, -p.Y + 1.2f, -11), 0.3f, 0);
        foreach (var g in siec.Gracze.Values)
            if (g.Id != siec.MojeId && g.Fotel < 0 && g.Postawa == PozaSamolotem.KodLowi) Linka(g.Id, DlonModel(g.Poz, g.Yaw), g.Srodek, 0.3f, 0);
        foreach (var id in new List<long>(linki.Keys)) if (!teraz.Contains(id)) { linki[id].QueueFree(); linki.Remove(id); }
    }

    readonly List<(byte Kod, Vector3 Poz, float Yaw)> pozaObok = new();   // zrzuty: ustawieni ludzie na zewnątrz
    readonly List<Node3D> pozaObokA = new();
    int pozaNr = -1, pozaKlatki; double pozaDo;

    /// <summary>Zrzuty: --poza=tryb,x,z,yaw,pitch[;…] (układ modelu, radiany; bez kotwicy). Tryby gracza: stoi, lowi, ryba, plywa, spada, spadochron — każdy
    /// z --zrzut=plik.png zapisuje plik_N.png; tryb „obok-…” na początku listy stawia drugiego człowieka (awatar).</summary>
    void PozaProba()
    {
        if (pozaTest == "" || czasGry < (DisplayServer.GetName() == "headless" ? 15 : Math.Max(0.5, czekaj - 1))) return;
        if (zrzut != "") hud.Visible = false;
        for (int i = 0; i < pozaObok.Count; i++)
        {
            if (i >= pozaObokA.Count) { var n = ZrobAwatar("Kowalski"); wnetrze.AddChild(n); pozaObokA.Add(n); }
            if (PozaSamolotem.KodSwiata(pozaObok[i].Kod)) AwatarWSwiecie(pozaObokA[i], pozaObok[i].Kod, RamaKlatki().Swiat(W(pozaObok[i].Poz)), pozaObok[i].Yaw, 0, 0, i, false);
            else AwatarPoza(pozaObokA[i], pozaObok[i].Kod, pozaObok[i].Poz, pozaObok[i].Yaw, 0);
        }
        bool bezOkna = DisplayServer.GetName() == "headless";   // próba sieci: bez zdjęć, każda poza 6 s
        if (pozaNr >= 0 && (bezOkna ? czasGry < pozaDo : ++pozaKlatki < 6)) { if (rybaT > 0) rybaT = CzasRyby; return; }
        var l = pozaTest.Split(';');
        if (pozaNr >= 0 && zrzut != "" && !bezOkna) { GetViewport().GetTexture().GetImage().SavePng(zrzut.Replace(".png", $"_{pozaNr}.png")); GD.Print($"UJECIE {pozaNr} {l[pozaNr]}"); }
        pozaKlatki = 0; pozaDo = czasGry + 6; rybaT = 0; wed.Schowaj();
        while (++pozaNr < l.Length)
        {
            var p = l[pozaNr].Split(','); float L(int k) => p.Length > k ? float.Parse(p[k], System.Globalization.CultureInfo.InvariantCulture) : 0;
            bool plywa = p[0].EndsWith("plywa"); ja.Yaw = L(3); ja.Pitch = L(4);
            if (p[0] is "spada" or "spadochron")   // w powietrzu: x,z,yaw,pitch,h nad stępką
            { zew!.PostawWPowietrzu(new W3(L(1), L(5), L(2)), p[0] == "spadochron", RamaKlatki()); ja.Poz = V3(zew.M); yawCzaszy = ja.Yaw; return; }
            zew!.Postaw(L(1), L(2), plywa, RamaKlatki(), Fala); ja.Poz = V3(zew.M);
            byte kod = p[0].EndsWith("lowi") ? PozaSamolotem.KodLowi : p[0].EndsWith("ryba") ? PozaSamolotem.KodRyba : plywa ? PozaSamolotem.KodPlywa : PozaSamolotem.KodStoi;
            if (p[0].StartsWith("obok-")) { pozaObok.Add((kod, ja.Poz, ja.Yaw)); continue; }
            if (kod == PozaSamolotem.KodRyba) { rybaNr = pozaNr % PlikiRyb.Length; rybaKg = 3; rybaT = CzasRyby; if (bezOkna) siec.WyslijPolecenie(Siec.PolRyba, rybaNr * 10000 + 300); }
            if (kod == PozaSamolotem.KodLowi)
            {
                var r = RamaKlatki(); wed.Przelacz(); wed.E = Wedkowanie.Etap.Czeka;
                var h = r.Swiat(W(ja.Poz) + W(new Basis(Vector3.Up, ja.Yaw) * new Vector3(0, 0, -11))); h.Y = Fala(h.X, h.Z); wed.Haczyk = h;
            }
            return;
        }
        pozaTest = "";
    }
}
