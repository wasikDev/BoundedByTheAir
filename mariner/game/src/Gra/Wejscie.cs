// Wejście: klawiatura, mysz i joystick. Akcje tworzone w kodzie (jedno miejsce, łatwo zmienić).
// Zasada gry: stery lotu działają tylko u gracza siedzącego w fotelu pilota lub drugiego pilota.
using System;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public static class Wejscie
{
    static readonly (string akcja, Key[] klawisze)[] Mapa =
    {
        ("ster_dol", new[] { Key.W, Key.Up }),           // drążek od siebie
        ("ster_gora", new[] { Key.S, Key.Down }),        // drążek do siebie
        ("ster_lewo", new[] { Key.A, Key.Left }),
        ("ster_prawo", new[] { Key.D, Key.Right }),
        ("pedal_lewo", new[] { Key.Q }),
        ("pedal_prawo", new[] { Key.E }),
        ("drazek_mysz", new[] { Key.Quoteleft, Key.Key8 }),   // drążek myszą wł./wył. (Gra/GraDrazek.cs)
        ("gaz_plus", new[] { Key.Shift }),
        ("gaz_minus", new[] { Key.Ctrl }),
        ("chwyt", new[] { Key.Shift }),                  // stojący/leżący/lecący: trzymaj się (Sim/PostawaZalogi.cs); gaz tylko w fotelu pilota
        ("obroty_plus", new[] { Key.Y }),
        ("obroty_minus", new[] { Key.H }),
        ("klapy_dol", new[] { Key.Bracketright }),
        ("klapy_gora", new[] { Key.Bracketleft }),
        ("trym_gora", new[] { Key.T }),                  // trymer: nos w górę
        ("trym_dol", new[] { Key.G }),
        ("trym_kier_l", new[] { Key.Z }),
        ("trym_kier_p", new[] { Key.X }),
        ("silnik_1", new[] { Key.Key1 }),                // wybór silnika dla przepustnicy (1, 2, 3 = oba)
        ("silnik_2", new[] { Key.Key2 }),
        ("silnik_oba", new[] { Key.Key3 }),
        ("choragiewka", new[] { Key.K }),
        ("zaplon", new[] { Key.I }),
        ("usiadz", new[] { Key.F }),
        ("latarka", new[] { Key.L }),                     // latarka: wyłączona → czerwona → biała (Gra/Latarka.cs)
        ("lornetka", new[] { Key.B }),                    // lornetka; w fotelu radia, radaru i bombardiera B = namiar_dz (Gra/GraLornetka.cs)
        ("kamera", new[] { Key.C }),
        ("widok3", new[] { Key.V }),
        ("glowa_gora", new[] { Key.Kp8 }),                // przesuwanie głowy (jak OpenTrack/TrackIR): numeryczna 8/2/4/6
        ("glowa_dol", new[] { Key.Kp2 }),
        ("glowa_lewo", new[] { Key.Kp4 }),
        ("glowa_prawo", new[] { Key.Kp6 }),
        ("glowa_srodek", new[] { Key.Kp5 }),             // głowa z powrotem na miejsce
        ("pomoc", new[] { Key.F1 }),
        ("reset_woda", new[] { Key.F2 }),
        ("reset_powietrze", new[] { Key.F3 }),
        ("masa", new[] { Key.F4 }),
        ("stan_morza", new[] { Key.F5 }),
        ("pauza", new[] { Key.P }),
        ("menu", new[] { Key.Escape }),
        ("rozruch", new[] { Key.U }),                    // mechanik uruchamia wybrany silnik (1/2/3)
        ("awarie_losowe", new[] { Key.F6 }),
        ("awaria_teraz", new[] { Key.F7 }),
        ("napraw", new[] { Key.F8 }),
        ("zimny_start", new[] { Key.F9 }),
        ("wrog_teraz", new[] { Key.Home, Key.Key7 }),              // test: para Zero atakuje od razu (piloci/host)
        ("kotwica", new[] { Key.Insert, Key.Key4 }),               // piloci: rzuć / podnieś kotwicę (na wodzie, < 6 kt)
        ("ponton", new[] { Key.End, Key.Key5 }),                   // piloci: rzuć / zbierz ponton (tratwę ratunkową)
        ("ponton_odczep", new[] { Key.Delete, Key.Key6 }),         // odetnij linę pontonu
        ("opusc_samolot", new[] { Key.Kp0, Key.Key0 }),            // piloci: cała załoga do pontonu (wodowanie awaryjne)
        ("hud_tel", new[] { Key.F10 }),
        ("hud_caly", new[] { Key.N }),                   // czysty ekran: chowa cały HUD (F10 dalej tylko telemetrię)
        ("pokaz_awarie", new[] { Key.F11 }),
        ("mapa", new[] { Key.M }),
        ("omowienie", new[] { Key.O }),                  // raport z lotu dla całej załogi
        ("klucz", new[] { Key.Space }),                  // klucz telegraficzny (przy stanowisku radia)
        ("depesza_poprz", new[] { Key.Pageup }),         // lista depesz radia
        ("depesza_nast", new[] { Key.Pagedown }),
        ("depesza_nadaj", new[] { Key.Enter, Key.KpEnter }),   // przycisk NADAJ: wybrana depesza kluczem automatycznym
        ("depesza_stop", new[] { Key.Backspace }),           // przerwij klucz automatyczny
        ("namiar_dz", new[] { Key.B }),                  // radio: namiar z ramy DZ dla nawigatora (linia na arkuszu M)   // nadaj wybraną kluczem automatycznym
        ("napraw_inst", new[] { Key.J }),                // naprawa instalacji w locie (stoisz przy uszkodzeniu, trzymasz)
        ("km_obsluga", new[] { Key.R }),                 // strzelec: rączka zamka przy zacięciu / nowa skrzynka amunicji
        ("wlaz", new[] { Key.E }),                       // stojąc: wyjdź / wejdź włazem, w locie skok (Gra/GraPoza.cs); w fotelu pilota E = pedał
        ("skok", new[] { Key.Space }),                   // na skrzydle i grzbiecie kadłuba: skok; w powietrzu: spadochron
        ("checklista_dalej", new[] { Key.Period }),           // kartka checklisty na podkładce: następny punkt (Gra/Checklisty.cs)
        ("mapa_czysc", new[] { Key.L }),                 // arkusz nawigatora: wyczyść namiary i kontakty (Gra/MapaNawigatora.cs)
        ("interkom_ptt", new[] { Key.Backslash }),         // trzymaj: mówisz przez interkom do reszty załogi (Gra/InterkomGlos.cs)
        ("kolo_rozkazow", new[] { Key.Tab, Key.KpAdd }),   // trzymaj (Tab albo Num +): kołowe menu rozkazów dla botów (Gra/KoloRozkazow.cs)
        ("zgloszenie", new[] { Key.F12 }),               // notatka testera / zgłoszenie błędu                       // arkusz nawigatora (przy stole nawigatora)
    };

    public const string PlikKlawiszy = "user://klawisze.cfg";

    /// <summary>Akcje, które gracz może przypisać w Ustawienia → Klawisze (kolejność i polskie nazwy). Esc (menu) i Alt (rozglądanie) są stałe.</summary>
    public static readonly (string akcja, string opis)[] Przypisywalne =
    {
        ("ster_dol", "Drążek od siebie (nos w dół)"), ("ster_gora", "Drążek do siebie (nos w górę)"),
        ("ster_lewo", "Przechył w lewo"), ("ster_prawo", "Przechył w prawo"),
        ("pedal_lewo", "Pedał lewy"), ("pedal_prawo", "Pedał prawy"),
        ("drazek_mysz", "Drążek myszą wł./wył."),
        ("gaz_plus", "Gaz więcej"), ("gaz_minus", "Gaz mniej"), ("chwyt", "Trzymaj się (stojąc, w locie)"),
        ("obroty_plus", "Obroty śmigła więcej"), ("obroty_minus", "Obroty śmigła mniej"),
        ("klapy_dol", "Klapy w dół"), ("klapy_gora", "Klapy w górę"),
        ("trym_gora", "Trymer nos w górę"), ("trym_dol", "Trymer nos w dół"),
        ("trym_kier_l", "Trymer kierunku w lewo"), ("trym_kier_p", "Trymer kierunku w prawo"),
        ("silnik_1", "Wybierz silnik 1"), ("silnik_2", "Wybierz silnik 2"), ("silnik_oba", "Wybierz oba silniki"),
        ("choragiewka", "Chorągiewka"), ("zaplon", "Zapłon"), ("rozruch", "Rozruch silnika (mechanik)"),
        ("usiadz", "Usiądź / wstań"), ("wlaz", "Właz (stojąc)"), ("skok", "Skok / spadochron"),
        ("latarka", "Latarka"), ("lornetka", "Lornetka"), ("kamera", "Kamera"), ("widok3", "Widok zewnętrzny"),
        ("glowa_gora", "Głowa w górę"), ("glowa_dol", "Głowa w dół"), ("glowa_lewo", "Głowa w lewo"), ("glowa_prawo", "Głowa w prawo"), ("glowa_srodek", "Głowa na środek"),
        ("mapa", "Mapa / arkusz nawigatora"), ("mapa_czysc", "Arkusz: wyczyść namiary"), ("checklista_dalej", "Checklista: następny punkt"),
        ("klucz", "Klucz telegraficzny"), ("depesza_poprz", "Depesza poprzednia"), ("depesza_nast", "Depesza następna"),
        ("depesza_nadaj", "Nadaj depeszę"), ("depesza_stop", "Przerwij nadawanie"), ("namiar_dz", "Namiar z ramy DZ"),
        ("napraw_inst", "Napraw instalację (trzymaj)"), ("km_obsluga", "Obsługa km (zamek, skrzynka)"),
        ("kotwica", "Kotwica"), ("ponton", "Ponton"), ("ponton_odczep", "Odetnij linę pontonu"), ("opusc_samolot", "Opuść samolot"),
        ("wrog_teraz", "Atak Zero (test)"), ("omowienie", "Omówienie lotu"),
        ("pauza", "Pauza"), ("hud_tel", "Telemetria"), ("hud_caly", "Ukryj cały HUD"), ("pokaz_awarie", "Lista awarii"),
        ("kolo_rozkazow", "Koło rozkazów dla botów (trzymaj)"),
        ("interkom_ptt", "Interkom: mów do załogi (trzymaj)"),
        ("pomoc", "Ściągawka"), ("zgloszenie", "Zgłoszenie błędu"),
        ("reset_woda", "Test: start na wodzie"), ("reset_powietrze", "Test: start w powietrzu"), ("masa", "Test: masa"), ("stan_morza", "Test: stan morza"),
        ("awarie_losowe", "Test: losowe awarie"), ("awaria_teraz", "Test: awaria teraz"), ("napraw", "Test: napraw wszystko / lecz"), ("zimny_start", "Test: zimny start"),
    };

    /// <summary>Gdy trwa przypisywanie klawisza, Esc kończy tylko przypisywanie (nie otwiera menu).</summary>
    public static bool Przechwytuje;

    public static Key[] Domyslne(string akcja)
    {
        foreach (var (a, k) in Mapa) if (a == akcja) return k;
        return Array.Empty<Key>();
    }

    /// <summary>Klawisze akcji (do dwóch) w kolejności przypisania.</summary>
    public static Key[] Klawisze(string akcja)
    {
        var w = new System.Collections.Generic.List<Key>();
        if (InputMap.HasAction(akcja))
            foreach (var e in InputMap.ActionGetEvents(akcja))
                if (e is InputEventKey ek) w.Add(ek.PhysicalKeycode != Key.None ? ek.PhysicalKeycode : ek.Keycode);
        return w.ToArray();
    }

    public static string Nazwa(Key k) => k == Key.None ? "—" : OS.GetKeycodeString(k);

    /// <summary>Inne akcje, które mają ten sam klawisz (część par jest celowa: E pedał/właz, Shift gaz/chwyt, B lornetka/namiar, L checklista/arkusz).</summary>
    public static string[] Wspoldzielone(string akcja, Key k)
    {
        var l = new System.Collections.Generic.List<string>();
        foreach (var (a, o) in Przypisywalne)
            if (a != akcja && Array.IndexOf(Klawisze(a), k) >= 0) l.Add(o);
        return l.ToArray();
    }

    /// <summary>Ustawia klawisze akcji w działającej grze i zapisuje do pliku. Pusta lista = akcja bez klawisza.</summary>
    public static void Przypisz(string akcja, Key[] klawisze)
    {
        UstawEventy(akcja, klawisze);
        ZapiszKlawisze();
    }

    public static void PrzywrocDomyslne()
    {
        foreach (var (a, _) in Przypisywalne) UstawEventy(a, Domyslne(a));
        ZapiszKlawisze();
    }

    static void UstawEventy(string akcja, Key[] klawisze)
    {
        if (!InputMap.HasAction(akcja)) InputMap.AddAction(akcja);
        InputMap.ActionEraseEvents(akcja);
        foreach (var k in klawisze) InputMap.ActionAddEvent(akcja, new InputEventKey { PhysicalKeycode = k });
    }

    /// <summary>Zapisuje tylko akcje różne od domyślnych (po zmianie domyślnych w nowej wersji reszta idzie za nimi).</summary>
    static void ZapiszKlawisze()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var (a, _) in Przypisywalne)
        {
            var k = Klawisze(a);
            if (k.AsSpan().SequenceEqual(Domyslne(a))) continue;
            sb.Append(a).Append('=').Append(string.Join(",", Array.ConvertAll(k, x => OS.GetKeycodeString(x)))).Append('\n');
        }
        using var f = FileAccess.Open(PlikKlawiszy, FileAccess.ModeFlags.Write);
        if (f == null) { GD.PushWarning($"Klawisze: nie mogę zapisać {PlikKlawiszy}"); return; }
        f.StoreString(sb.ToString());
    }

    static void WczytajKlawisze()
    {
        if (!FileAccess.FileExists(PlikKlawiszy)) return;
        foreach (var wiersz in FileAccess.GetFileAsString(PlikKlawiszy).Split('\n'))
        {
            int r = wiersz.IndexOf('=');
            if (r <= 0) continue;
            string akcja = wiersz[..r].Trim();
            if (Array.FindIndex(Przypisywalne, p => p.akcja == akcja) < 0) continue;
            var k = new System.Collections.Generic.List<Key>();
            foreach (var n in wiersz[(r + 1)..].Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var kk = OS.FindKeycodeFromString(n.Trim());
                if (kk != Key.None && kk != Key.Escape) k.Add(kk);
            }
            UstawEventy(akcja, k.ToArray());
        }
    }

    public static void Zarejestruj()
    {
        foreach (var (akcja, klawisze) in Mapa)
        {
            if (InputMap.HasAction(akcja)) continue;
            InputMap.AddAction(akcja);
            foreach (var k in klawisze) InputMap.ActionAddEvent(akcja, new InputEventKey { PhysicalKeycode = k });
        }
        WczytajKlawisze();
    }

    public static int WybranySilnik = 2;   // 0, 1 albo 2 = oba

    // płynne wychylenia z klawiatury (powrót do zera po puszczeniu)
    static double kp, kr, kk, jp, jr, jk;
    /// <summary>Drążek myszą (Gra/GraDrazek.cs); wyłączony stoi na środku.</summary>
    public static readonly DrazekMyszy Drazek = new();

    /// <summary>Odczyt sterów lotu (tylko gdy gracz siedzi w fotelu pilota).</summary>
    public static void CzytajStery(Sterowanie s, double dt, double iasKt = 0)
    {
        double cel(string minus, string plus) => (Input.IsActionPressed(plus) ? 1 : 0) - (Input.IsActionPressed(minus) ? 1 : 0);
        double tp = cel("ster_dol", "ster_gora"), tr = cel("ster_lewo", "ster_prawo"), tk = cel("pedal_lewo", "pedal_prawo");
        // im szybciej, tym cięższe stery: pilot dłużej się zapiera (pełna siła po 0,6 s na wodzie, ok. 1 s przy 150 kt); puszczone cofa opływ
        double narast = 1.6 - 0.8 * Math.Clamp((iasKt - 60) / 120, 0, 1);
        kp = Krok(kp, tp, dt, narast); kr = Krok(kr, tr, dt, narast); kk = Krok(kk, tk, dt, narast);

        // joystick: lewa gałka / drążek; oś 2 lub prawa gałka X = pedały; oś przepustnicy (jeśli jest) = gaz
        double jx = 0, jy = 0, jz = 0;
        if (Input.GetConnectedJoypads().Count > 0)
        {
            jx = Strefa(Input.GetJoyAxis(0, JoyAxis.LeftX));
            jy = Strefa(Input.GetJoyAxis(0, JoyAxis.LeftY));
            jz = Strefa(Input.GetJoyAxis(0, JoyAxis.RightX));
        }
        jx = Math.Clamp(jx + Drazek.Przechylenie, -1, 1); jy = Math.Clamp(jy + Drazek.Pochylenie, -1, 1);   // mysz: ten sam opór co joystick
        // drążek bez force feedbacku: ręka ruszy nim od razu, więc opór oddaje ster, który przy dużej prędkości dochodzi wolniej
        double szybJ = 6 - 3.5 * Math.Clamp((iasKt - 60) / 120, 0, 1);
        jx = jr = Jedn.Ku(jr, jx, szybJ * dt); jy = jp = Jedn.Ku(jp, jy, szybJ * dt); jz = jk = Jedn.Ku(jk, jz, szybJ * dt);
        s.Pochylenie = Math.Clamp(kp + jy, -1, 1);   // LeftY w Godocie: + = do siebie (nos w górę)
        s.Przechylenie = Math.Clamp(kr + jx, -1, 1);
        s.Kierunek = Math.Clamp(kk + jz, -1, 1);

    }

    /// <summary>Skróty klawiszowe dźwigni i przełączników kabiny (tylko w fotelu pilota): zmieniają wspólny stan kabiny,
    /// tak samo jak kliknięcie myszą.</summary>
    public static void Dzwignie(StanKabiny k, double dt, Action<int, float> ustaw, Action<int> rozruch)
    {
        if (Input.IsActionJustPressed("silnik_1")) WybranySilnik = 0;
        if (Input.IsActionJustPressed("silnik_2")) WybranySilnik = 1;
        if (Input.IsActionJustPressed("silnik_oba")) WybranySilnik = 2;
        double dg = (Input.IsActionPressed("gaz_plus") ? 1 : 0) - (Input.IsActionPressed("gaz_minus") ? 1 : 0);
        double dob = (Input.IsActionPressed("obroty_plus") ? 1 : 0) - (Input.IsActionPressed("obroty_minus") ? 1 : 0);
        string[] st = { "L", "P" };
        for (int i = 0; i < 2; i++)
        {
            if (WybranySilnik != 2 && WybranySilnik != i) continue;
            if (dg != 0) Zmien(k, ustaw, $"PRZEP_{st[i]}", dg * 0.45 * dt);
            if (dob != 0) Zmien(k, ustaw, $"OBR_{st[i]}", dob * 0.35 * dt);
            if (Input.IsActionJustPressed("choragiewka"))
            {
                bool f = k.Wl(Kabina.I($"CHOR_{st[i]}"));
                if (!f) ustaw(Kabina.I($"CHOR_OSL_{st[i]}"), 1);
                ustaw(Kabina.I($"CHOR_{st[i]}"), f ? 0 : 1);
            }
            if (Input.IsActionJustPressed("zaplon")) ustaw(Kabina.I($"ZAP_{st[i]}"), k.Poz(Kabina.I($"ZAP_{st[i]}")) == 0 ? 3 : 0);
        }
        if (Input.IsActionJustPressed("rozruch")) rozruch(WybranySilnik);
        // klapy: przełącznik DOWN / UP póki trzymasz klawisz, po puszczeniu OFF (klapy stają tam, gdzie są)
        int kl = Kabina.I("KLAPY");
        int cel = Input.IsActionPressed("klapy_dol") ? 2 : Input.IsActionPressed("klapy_gora") ? 0 : -1;
        if (cel >= 0 && k.Poz(kl) != cel) ustaw(kl, cel);
        if (cel < 0 && (Input.IsActionJustReleased("klapy_dol") || Input.IsActionJustReleased("klapy_gora"))) ustaw(kl, 1);
        double dt2 = (Input.IsActionPressed("trym_gora") ? 1 : 0) - (Input.IsActionPressed("trym_dol") ? 1 : 0);
        if (dt2 != 0) Zmien(k, ustaw, "TRYM_W", dt2 * 0.25 * dt);
        double dk = (Input.IsActionPressed("trym_kier_p") ? 1 : 0) - (Input.IsActionPressed("trym_kier_l") ? 1 : 0);
        if (dk != 0) Zmien(k, ustaw, "TRYM_K", dk * 0.25 * dt);
    }

    /// <summary>Ciągła zmiana z klawisza: lokalnie co klatkę, do sieci najwyżej 20×/s.</summary>
    static void Zmien(StanKabiny k, Action<int, float> ustaw, string id, double d)
    {
        int i = Kabina.I(id);
        ustaw(i, k.W[i] + (float)d);
    }

    static double Krok(double v, double cel, double dt, double narast)
    {
        double szyb = cel == 0 ? 3.0 : narast;   // na zero szybciej
        return Jedn.Ku(v, cel, szyb * dt);
    }

    static double Strefa(float v) => Math.Abs(v) < 0.08 ? 0 : v;

    /// <summary>Ruch pieszo (WASD) — gdy gracz stoi.</summary>
    public static Vector2 Chod()
    {
        float x = (Input.IsActionPressed("ster_prawo") ? 1 : 0) - (Input.IsActionPressed("ster_lewo") ? 1 : 0);
        float z = (Input.IsActionPressed("ster_gora") ? 1 : 0) - (Input.IsActionPressed("ster_dol") ? 1 : 0);
        return new Vector2(x, z).LimitLength(1);   // na ukos nie szybciej niż prosto (do 2026-12-21 było 1,4×)
    }
}
