// Rejs motorówką z mola do samolotu (droga i ruch: Sim/Rejs.cs). Każdy gracz płynie swoją łodzią i liczy ją sam; do innych idzie zwykła
// poza „stoi na lądzie” (postawa 16), a kto stoi na głębokiej wodzie, dostaje u nich pod nogi taką samą łódź. Bez zmian w sieci.
// ZGADNIĘTE: unoszenie dziobu w ślizgu, przechył w zakręcie, siła śladu na wodzie, głośność i ton silnika.
using System;
using System.Collections.Generic;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    Rejs? rejs;
    bool ePuszczone; double eTrzyma;        // E trzeba puścić po wejściu do łodzi, potem przytrzymane = pominięcie rejsu
    W3 odplywa; double odplywaKurs, odplywaV, odplywaT = -1;   // po wysadzeniu: łódź odchodzi od burty i wraca
    static readonly Vector3 MiejsceWLodzi = new(-0.55f, 0.14f, -0.55f);   // obok sternika, za wiatrochronem (układ łodzi, dziób w −X)
    const double CzasPominiecia = 0.8;

    /// <summary>Ułożenie łodzi na fali, wygładzone (jedna na łódź).</summary>
    sealed class LodzNaFali
    {
        bool jest; float y, wzdluz, bok;
        public Transform3D Krok(W3 p, double kurs, double v, double zwrot, Func<double, double, double> fala, float dt)
        {
            var f = Laguna.Kierunek(kurs); var s = BazaLadowa.Swiat(p);
            double h0 = fala(s.X + f.X * 3.4, s.Z + f.Z * 3.4), h1 = fala(s.X - f.X * 3.4, s.Z - f.Z * 3.4), h2 = fala(s.X - f.Z * 1.2, s.Z + f.X * 1.2), h3 = fala(s.X + f.Z * 1.2, s.Z - f.X * 1.2);   // dziób, rufa, prawa, lewa
            float slizg = (float)Jedn.Smooth(3, 10, v);
            float cy = (float)(h0 + h1 + h2 + h3) / 4 + 0.16f * slizg, cw = (float)Math.Atan((h0 - h1) / 6.8) * (1 - 0.35f * slizg) + 0.055f * slizg;
            float cb = (float)Math.Atan((h3 - h2) / 2.4) * 0.55f + (float)Math.Clamp(zwrot * v * 0.0011, -0.16, 0.16);   // na prawą burtę dodatni; pochyla się do środka zakrętu
            float k = jest ? 1 - Mathf.Exp(-dt / 0.16f) : 1; jest = true;
            y += (cy - y) * k; wzdluz += (cw - wzdluz) * k; bok += (cb - bok) * k;
            // model ma dziób w −X (kurs 270): najpierw przechył i przegłębienie w układzie łodzi, potem kurs
            var b = new Basis(Vector3.Up, (float)(-(kurs - 270) * Jedn.Deg)) * new Basis(Vector3.Back, -wzdluz) * new Basis(Vector3.Right, -bok);
            return new Transform3D(b, new Vector3((float)p.X, y, (float)p.Z));
        }
    }
    LodzNaFali mojaFala = new(); Transform3D pozaLodzi = Transform3D.Identity;

    /// <summary>Środek łodzi przy lewym włazie burtowym i dziób samolotu, w układzie bazy.</summary>
    (W3 Cel, double Kurs) CelRejsu()
    {
        var w = zew!.Wlazy.Find(x => x.DoWody)!; double zn = Math.Sign(w.Zewn.X);
        var r = RamaKlatki(); var c = BazaLadowa.Lokalnie(r.Swiat(w.Zewn + new W3(zn * Rejs.Obok, 0, 0))); c.Y = 0;
        return (c, -KursKlatki() / Jedn.Deg);
    }

    /// <summary>Samolot nie stoi już tam, dokąd płynie łódź: ruszył, odleciał albo host przeniósł go gdzie indziej.</summary>
    bool SamolotOdplynal(W3 cel) => Math.Sqrt(vKlatki.X * vKlatki.X + vKlatki.Z * vKlatki.Z) > 3 || (cel - rejsCel).Dl > 120;
    W3 rejsCel;

    /// <summary>E przy motorówce: odbicie od mola. true = klawisz obsłużony.</summary>
    bool WejdzDoLodzi()
    {
        if (!naBazie || rejs != null || zew is not { S: PozaSamolotem.Stan.NaLadzie } || odprawaPoLocie || !BazaLadowa.PrzyLodzi(zew.Swiat)) return false;   // po locie najpierw omówienie
        ZacznijPrzejscie(() =>
        {
            var (c, k) = CelRejsu();
            // samolot daleko od bazy (host zaczął w samolocie) albo już w ruchu: krótko, jak dawniej
            if ((c - BazaLadowa.Lodz).Dl > 4500 || SamolotRuszyl()) { NaPoklad("Motorówka dobiła do samolotu. Wchodzisz włazem burtowym."); return; }
            rejs = new Rejs(Sim.Pogoda.WiatrZ, c, k); rejsCel = c; ePuszczone = false; eTrzyma = 0; odplywaT = -1; mojaFala = new();
            zdanieNr = -1; PokazNapis("");
            ja.Yaw = Mathf.Wrap((float)(-rejs.Kurs * Jedn.Deg) - KursKlatki(), -Mathf.Pi, Mathf.Pi); ja.Pitch = 0;
        });
        return true;
    }
    bool SamolotRuszyl() => Math.Sqrt(vKlatki.X * vKlatki.X + vKlatki.Z * vKlatki.Z) > 3;

    void NaPoklad(string meldunek)
    {
        if (rejs is { } r && r.Zostalo < 60) { odplywa = r.Poz; odplywaKurs = r.Kurs; odplywaV = 0; odplywaT = 0; } else wyspy.Budynki.LodzPoza = null;
        rejs = null; naBazie = false; zdanieNr = -1; PokazNapis("");
        PozaReset(); ja.Yaw = ja.Pitch = 0;
        if (fotelPoBazie) { fotelPoBazie = false; startFotel = true; }
        Meldunek(meldunek);
    }

    /// <summary>Co klatkę z KrokPoza; true = gracz stoi w łodzi, zwykłe chodzenie nie działa.</summary>
    bool KrokRejsu(double dt, bool klawisze)
    {
        if (rejs == null) return false;
        var (cel, kursSam) = CelRejsu();
        if (rejs.Powrot) { if (!SamolotOdplynal(cel)) rejs.UstawCel(cel, kursSam); }   // z powrotem: samolot liczy się tylko przy odbijaniu od burty
        else if (rejsUjecia == "" && SamolotOdplynal(cel))
        {
            if (przejscieT < 0) ZacznijPrzejscie(() => NaPoklad("Samolot rusza. Motorówka podwiozła cię pod burtę i wskakujesz w ostatniej chwili."));
        }
        else rejs.UstawCel(cel, kursSam);
        double k0 = rejs.Kurs;
        if (rejsUjecia == "") rejs.Krok(dt, PrzedDziobem() ? 0 : Rejs.Przelotowa); else KrokUjecRejsu();
        float obrot = Mathf.Wrap((float)((rejs.Kurs - k0) * Jedn.Deg), -Mathf.Pi, Mathf.Pi); ja.Yaw = Mathf.Wrap(ja.Yaw - obrot, -Mathf.Pi, Mathf.Pi);   // patrzy tak samo względem łodzi
        pozaLodzi = mojaFala.Krok(rejs.Poz, rejs.Kurs, rejs.V, rejs.Zwrot, Fala, (float)dt);
        wyspy.Budynki.LodzPoza = pozaLodzi;
        zew!.Wioz(BazaLadowa.Swiat(W(pozaLodzi * MiejsceWLodzi)), RamaKlatki());
        if (!rejs.Powrot && rejs.Zostalo < 25 && zew.Wlazy.Find(x => x.DoWody) is { } wl) OtworzWlaz(wl);   // załoga otwiera właz, gdy łódź podchodzi
        if (!klawisze) { eTrzyma = 0; return true; }
        bool e = Input.IsActionPressed("wlaz"); if (!e) ePuszczone = true;
        if (rejs.Doplynal) { if (e && ePuszczone) ZacznijPrzejscie(() => { if (rejs is { Powrot: true }) NaPomost("Jesteś w bazie. Idź ścieżką do baraku odpraw, oficer czeka."); else NaPoklad("Jesteś na pokładzie. Motorówka wraca do mola."); }); }
        else
        {
            eTrzyma = e && ePuszczone ? eTrzyma + dt : 0;
            if (eTrzyma > CzasPominiecia) { eTrzyma = 0; ZacznijPrzejscie(() => { if (rejs is { Powrot: true }) NaPomost("Motorówka dowiozła cię do mola. Idź ścieżką do baraku odpraw, oficer czeka."); else NaPoklad("Motorówka dobiła do samolotu. Wchodzisz włazem burtowym."); }); }
        }
        return true;
    }

    string PodpowiedzRejsu()
    {
        if (rejs!.Powrot && rejs.Doplynal) return "E — wysiądź na pomost";
        if (rejs.Doplynal) return "E — wejdź na pokład włazem burtowym";
        if (PrzedDziobem()) return "Sternik czeka, aż odpłynie łódź przed wami   ·   E (przytrzymaj) — pomiń rejs";
        return $"{(rejs.Powrot ? "Do mola" : "Do samolotu")} {rejs.Zostalo:F0} m   ·   mysz — rozglądaj się   ·   E (przytrzymaj) — pomiń rejs";
    }

    // ---------------- obraz ----------------

    /// <summary>Obraz pochyla się z łodzią, ale słabiej niż ona (oczy trzymają horyzont).</summary>
    Basis PrzechylLodzi()
    {
        bool wTratwie = zew is { S: PozaSamolotem.Stan.Tratwa };
        if (rejs == null && !wTratwie || Ustawienia.D.KomfortKamery) return Basis.Identity;
        var g = (wTratwie ? tratwaB : pozaLodzi.Basis).Y; return new Basis(new Quaternion(Vector3.Up, Vector3.Up.Lerp(g, 0.45f).Normalized()));
    }

    /// <summary>Ślad na wodzie od łodzi zamiast od stojącego samolotu; false = nie ma rejsu.</summary>
    bool SladLodzi(double czas)
    {
        W3 p; double kurs, v;
        if (rejs != null) (p, kurs, v) = (rejs.Poz, rejs.Kurs, rejs.V);
        else if (podjazd is { V: > 0.3 }) (p, kurs, v) = (podjazd.Poz, podjazd.Kurs, podjazd.V);
        else if (odplywaT >= 0) (p, kurs, v) = (odplywa, odplywaKurs, odplywaV);
        else return false;
        var f = Laguna.Kierunek(kurs); p = BazaLadowa.Swiat(p);
        if (rejsUjecia != "") czas = ujCzas;
        int Lodz(double vw, SladWody.Cialo[] c)
        {
            c[0] = new SladWody.Cialo
            {
                Przod = p + f * (3.6 - 1.0 * Jedn.Smooth(3, 10, vw)), Tyl = p - f * 4.4, Pol = 1.0f, Fala = (float)(0.28 * Jedn.Smooth(1, 6, vw)),
                Piana = (float)(0.35 * Jedn.Smooth(1, 4, vw) + 0.5 * Jedn.Smooth(4, 10, vw)), Bryzg = (float)(2.4 * Jedn.Smooth(4, 10, vw)),
            };
            return 1;
        }
        if (!swiat.UstawSlad(Lodz, p, f * v, f, czas)) swiat.UstawKilwater(p - f * 3, v, true, czas, f * -1);
        return true;
    }

    /// <summary>Łódź, która wysadziła gracza: odchodzi w lewo od burty, bierze kurs na bazę i po ok. minucie znika z oczu.</summary>
    void KrokOdplywania(float dt)
    {
        if (odplywaT < 0) return;
        odplywaT += dt;
        double doBazy = Math.Atan2(BazaLadowa.Lodz.X - odplywa.X, -(BazaLadowa.Lodz.Z - odplywa.Z)) / Jedn.Deg, zwrot = 0;
        if (odplywaT > 3)
        {
            double r = doBazy - odplywaKurs; r -= 360 * Math.Round(r / 360); if (odplywaT < 12 && r > 0) r -= 360;   // najpierw zawsze w lewo, od samolotu
            zwrot = Math.Clamp(r, -14, 14);
        }
        odplywaV = Math.Min(odplywaV + 0.8 * dt, odplywaT < 14 ? 5 : Rejs.Przelotowa); odplywaKurs += zwrot * dt; odplywa += Laguna.Kierunek(odplywaKurs) * (odplywaV * dt);
        if (odplywaT > 75) { odplywaT = -1; wyspy.Budynki.LodzPoza = null; return; }
        wyspy.Budynki.LodzPoza = mojaFala.Krok(odplywa, odplywaKurs, odplywaV, zwrot, Fala, dt);
    }

    // ---------------- łodzie innych graczy ----------------
    sealed class LodzGracza { public Node3D W = null!; public W3 Poz; public double Kurs = 270, V; public readonly LodzNaFali Fala = new(); }
    readonly Dictionary<long, LodzGracza> lodzie = new();

    /// <summary>Stopy (świat) na wysokości pokładu łodzi tam, gdzie nie ma po czym chodzić.</summary>
    bool NaLodzi(W3 s) => BazaLadowa.Jest && (BazaLadowa.Wysokosc(s.X, s.Z, s.Y) ?? -9) < Math.Min(-0.2, s.Y - 0.25) && s.Y - Fala(s.X, s.Z) is > -0.5 and < 1.2;

    /// <summary>Tuż przed dziobem płynie albo stoi łódź innego gracza (przy molo pierwszeństwo ma niższy numer).</summary>
    bool PrzedDziobem()
    {
        var f = Laguna.Kierunek(rejs!.Kurs);
        foreach (var (id, l) in lodzie)
        {
            if (Math.Cos((l.Kurs - rejs.Kurs) * Jedn.Deg) < -0.3) continue;   // płynie z przeciwka: mijają się, zamiast czekać na siebie
            var d = l.Poz - rejs.Poz; d.Y = 0; double o = d.Dl, przod = d.X * f.X + d.Z * f.Z;
            if (o < 24 && (przod > 4 || o < 6 && id < siec.MojeId)) return true;
        }
        return false;
    }

    void LodzieInnych(float dt)
    {
        KrokOdplywania(dt);
        DzwiekLodzi(dt);
        foreach (var g in siec.Gracze.Values)
        {
            bool jest = g.Id != siec.MojeId && g.Fotel < 0 && g.Postawa == PozaSamolotem.KodLad && awatary.TryGetValue(g.Id, out var a) && skoczkowie.TryGetValue(a, out var s) && NaLodzi(s);
            if (!jest) { if (lodzie.Remove(g.Id, out var stara)) stara.W.QueueFree(); continue; }
            var stopy = skoczkowie[awatary[g.Id]];
            if (!lodzie.TryGetValue(g.Id, out var l))
            {
                if (wyspy.Budynki.KopiaLodzi() is not { } w) return;
                lodzie[g.Id] = l = new LodzGracza { W = w, Poz = BazaLadowa.Lokalnie(stopy) };
                if (rejsProba) GD.Print($"PROBA_REJSU widzę łódź gracza {g.Nazwa} w {l.Poz.X:F0}; {l.Poz.Z:F0}");
            }
            var b = new Basis(Vector3.Up, (float)(-(l.Kurs - 270) * Jedn.Deg)); var p = BazaLadowa.Lokalnie(stopy) - W(b * MiejsceWLodzi); p.Y = 0;
            var ruch = p - l.Poz; ruch.Y = 0; double k0 = l.Kurs;
            if (dt > 1e-4) l.V += (ruch.Dl / dt - l.V) * Math.Min(1, dt * 3);
            if (l.V > 0.6 && ruch.Dl > 1e-4) { double r = Math.Atan2(ruch.X, -ruch.Z) / Jedn.Deg - l.Kurs; r -= 360 * Math.Round(r / 360); l.Kurs += r * Math.Min(1, dt * 2.5); }
            l.Poz = p; l.W.Transform = l.Fala.Krok(p, l.Kurs, l.V, dt > 1e-4 ? (l.Kurs - k0) / dt : 0, Fala, dt);
            if (l.W.GetNodeOrNull<Node3D>("Sternik") is { } st) wyspy.Budynki.Sternik(st, (float)czasGry);
        }
        foreach (long id in new List<long>(lodzie.Keys)) if (!siec.Gracze.ContainsKey(id)) { lodzie[id].W.QueueFree(); lodzie.Remove(id); }
    }

    // ---------------- dźwięk ----------------
    AudioStreamPlayer3D? silnikLodzi; float tonLodzi = 0.7f;

    /// <summary>Silnik motorówki: przy molo na wolnych obrotach, w rejsie wg prędkości.</summary>
    void DzwiekLodzi(float dt)
    {
        if (wyspy.Budynki.Lodz is not { } w) return;
        if (silnikLodzi == null)
        {
            if (Dzwiek.Petla("lodz_silnik") is not { } s) return;
            silnikLodzi = new AudioStreamPlayer3D { Stream = s, Bus = Ustawienia.SzynaEfekty, Position = new Vector3(1.6f, 0.6f, 0), UnitSize = 4, MaxDistance = 350, VolumeDb = -60 };
            w.AddChild(silnikLodzi);
        }
        bool gra = naBazie || odplywaT >= 0 || podjazd != null; double v = rejs?.V ?? podjazd?.V ?? (odplywaT >= 0 ? odplywaV : 0);
        if (gra && !silnikLodzi.Playing) silnikLodzi.Play(); else if (!gra && silnikLodzi.Playing) silnikLodzi.Stop();
        float n = (float)Math.Clamp(v / Rejs.Przelotowa, 0, 1); tonLodzi += (0.62f + 0.48f * n - tonLodzi) * Math.Min(1, dt * 1.5f);
        silnikLodzi.PitchScale = tonLodzi; silnikLodzi.VolumeDb = -13 + 9 * n;
    }

    // ---------------- zrzuty ----------------
    string rejsUjecia = ""; bool rejsUjPowrot; int rejsUjNr = -1, rejsUjKl; double ujCzas;
    const int KlatekUjecia = 14;
    const double KrokUjecia = 0.45;       // s na klatkę

    /// <summary>Zrzuty: --rejs_ujecia=metr,odchylenie,pochylenie;… (metr drogi albo −ile do końca, stopnie względem dziobu) → plik_N.png.
    /// Przed każdym zrzutem łódź przepływa kilka sekund, żeby był ślad na wodzie.</summary>
    void KrokUjecRejsu()
    {
        var l = rejsUjecia.Split(';'); double[] P(int i) => Array.ConvertAll(l[i].Split(','), x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture));
        if (rejsUjNr < 0) { rejsUjNr = 0; rejsUjKl = 0; }
        else if (++rejsUjKl > KlatekUjecia + 2)
        {
            GetViewport().GetTexture().GetImage().SavePng(zrzut.Replace(".png", $"_{rejsUjNr}.png")); GD.Print($"UJECIE_REJSU {rejsUjNr} s={rejs!.S:F0}/{rejs.Dlugosc:F0} v={rejs.V:F1}"); rejsUjKl = 0;
            if (++rejsUjNr >= l.Length) { GD.Print("ZRZUT rejs koniec"); rejsUjNr = 0; GetTree().Quit(); return; }
        }
        var p = P(rejsUjNr); double cel = p[0] < 0 ? rejs!.Dlugosc + p[0] : p[0];
        if (rejsUjKl == 0)
        {   // cofnięcie o tyle, żeby po tych krokach stanąć w zadanym miejscu
            double a = 0, b = cel; for (int i = 0; i < 18; i++) { double m = (a + b) / 2; rejs!.Przeskocz(m); for (int k = 0; k < KlatekUjecia; k++) rejs.Krok(KrokUjecia); if (rejs.S < cel) a = m; else b = m; }
            rejs!.Przeskocz(a); mojaFala = new(); ujCzas += 1000;
        }
        else if (rejsUjKl <= KlatekUjecia) { rejs!.Krok(KrokUjecia); ujCzas += KrokUjecia; }
        ja.Yaw = Mathf.Wrap((float)(-(rejs!.Kurs + p[1]) * Jedn.Deg) - KursKlatki(), -Mathf.Pi, Mathf.Pi); ja.Pitch = (float)(p[2] * Jedn.Deg);
    }

    void RejsUjeciaStart()
    {
        if (rejsUjecia == "" || rejs != null || !naBazie || czasGry < czekaj || !wyspy.Gotowe) return;
        var (c, k) = CelRejsu(); rejs = new Rejs(Sim.Pogoda.WiatrZ, c, k, rejsUjPowrot); rejsCel = c;
        GD.Print($"REJS {rejs.Dlugosc:F0} m, wiatr {Sim.Pogoda.WiatrZ:F0}, samolot {pozKlatki.X:F0}; {pozKlatki.Z:F0}");
    }

    // ---------------- próba całej drogi: --rejs_proba (E przy łodzi, rejs do końca, E przy włazie), razem z --time-scale 8 ----------------
    bool rejsProba; int probaEtap; double probaT;
    void KrokProbyRejsu(double dt)
    {
        if (!rejsProba || !naBazie && probaEtap == 0) return;
        void E() { if ((probaT += dt) > 1.5) { Input.ActionPress("wlaz"); probaT = 0; } else Input.ActionRelease("wlaz"); }
        switch (probaEtap)
        {
            case 0: if (czasGry > 3) { zew!.PostawNaLadzie(BazaLadowa.Swiat(new W3(-19, 0.95, 63)), RamaKlatki()); probaEtap = 1; } break;
            case 1: E(); if (rejs != null) { GD.Print($"PROBA_REJSU w łodzi, droga {rejs.Dlugosc:F0} m"); probaEtap = 2; probaT = 0; } break;
            case 2: Input.ActionRelease("wlaz"); if (rejs == null) { GD.Print("PROBA_REJSU przerwany"); GetTree().Quit(1); } else if (rejs.Doplynal) { var w = zew!.WlazObok(zew.M); GD.Print($"PROBA_REJSU przy włazie, stopy w układzie samolotu {zew.M.X:F2}; {zew.M.Y:F2}; {zew.M.Z:F2}, właz {w?.Nazwa}"); probaEtap = 3; } break;
            case 3: E(); if (!NaZewnatrz) { GD.Print($"PROBA_REJSU na pokładzie {ja.Poz.X:F2}; {ja.Poz.Y:F2}; {ja.Poz.Z:F2}, baza {naBazie}, właz {sys.K.Poz(Kabina.I("WLAZ_BURTA_L"))}"); probaEtap = 4; probaT = 0; Input.ActionRelease("wlaz"); } break;
            case 4: if ((probaT += dt) > 85) { GD.Print($"PROBA_REJSU koniec, łódź przy molo {wyspy.Budynki.LodzPoza == null}, na zewnątrz {NaZewnatrz}"); GetTree().Quit(); } break;
        }
    }
}
