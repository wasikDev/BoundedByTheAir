// Załoga poza samolotem (od 2026-12-22): wyjście włazem na skrzydło i grzbiet kadłuba, skok, pływanie, łowienie linką ręczną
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
        if (wn.Jest && FileAccess.FileExists(plik)) zew = new PozaSamolotem(new PowierzchniaGory(FileAccess.GetFileAsBytes(plik)), geo, wn);
        else GD.PushWarning("Brak PBM3D_gora.bin — wyjście na skrzydło wyłączone (tools/models/powierzchnia_gora.py)");
    }

    /// <summary>Nowy lot, menu, miejsce w fotelu: z powrotem w kadłubie.</summary>
    void PozaReset()
    {
        przejscieT = -1; przejscie = null; wed.Schowaj();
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
            if (!klawisze || postawa.S != PostawaZalogi.Stan.Stoi || !Input.IsActionJustPressed("wlaz") || zew.WlazObok(W(ja.Poz), Wzrok()) is not { } w) return;
            string p = CzemuNieWyjdzie();
            if (p != "") { Meldunek($"{Duza(w.Nazwa)}: {p}."); return; }
            OtworzWlaz(w);
            ZacznijPrzejscie(() =>
            {
                zew.Wyjdz(w, RamaKlatki()); GlowaPrzes = Vector2.Zero; postawa.Reset(); oczyDojscie = Vector3.Zero;
                if (w.DoWody) { ja.Yaw = w.Zewn.X < 0 ? Mathf.Pi / 2 : -Mathf.Pi / 2; ja.Pitch = 0; }
            });
            return;
        }
        if (ostatniaTel is not { } t || t.Length < Tel.Ile || t[Tel.Pauza] > 0.5f) return;
        var r = RamaKlatki();
        var stan = zew.S;
        if (stan == PozaSamolotem.Stan.Plywa) ja.Yaw = Mathf.Wrap(ja.Yaw - dKurs, -Mathf.Pi, Mathf.Pi);
        var c = klawisze ? Wejscie.Chod() : Vector2.Zero;
        if (wed.E is Wedkowanie.Etap.Branie or Wedkowanie.Etap.Hol) c = Vector2.Zero;   // stoi i trzyma linkę
        float yaw = ja.Yaw + (stan == PozaSamolotem.Stan.Plywa ? kurs : 0);
        var ruch = new Basis(Vector3.Up, yaw) * new Vector3(c.X, 0, c.Y);
        zew.Krok(dt, r, W(ruch), klawisze && Input.IsActionJustPressed("skok"), Input.IsActionPressed("chwyt"), klawisze ? MojChod() : 0, Fala);
        ja.Poz = V3(zew.M);
        if (zew.Zrzucony) Meldunek("Samolot ruszył — spadasz do wody!");
        if (zew.Plusk > 0)
        {
            Rozbryzg(new W3(zew.Swiat.X, Fala(zew.Swiat.X, zew.Swiat.Z), zew.Swiat.Z), 0.05f); dzwiek.Efekt("woda_uderzenie", Math.Clamp(zew.Plusk / 12, 0.2, 0.7));
            Meldunek("Jesteś w wodzie. Płyń (WASD, Shift szybciej) do otwartego włazu burtowego za skrzydłem i wejdź: E.");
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
            var od = zew.Swiat - pozKlatki; od.Y = 0;
            if (od.Dl > PozaSamolotem.ZaDaleko)
                ZacznijPrzejscie(() => { PozaReset(); Meldunek("Motorówka z tendra wyłowiła cię i odwiozła na pokład."); });
        }
        if (klawisze && Input.IsActionJustPressed("wlaz") && zew.WlazObok(zew.M, Wzrok()) is { } we)
        {
            if (Math.Sqrt(vKlatki.X * vKlatki.X + vKlatki.Z * vKlatki.Z) > PozaSamolotem.PredkoscWlazu) Meldunek("Samolot płynie za szybko, nie dasz rady się chwycić.");
            else ZacznijPrzejscie(() =>
            {
                bool zWody = zew.S == PozaSamolotem.Stan.Plywa; if (zWody) OtworzWlaz(we);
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
    W3 Wzrok() => zew!.S == PozaSamolotem.Stan.Plywa ? W3.Zero : W(new Basis(Vector3.Up, ja.Yaw) * Vector3.Forward);

    string CzemuNieWyjdzie() => ostatniaTel is not { } t || t.Length < Tel.Ile ? "chwila…"
        : PozaSamolotem.Przeszkoda(t[Tel.NaWodzie] > 0.5f, Math.Sqrt(vKlatki.X * vKlatki.X + vKlatki.Z * vKlatki.Z), ((int)t[Tel.Kotwica] & 1) != 0, Math.Max(Math.Abs(t[Tel.Obr0]), Math.Abs(t[Tel.Obr1])));

    static string Duza(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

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
            if (postawa.S != PostawaZalogi.Stan.Stoi || hud.NaprawaOpis != "" || zew.WlazObok(W(ja.Poz), Wzrok()) is not { } w) return;
            string p = CzemuNieWyjdzie(); int bf = BliskiFotel();
            hud.Podpowiedz((p == "" ? $"E — wyjdź: {w.Nazwa}{(w.DoWody ? " (do wody)" : "")}" : $"{Duza(w.Nazwa)} — {p}") + (bf >= 0 ? $"   ·   F — {NazwyFoteli[bf]}" : ""));
            return;
        }
        var wl = zew.WlazObok(zew.M, Wzrok());
        string wej = wl != null ? $"E — wejdź: {wl.Nazwa}   ·   " : "";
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

    Vector3 OczyPoza() => ja.Poz + new Vector3(0, zew!.S == PozaSamolotem.Stan.Plywa ? (float)PozaSamolotem.OczyPlywaka : Oczy, 0);

    /// <summary>Pływak patrzy poziomo w świecie, nie przechyla się z samolotem.</summary>
    Basis KameraPlywaka() => new Basis(Vector3.Up, KursKlatki() + ja.Yaw) * new Basis(Vector3.Right, ja.Pitch);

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

    /// <summary>Awatar na zewnątrz: stoi / łowi (ręce z linką przed sobą) albo płynie kraulem, na miejscu utrzymuje się pionowo.</summary>
    void AwatarPoza(Node3D a, byte postawa, Vector3 poz, float yaw, float pitch)
    {
        if (ragdolle.Remove(a)) PrzywrocCzesci(a);
        var przed = a.Position; float dt = (float)GetProcessDeltaTime();
        if (postawa != PozaSamolotem.KodPlywa)
        {
            UstawAwatar(a, -1, poz, yaw, pitch, true);
            if (przed.DistanceTo(poz) < 2) a.Position = przed.Lerp(poz, 1 - Mathf.Exp(-14f * dt));
            KrokiAwatara(a, przed.DistanceTo(a.Position) < 2 ? przed.DistanceTo(a.Position) : 0);
            if (postawa is PozaSamolotem.KodLowi or PozaSamolotem.KodRyba)
                foreach (var (n, k) in new[] { ("Biodra/RekaP", 1.15f), ("Biodra/RekaL", 0.8f) })
                    if (a.GetNodeOrNull<Node3D>(n) is Node3D rk) rk.Rotation = new Vector3(k, 0, 0);
            return;
        }
        UstawAwatar(a, -1, Vector3.Zero, yaw, 0, true);
        var (faza, plynie) = plywacy.GetValueOrDefault(a);
        // głowa z poprzedniej klatki → prędkość pływaka; ciało kładzie się na wodzie, gdy płynie
        var glPrzed = glowy.GetValueOrDefault(a, poz);
        var gl = glPrzed.DistanceTo(poz) < 3 ? glPrzed.Lerp(poz, 1 - Mathf.Exp(-10f * dt)) : poz; glowy[a] = gl;
        float v = dt > 1e-5f ? new Vector2(gl.X - glPrzed.X, gl.Z - glPrzed.Z).Length() / dt : 0;
        plynie += (Mathf.Clamp(v / 0.7f, 0, 1) - plynie) * Mathf.Min(1, dt / 0.4f);
        faza = Mathf.Wrap(faza + dt * Mathf.Lerp(2.0f, 3.6f, plynie), 0, Mathf.Tau * 2);
        plywacy[a] = (faza, plynie);
        a.Basis = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, -Mathf.Lerp(0.25f, 1.35f, plynie));
        a.Position = gl + new Vector3(0, 0.10f, 0) - a.Basis * new Vector3(0, Oczy, 0);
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
    readonly Dictionary<Node3D, Vector3> glowy = new();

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

    /// <summary>Zrzuty: --poza=tryb,x,z,yaw,pitch[;…] (układ modelu, radiany; bez kotwicy). Tryby gracza: stoi, lowi, ryba, plywa — każdy
    /// z --zrzut=plik.png zapisuje plik_N.png; tryb „obok-…” na początku listy stawia drugiego człowieka (awatar).</summary>
    void PozaProba()
    {
        if (pozaTest == "" || czasGry < (DisplayServer.GetName() == "headless" ? 15 : Math.Max(0.5, czekaj - 1))) return;
        if (zrzut != "") hud.Visible = false;
        for (int i = 0; i < pozaObok.Count; i++)
        {
            if (i >= pozaObokA.Count) { var n = ZrobAwatar("Kowalski"); wnetrze.AddChild(n); pozaObokA.Add(n); }
            AwatarPoza(pozaObokA[i], pozaObok[i].Kod, pozaObok[i].Poz, pozaObok[i].Yaw, 0);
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
