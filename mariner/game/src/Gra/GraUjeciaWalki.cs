// Ujęcia efektów walki do porównań „przed/po” (narzędzie, nie rozgrywka): jedno uruchomienie robi całą listę zrzutów.
// Flaga --ujecia_walki=plik.txt (razem z --solo --start=powietrze i silnikowym --fixed-fps 30). Wiersz pliku:
//   czas nazwa klucz=wartość …     czas = najwcześniejsza sekunda gry; zapis do katalogu pliku jako nazwa.png
//   kamera=oczy|zewn|wrog  orbita=yaw,pitch,odl  cel=x,y,z (punkt modelu)  stanowisko=turret_dorsal  patrz=yaw,pitch (od osi fotela)
//   rece=yaw,pitch  w wieżyczce: Alt trzymany, lufy stoją w tym kierunku, patrz= dotyczy samego wzroku
//   kabina=ID:wartość,…  przełączniki trzymane w czasie ujęcia
//   klik=ID:wartość,…  te same elementy ruszone raz ręką gracza, na początku ujęcia (UstawElement)
//   zaciecie=lewa,prawa[,stan]  raz, km wieżyczki gracza: 0 sprawny, 1 niewypał, 2 łuska; stan = numer StanKm
//   lornetka=1  przez lornetkę (bez fov=)
//   fov=40  pora=22 (godzina)  ogien=0|1  klatki=2 (tyle kolejnych klatek)
//   zero=x,y,z[,odchylenie°]  pierwszy Zero leci w szyku w tym miejscu (m od naszego środka masy: + w prawo, w górę, do tyłu)
//   zero_fl=8  jego flagi (1 dymi, 2 pali się, 4 spada, 8 strzela, 16 paliwo)  wpadl=1  Zero wpada do wody 150 m przed nami
//   traf=1  nasze pociski trafiają Zero w tym miejscu (sam obraz, co klatkę jedno trafienie)
//   wybuch=rodzaj,x,z[,ile]  wybuch uzbrojenia (Systemy.Wyb…) tyle m w prawo i do tyłu od samolotu; ile = liczba naraz
//   woda=rodzaj,x,z  seria pocisków (Pocisk.Rodzaj) w wodę tyle m w prawo i do tyłu od samolotu   stoj=x,y,z  gracz stoi w tym miejscu modelu
//   nas=x,y,z,kx,ky,kz,rodzaj[,co]  pociski Zero trafiają nasze poszycie przy tym punkcie modelu, lecąc w kierunku k (co 3. albo co „co” klatek; rodzaj 1–5 = RodzajBroni)
//   stal=x,y,z  nasze pociski trafiają w burtę okrętu w tym miejscu (jego układ: x prawa burta, −z dziób; sam obraz, co 3. klatkę)
//   okret=x,z,kurs°  okręt-cel stoi w tym miejscu względem wybuchu (świat)   tonie=0..1  jego zanurzenie
//   swiat=x,y,z,kurs°,pochylenie°  kamera stoi w świecie, x i z względem wybuchu, y nad morzem
//   dolot=m,stopy[,bok°[,s]]  s (domyślnie 6) przed ujęciem samolot staje tyle m od okrętu, kursem na niego (bok = odchylenie kursu)
//   rozprysk=x,y,z  granat 127 mm okrętu pęka 1,5 s przed ujęciem tyle m w prawo, w górę i do tyłu od samolotu (kolejne trójki = kolejne granaty, co czwarty zapalający)
//   mokro=0..1[,szron]  woda (i szron) na szybach trzymane na tej wartości, dopóki trwa ujęcie
//   chlust=wiek[,siła[,strona]]  płat wody na szybach zatrzymany w tym wieku (s od dolotu)
//   piorun=m,stopnie[,typ[,nr]]  w pogodzie „burza”: wyładowanie stoi w szczycie błysku tyle m od kamery, stopnie w prawo od kursu
//       (typ 0 do wody, 1 pod chmurą, 2 w chmurze; nr = inny kształt)
//   lot=stopy[,węzły]  1 s przed ujęciem samolot leci na tej wysokości (w burzy podstawa chmur jest na 300 m: wyżej nie pada)
//   urwij=cale,silnik_p,…  0,5 s przed ujęciem odpadają te części (Gra.UrwijCzesci); lot= tuż przed tym naprawia samolot
//   ulewa=1  razem z lot=: w najbliższym miejscu, gdzie mocno pada
//   front=cel,postep  zmiana pogody z układu startowego w „cel” (0–3) zatrzymana na tym postępie 0..1 (Pogoda.ProbaFrontu); kurs samolotu: na front
//   osmol=0..1[,0..1]  osmolenie lewej i prawej osłony silnika (Systemy.Osmolenie)   osl_dziury=ile  tyle wyrw 20 mm w lewej osłonie od strony kadłuba (ujemne: od zewnątrz)
//   trafienia=x,y,z,kx,ky,kz,rodzaj[,…]  pojedyncze trafienia w podanych punktach modelu, lecące w kierunku k (raz, bez losowania; kolejne siódemki = kolejne pociski)
//   smugi=4  ujęcie czeka, aż leci tyle smug (najwyżej 8 s)
//   na_okret=stopnie_w_górę  pilot patrzy na okręt      okret_kam=x,y,z,kurs°,pochylenie°  kamera przy okręcie (jego układ: x prawa burta, −z dziób)
//   uszk=ID:życie[:z][;…]  uszkodzone instalacje (Systemy.Instalacje)   pozar=miejsce,siła   gasnica=1  gracz gasi   naprawa=ID,etap[,ile[,x,y]]  naprawa z bliska (GraNaprawa.cs)
//   pozar_sil=l,p  pożar lewego i prawego silnika 0..1 trzymany na tej wartości
//   zbiornik=k  25 mm w dno zbiornika k (Systemy.DaneZbiornikow)   pozar_sk=l,p  ogień zbiornika w lewym i prawym skrzydle 0..1
//   zegary=maska  rozbite zegary tablicy mechanika (Systemy.RozbiteZegary)
// Między ujęciami scena 3D nie jest rysowana (na karcie programowej klatka trwa sekundy), symulacja i cząstki liczą się dalej.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    sealed record Ujecie(double Czas, string Nazwa, Dictionary<string, string> P);
    readonly Queue<Ujecie> ujeciaW = new();
    string ujeciaKatalog = ""; int ujecieKlatkaW;
    static readonly int UjecieRozgrzewka = int.TryParse(System.Environment.GetEnvironmentVariable("UJECIE_ROZGRZEWKA"), out int ur) ? ur : 10;   // klatki 3D przed zapisem (ekspozycja, chmury i SSAO zbierają się z kilku klatek)

    void WczytajUjeciaWalki()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (!a.StartsWith("--ujecia_walki=")) continue;
            ujeciaKatalog = Path.GetDirectoryName(Path.GetFullPath(a["--ujecia_walki=".Length..]))!;
            foreach (var l in File.ReadAllLines(a["--ujecia_walki=".Length..]))
            {
                var p = l.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 2 || p[0].StartsWith('#')) continue;
                ujeciaW.Enqueue(new(double.Parse(p[0], CultureInfo.InvariantCulture), p[1], p[2..].Select(x => x.Split('=', 2)).ToDictionary(x => x[0], x => x[1])));
            }
        }
    }

    static float[] Liczby(string s) => s.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();

    Ujecie? ujecieFrontOst, ujecieKmOst;
    void KrokUjecWalki()
    {
        if (ujeciaKatalog == "") return;
        if (ujeciaW.Count == 0) { GD.Print("UJECIA KONIEC"); ujeciaKatalog = ""; GetTree().Quit(); return; }
        var u = ujeciaW.Peek();
        if (u.P.TryGetValue("patrz", out var pa)) { var v = Liczby(pa); ja.Yaw = v[0] + (MojFotel() is int mf && mf >= 0 ? KierFoteli[mf] : 0); ja.Pitch = v[1]; }   // od razu, żeby broń zdążyła się obrócić
        if (u.P.TryGetValue("rece", out var rc) && MojaWieza() != null) { var v = Liczby(rc); receUjecie = (v[0] + KierFoteli[MojFotel()], v[1]); } else receUjecie = null;   // Alt: lufy (yaw,pitch od osi fotela) stoją, wzrok = patrz
        if (u.P.TryGetValue("kabina", out var kbn)) foreach (var kv in kbn.Split(',')) { var x = kv.Split(':'); sys.K.Ustaw(Kabina.I(x[0]), float.Parse(x[1], CultureInfo.InvariantCulture)); }   // jak --kabina=, ale po wyjściu bota ze stanowiska
        if (u != ujecieKmOst && MojaWieza() is { } zw && strz.St.TryGetValue(zw, out var zkm) && zkm.Moja && !zkm.Bot
            && (!u.P.TryGetValue("stanowisko", out var zst) || BronStanowiska.GetValueOrDefault(zst) == zw))   // dopiero gdy gracz naprawdę siedzi
        {
            ujecieKmOst = u;
            if (u.P.TryGetValue("zaciecie", out var zc))
            { var v = Liczby(zc); zkm.Km.Zaciecia[1] = (Zaciecie)(int)v[0]; zkm.Km.Zaciecia[0] = (Zaciecie)(int)v[1]; zkm.Km.Stan = v.Length > 2 ? (StanKm)(int)v[2] : StanKm.Gotowy; }
            if (u.P.TryGetValue("klik", out var kl)) foreach (var kv in kl.Split(',')) { var x = kv.Split(':'); UstawElement(Kabina.I(x[0]), float.Parse(x[1], CultureInfo.InvariantCulture)); }
        }
        if (u.P.TryGetValue("mokro", out var mk)) { var v = Liczby(mk); sys.Mokro = v[0]; sys.Szron = v.Length > 1 ? v[1] : 0; }
        if (u.P.TryGetValue("osmol", out var osm)) { var v = Liczby(osm); sys.Osmolenie[0] = v[0]; sys.Osmolenie[1] = v.Length > 1 ? v[1] : v[0]; }
        if (u.P.TryGetValue("pozar_sil", out var ps)) { var v = Liczby(ps); for (int i = 0; i < 2; i++) sys.PozarSilnika[i] = v[i]; }
        if (u.P.TryGetValue("osl_dziury", out var od) && u != ujecieOslOst)
        {
            ujecieOslOst = u;
            int wyrw = int.Parse(od), st = Math.Sign(wyrw);
            for (int i = 0; i < Math.Abs(wyrw); i++) sys.NoweTrafienia.Add((new W3(-3.594 + 0.85 * st, 4.35 + 0.22 * (i % 3), 6.4 + 0.5 * (i * 0.37 % 1)), new W3(-st, -0.15, -0.2).Norm(), RodzajBroni.Dzialko20));
        }
        if (u.P.TryGetValue("trafienia", out var tp) && u != ujecieTrafOst)
        {
            ujecieTrafOst = u; var v = Liczby(tp);
            for (int i = 0; i + 6 < v.Length; i += 7) sys.NoweTrafienia.Add((new W3(v[i], v[i + 1], v[i + 2]), new W3(v[i + 3], v[i + 4], v[i + 5]).Norm(), (RodzajBroni)(int)v[i + 6]));
        }
        if (u.P.TryGetValue("zegary", out var zg)) sys.RozbiteZegary = int.Parse(zg);
        AwarieUjecia(u.P, u != ujecieAwarieOst); ujecieAwarieOst = u;
        swiat.PiorunProba = null;
        if (u.P.TryGetValue("piorun", out var pio))
        {
            var v = Liczby(pio); var nos = sim.Q.Obroc(new W3(0, 0, -1));
            swiat.PiorunProba = new((v.Length > 3 ? (int)v[3] : 1) + 1000 * u.Nazwa.Length, v[0], Math.Atan2(nos.X, -nos.Z) + v[1] * Jedn.Deg, (Sim.Pogoda.TypPioruna)(v.Length > 2 ? (int)v[2] : 0));
        }
        chlustProba = null;
        if (u.P.TryGetValue("chlust", out var ch)) { var v = Liczby(ch); chlustProba = v[0]; chlusty[0] = new Vector4(v[0], v.Length > 1 ? v[1] : 0.8f, 7.3f, v.Length > 2 ? v[2] : 0); }
        if (u.P.TryGetValue("lot", out var lo) && u != ujecieLotOst && czasGry >= u.Czas - 1)
        {
            ujecieLotOst = u; var v = Liczby(lo);
            double lx = sim.Poz.X, lz = sim.Poz.Z;
            if (u.P.ContainsKey("ulewa"))
                for (int i = 0; i < 1200 && Sim.Pogoda.Deszcz(lx, lz, czasGry) < 0.9; i++) { double a = i * 2.4, r = 400 * Math.Sqrt(i); lx = sim.Poz.X + r * Math.Cos(a); lz = sim.Poz.Z + r * Math.Sin(a); }
            sim.UstawWPowietrzu(new W3(lx, v[0] * Jedn.Ft, lz), Sim.Pogoda.WiatrZ * Jedn.Deg, v.Length > 1 ? v[1] : 140); prevPoz = sim.Poz; prevQ = sim.Q;
        }
        if (u.P.TryGetValue("urwij", out var ur) && u != ujecieUrwijOst && czasGry >= u.Czas - 0.5) { ujecieUrwijOst = u; UrwijCzesci(ur); }
        if (u.P.TryGetValue("front", out var fr))
        {
            var v = Liczby(fr);
            Sim.Pogoda.ProbaFrontu((RodzajPogody)(int)v[0], v[1], sim.Poz.X, sim.Poz.Z);
            if (Math.Abs(Ocean.Stan - Sim.Pogoda.Morze) > 0.001) Ocean.UstawStan(Sim.Pogoda.Morze);
            if (u != ujecieFrontOst) { ujecieFrontOst = u; sim.UstawWPowietrzu(sim.Poz, Sim.Pogoda.FrontSkad * Jedn.Deg, 140); prevPoz = sim.Poz; prevQ = sim.Q; }
        }
        if (u.P.TryGetValue("stoj", out var stj)) { var v = Liczby(stj); ja.Poz = new Vector3(v[0], v[1], v[2]); }
        if (u.P.TryGetValue("dolot", out var dl) && u != ujecieDolotOst && Liczby(dl) is var v0 && czasGry >= u.Czas - (v0.Length > 3 ? v0[3] : 6))
        {   // zawsze od zachodu, jak --przy_celu
            ujecieDolotOst = u; var v = v0;
            sim.UstawWPowietrzu(new W3(sys.Misja.CelX - v[0], v[1] * Jedn.Ft, sys.Misja.CelZ), (90 + (v.Length > 2 ? v[2] : 0)) * Jedn.Deg, 140); prevPoz = sim.Poz; prevQ = sim.Q;
        }
        if (u.P.TryGetValue("na_okret", out var no))
        {
            var w = sim.Q.OdwrocObroc(new W3(sys.Misja.CelX, 8, sys.Misja.CelZ) - sim.Poz);
            ja.Yaw = (float)Math.Atan2(-w.X, -w.Z) + (MojFotel() is int nf && nf >= 0 ? KierFoteli[nf] : 0);
            ja.Pitch = (float)Math.Atan2(w.Y, Math.Sqrt(w.X * w.X + w.Z * w.Z)) + Mathf.DegToRad(Liczby(no)[0]);
        }
        if (ujecieKlatkaW == 0)
        {
            GetViewport().Disable3D = true;
            if (u.P.TryGetValue("ogien", out var og)) ogienTest = og == "1";
            if (u.P.TryGetValue("stanowisko", out var st) && siec.Gracze.ContainsKey(siec.MojeId)) { int f = KluczeFoteli.IndexOf(st); if (f >= 0 && MojFotel() != f) siec.ProsbaOFotel(f); }
            if (czasGry < u.Czas) return;
            if (u.P.TryGetValue("smugi", out var ms) && strz.Smug < int.Parse(ms) && czasGry < u.Czas + 8) return;
            string kam = u.P.GetValueOrDefault("kamera", "oczy");
            kameraZewn = kam != "oczy"; kameraWrog = kam == "wrog"; orbitaCel = null;
            if (u.P.TryGetValue("orbita", out var o)) { var v = Liczby(o); (orbitaYaw, orbitaPitch, orbitaOdl) = (v[0], v[1], v[2]); }
            if (u.P.TryGetValue("cel", out var c)) { var v = Liczby(c); orbitaCel = new W3(v[0], v[1], v[2]); }
            if (u.P.TryGetValue("pora", out var g)) sys.Zegar = double.Parse(g, CultureInfo.InvariantCulture) * 3600;
            lornetkaZrzut = u.P.ContainsKey("lornetka") ? true : null; if (lornetkaZrzut == null) lornetka = false;
            fovZrzutu = u.P.TryGetValue("fov", out var fo) ? Liczby(fo)[0] : 0;
            GetViewport().Disable3D = false;
        }
        kameraSwiat.Clear(); kameraSwiatNr = 0;   // co klatkę: miejsce wybuchu ustala się dopiero w pierwszej klatce ujęcia
        if (u.P.TryGetValue("swiat", out var sw)) { var v = Liczby(sw); kameraSwiat.Add(new double[] { v[0] + ujecieWybuch.X, v[1], v[2] + ujecieWybuch.Z, v[3], v[4] }); }
        if (u.P.TryGetValue("okret_kam", out var ok2))
        {
            var v = Liczby(ok2); double k0 = sys.Misja.CelKursDeg * Jedn.Deg, c = Math.Cos(k0), si = Math.Sin(k0);
            kameraSwiat.Add(new double[] { sys.Misja.CelX + v[0] * c - v[2] * si, v[1], sys.Misja.CelZ + v[0] * si + v[2] * c, sys.Misja.CelKursDeg + v[3], v[4] });
        }
        int ile = u.P.TryGetValue("klatki", out var k) ? int.Parse(k) : 1, nr = ++ujecieKlatkaW - UjecieRozgrzewka;
        if (nr < 1) return;
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(ujeciaKatalog, u.Nazwa + (ile > 1 ? $"_{nr}" : "") + ".png"));
        if (nr < ile) return;
        GD.Print($"UJECIE {u.Nazwa} t={czasGry:F1} deszcz={swiat.DeszczTu:F2} smug={strz.Smug} pociskow={strz.Pociskow}");
        ujeciaW.Dequeue(); ujecieKlatkaW = 0;
    }

    /// <summary>Po ustawieniu samolotu w tej klatce (wcześniej układ modelu jest o klatkę spóźniony).</summary>
    void TrafieniaUjecia(W3 poz, Kw q)
    {
        if (ujeciaW.Count == 0) return;
        var u = ujeciaW.Peek();
        if (u != ujecieNasOst) { ujecieNasOst = u; ujecieNasNr = 0; }
        if (u.P.TryGetValue("nas", out var na) && czasGry >= u.Czas - 0.1 && Liczby(na) is var a && ujecieNasNr++ % (a.Length > 7 ? (int)a[7] : 3) == 0)
        {
            var kr = new W3(a[3], a[4], a[5]).Norm(); var w = new W3(a[0], a[1] + GD.Randf() * 0.5 - 0.25, a[2] + GD.Randf() * 0.8 - 0.4);
            W3 S(W3 m) => poz + q.Obroc(m - sim.SrodekMasyModelu);
            if (NaPoszyciu(S(w - kr * 2), S(w + kr * 2)) is W3 tr) { if (a[6] != 5) walka.TrafilNas(tr, vKlatki + q.Obroc(kr) * 600, vKlatki, (byte)a[6], poczatek); if (a[6] == 5 || ujecieNasNr < 10) sys.NoweTrafienia.Add((w, kr, (RodzajBroni)(int)a[6])); }
        }
    }

    bool ujecieWpadl; Ujecie? ujecieDolotOst, ujecieLotOst, ujecieUrwijOst, ujecieRozpryskOst, ujecieNasOst, ujecieOslOst, ujecieTrafOst, ujecieAwarieOst; Ujecie? ujecieWodaOst; int ujecieWodaNr, ujecieNasNr;
    W3 ujecieWybuch; Ujecie? ujecieWybuchOst; float[]? ujecieOkret; int ujecieWybuchNr, ujecieWybuchRodzaj;
    /// <summary>Podstawia pierwszego Zero w telemetrii do rysowania (tylko obraz, symulacja bez zmian).</summary>
    float[] TelUjeciaWalki(float[] t, W3 poz, Kw q)
    {
        if (ujeciaW.Count == 0 || t.Length < Tel.Ile) return t;
        var u = ujeciaW.Peek();
        if (u.P.TryGetValue("rozprysk", out var rz) && u != ujecieRozpryskOst && czasGry >= u.Czas - 1.5) { ujecieRozpryskOst = u; var a = Liczby(rz); for (int i = 0; i + 2 < a.Length; i += 3) walka.Rozprysk(poz + q.Obroc(new W3(a[i], a[i + 1], a[i + 2])), poczatek, poz, SamolotWizual.Wek(q.Obroc(new W3(0.5, 0.35, 0.8))), i / 3 % 4 == 3); }
        if (u.P.ContainsKey("wpadl") && !ujecieWpadl) { ujecieWpadl = true; var w = poz + q.Obroc(new W3(0, 0, -150)); walka.Wpadl(new W3(w.X, Ocean.Wysokosc(w.X, w.Z, 0), w.Z), poczatek); }
        if (u.P.TryGetValue("okret", out var ok)) ujecieOkret = Liczby(ok);
        if (u.P.TryGetValue("wybuch", out var wy) && u != ujecieWybuchOst && czasGry >= u.Czas)
        {
            ujecieWybuchOst = u;
            var a = Liczby(wy); ujecieWybuch = poz + q.Obroc(new W3(a[1], 0, a[2])); ujecieWybuch.Y = 0;
            ujecieWybuchNr += a.Length > 3 ? (int)a[3] : 1; ujecieWybuchRodzaj = (int)a[0];
        }
        if (u.P.TryGetValue("woda", out var wd) && czasGry >= u.Czas - 1)
        {   // seria w wodę: rodzaj pocisku, m w prawo i do tyłu od samolotu; pada wzdłuż kursu, co klatkę jeden pocisk
            var a = Liczby(wd);
            if (u != ujecieWodaOst) { ujecieWodaOst = u; ujecieWodaNr = 0; ujecieWybuch = poz + q.Obroc(new W3(a[1], 0, a[2])); ujecieWybuch.Y = 0; }
            double d = (ujecieWodaNr++ % 26) * 2.2;
            var w = ujecieWybuch + new W3(GD.Randf() * 3 - 1.5, 0, -d + GD.Randf() * 2);
            w.Y = Ocean.Wysokosc(w.X, w.Z, czasFal);
            strz.PokazRozbryzg(w, new W3(60, -330, -700), (byte)a[0], poczatek);
        }
        if (u.P.TryGetValue("stal", out var sl) && czasGry >= u.Czas && ujecieNasNr++ % 3 == 0) { var a = Liczby(sl); double kc = sys.Misja.CelKursDeg; strz.PokazTrafienieOkretu(new W3(sys.Misja.CelX, 0, sys.Misja.CelZ) + ObronaOkretu.DoSwiata(new W3(a[0], a[1] + GD.Randf() * 2 - 1, a[2] + GD.Randf() * 6 - 3), kc), ObronaOkretu.DoSwiata(new W3(-Math.Sign(a[0]) * 800, -150, 150), kc), poczatek); }
        t = (float[])t.Clone();
        if (ujecieWybuchNr > 0) { t[Tel.WybNr] = ujecieWybuchNr; t[Tel.WybX] = (float)ujecieWybuch.X; t[Tel.WybZ] = (float)ujecieWybuch.Z; t[Tel.WybRodzaj] = ujecieWybuchRodzaj; }
        if (ujecieOkret is float[] po)
        {
            t[Tel.CelX] = (float)ujecieWybuch.X + po[0]; t[Tel.CelZ] = (float)ujecieWybuch.Z + po[1]; t[Tel.CelKurs] = po[2];
            t[Tel.CelTonie] = u.P.TryGetValue("tonie", out var tn) ? Liczby(tn)[0] : 0;
        }
        if (!u.P.TryGetValue("zero", out var z)) return t;
        var v = Liczby(z);
        var p = poz + q.Obroc(new W3(v[0], v[1], v[2]));
        var kw = SamolotWizual.Kwat(q) * new Quaternion(Vector3.Up, Mathf.DegToRad(v.Length > 3 ? v[3] : 0));
        int b = Tel.Wr0;
        t[b + Tel.WrEtap] = (float)EtapWroga.Atak; t[b + Tel.WrX] = (float)p.X; t[b + Tel.WrY] = (float)p.Y; t[b + Tel.WrZ] = (float)p.Z;
        t[b + Tel.WrQW] = kw.W; t[b + Tel.WrQX] = kw.X; t[b + Tel.WrQY] = kw.Y; t[b + Tel.WrQZ] = kw.Z;
        if (u.P.ContainsKey("traf") && czasGry >= u.Czas) strz.PokazTrafienie(p + q.Obroc(new W3(GD.Randf() * 4 - 2, 0.3, GD.Randf() * 3 - 1.5)), vKlatki + q.Obroc(new W3(-600, -80, 400)), vKlatki, poczatek);
        t[b + Tel.WrFlagi] = u.P.TryGetValue("zero_fl", out var f) ? int.Parse(f) : 0;
        return t;
    }
}
