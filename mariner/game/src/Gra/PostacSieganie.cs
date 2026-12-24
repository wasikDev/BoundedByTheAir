// Sięganie ręki do przełącznika: gdy ktoś z załogi (gracz albo bot) rusza elementem kabiny, dłoń jego postaci idzie do tego elementu,
// naciska albo chwyta i wraca. Do dalszych elementów pochyla się i skręca tułów. Kto czego dotknął, wie host (Siec.Reka).
// Dłoń z przedramieniem liczona jest jako jeden sztywny odcinek od łokcia do czubków palców, więc palce trafiają dokładnie w element.
// Zgadnięte: czasy ruchu, wysokość łuku, granice pochylenia, długość dłoni do miejsca chwytu.
using System;
using System.Collections.Generic;
using Godot;

namespace Mariner.Gra;

public partial class PostacModel
{
    /// <summary>Miejsce chwytu elementu w układzie wnętrza, najbliższe podanemu punktowi (Kokpit.MiejsceChwytu); ustawia Gra.</summary>
    public static Func<int, Vector3, (Vector3 P, bool Chwyt)?>? Miejsce;
    /// <summary>Czy przycisk chwilowy jest wciśnięty (dłoń na nim zostaje).</summary>
    public static Func<int, bool>? Wcisniety;

    const float DlonDoPalcow = 0.165f, DlonDoChwytu = 0.095f;   // [m] od nadgarstka do czubków palców / do środka zaciśniętej dłoni
    const float DojazdMin = 0.24f, DojazdMax = 0.50f, Powrot = 0.50f, Dotyk = 0.30f, DotykKolejki = 0.16f;   // [s]
    const int MaksKolejka = 3;
    const float NajdalejBrakuje = 0.36f;                        // [m] dalej niż tyle od palców przy pełnym pochyleniu: nie sięga wcale

    class StanReki
    {
        public int Idx = -1;                 // element, −1 = wraca / spoczywa
        public bool Czynna, Chwyt;
        public double T0, OstatniRuch; public float T = 1, K, KStart, Trzymaj;
        public Vector3 Start, Pos;           // nadgarstek (układ awatara, jednostki modelu)
        public Vector3 ZawiasStart, Zawias;
    }
    readonly StanReki[] rece = { new(), new() };
    readonly Queue<int> kolejka = new();
    double zegar;
    int prowadzi = -1;                       // ręka, za którą idzie tułów
    Quaternion sklon = Quaternion.Identity, sklonStart = Quaternion.Identity;
    bool Bot => nazwaBot; bool nazwaBot;

    bool Siega => rece[0].Czynna || rece[1].Czynna;

    /// <summary>Dłoń idzie do elementu. Zwraca czas [s] do dotknięcia (0 = już na nim), null = nie sięga (za daleko, ranne ręce).</summary>
    public float? Siegnij(int idx, float trzymaj)
    {
        if (awatar == null || !awatar.IsVisibleInTree() || Miejsce == null) return null;
        for (int i = 0; i < 2; i++)
        {   // już na tym elemencie albo na sąsiedniej dźwigni ruszanej razem z nim (obie przepustnice)
            var r = rece[i];
            if (r.Idx < 0) continue;
            if (r.Idx == idx || r.Chwyt && Cel(r.Idx) is { } a && Cel(idx) is { Chwyt: true } b && a.P.DistanceTo(b.P) < 0.12f)
            {
                r.OstatniRuch = zegar; r.Trzymaj = Mathf.Max(r.Trzymaj, trzymaj);
                return Mathf.Max(0, (float)(r.T0 + r.T - zegar));
            }
        }
        if (prowadzi >= 0 && rece[prowadzi] is { Idx: >= 0 } zaj)
        {   // ręka zajęta poprzednim elementem: ten czeka na swoją kolej
            if (kolejka.Contains(idx)) return null;
            if (kolejka.Count >= MaksKolejka) return null;
            if (WybierzReke(idx) < 0) return null;
            float czeka = Mathf.Max(0, (float)(zaj.T0 + zaj.T - zegar)) + DotykKolejki + (DojazdMin + DotykKolejki) * kolejka.Count + 0.3f;
            kolejka.Enqueue(idx);
            return czeka;
        }
        return Zacznij(idx, trzymaj);
    }

    /// <summary>Postać upadła, zemdlała albo wyszła: ręce wracają od razu.</summary>
    public void PrzerwijSieganie()
    {
        kolejka.Clear();
        foreach (var r in rece) if (r.Czynna) { r.Czynna = false; r.Idx = -1; r.K = 0; poprzStan = -1; }
        sklon = Quaternion.Identity; wyciag = 0; przes = Vector3.Zero; prowadzi = -1;
    }

    float? Zacznij(int idx, float trzymaj)
    {
        int s = WybierzReke(idx);
        if (s < 0) return null;
        var r = rece[s];
        if (!r.Czynna) { r.Pos = SpoczynekNadgarstka(s); r.K = 0; r.Zawias = Vector3.Right; }
        var c = Cel(idx)!.Value;
        r.Czynna = true; r.Idx = idx; r.Chwyt = c.Chwyt; r.Start = r.Pos; r.KStart = r.K; r.ZawiasStart = r.Zawias;
        r.T0 = zegar; r.OstatniRuch = zegar; r.Trzymaj = trzymaj;
        r.T = Mathf.Clamp(0.16f + 0.55f * r.Pos.DistanceTo(c.P), DojazdMin, DojazdMax)
            + 0.7f * Mathf.Max(0, Sklon(Oczysc(biodra!.Transform), s, c.P, c.Chwyt).Przes.DistanceTo(przes));   // całe ciało rusza się wolniej niż sama ręka
        prowadzi = s; sklonStart = sklon; wyciagStart = wyciag; przesStart = przes;
        return r.T;
    }

    /// <summary>Miejsce chwytu w układzie awatara (jednostki modelu).</summary>
    (Vector3 P, bool Chwyt)? Cel(int idx)
    {
        var t = awatar!.Transform; var barki = t * new Vector3(0, biodra!.Position.Y + 0.45f, 0);
        return Miejsce!(idx, barki) is { } m ? (t.AffineInverse() * m.P / Skala, m.Chwyt) : null;
    }

    /// <summary>Ręka bliższa elementowi; ranna i trzymająca latarkę odpada. −1 = żadna albo za daleko.</summary>
    int WybierzReke(int idx)
    {
        if (Cel(idx) is not { } c) return -1;
        var kt = Oczysc(biodra!.Transform);
        var l = kt.Basis.Inverse() * (c.P - kt.Origin / Skala);
        int s = l.X >= 0 ? 1 : 0;
        if (!Wolna(s)) s = 1 - s;
        if (!Wolna(s)) return -1;
        var (q, u, pr) = Sklon(kt, s, c.P, c.Chwyt); var bark = Bark(new Transform3D(kt.Basis, kt.Origin + pr), s, q, c.P, u);
        return bark.DistanceTo(c.P) - Zasieg(s, c.Chwyt) > NajdalejBrakuje ? -1 : s;
    }

    bool Wolna(int s) => Mathf.Abs(przedramie[s]!.Rotation.Y) < 0.3f && przedramie[s]!.Rotation.X < 1.2f && !(s == 1 && latarka is { Visible: true });
    float Zasieg(int s, bool chwyt) => (staw[I(K.Ramie, s)].DistanceTo(staw[I(K.Przedramie, s)]) + staw[I(K.Przedramie, s)].DistanceTo(staw[I(K.Dlon, s)]) + (chwyt ? DlonDoChwytu : DlonDoPalcow)) * 0.985f;

    const float WyciagBarku = 0.42f;         // [rad] o tyle najwyżej obojczyk wysuwa bark w stronę elementu (ok. 7 cm)
    float wyciagStart, wyciag;                            // 0..1, dla ręki, która prowadzi
    /// <summary>Obrót obojczyka w stronę elementu; o = jego początek, v = do stawu ramiennego.</summary>
    static Quaternion Wysun(Vector3 o, Vector3 v, Vector3 p, float u)
    {
        var a = v.Normalized(); var b = (p - o).Normalized(); var os = a.Cross(b);
        return u <= 0 || os.LengthSquared() < 1e-6f ? Quaternion.Identity : new Quaternion(os.Normalized(), Mathf.Min(a.AngleTo(b), WyciagBarku * u));
    }

    Vector3 Bark(Transform3D kt, int s, Quaternion q, Vector3 p, float u)
    {
        var srodek = (staw[I(K.Udo)] + staw[I(K.Udo, 1)]) / 2; var b = kt.Basis * new Basis(q);
        var o = kt.Origin / Skala + b * (staw[I(K.Obojczyk, s)] - srodek); var v = b * (staw[I(K.Ramie, s)] - staw[I(K.Obojczyk, s)]);
        return o + Wysun(o, v, p, u) * v;
    }

    /// <summary>Najmniejsze pochylenie i skręt tułowia, przy którym ręka dosięga (układ bioder).</summary>
    (Quaternion Q, float U, Vector3 Przes) Sklon(Transform3D kt, int s, Vector3 p, bool chwyt)
    {
        float zas = Zasieg(s, chwyt);
        if (Bark(kt, s, Quaternion.Identity, p, 0).DistanceTo(p) <= zas) return (Quaternion.Identity, 0, Vector3.Zero);
        var l = kt.Basis.Inverse() * (p - kt.Origin / Skala);
        var poz = new Vector3(l.X, 0, l.Z);
        var k = poz.LengthSquared() > 1e-4f ? poz.Normalized() : Vector3.Forward;
        float przod = Mathf.Clamp(-k.Z, 0, 1);
        bool siedzi = Mathf.Abs(udo[0]!.Rotation.X) > 1.2f;
        // w wieżyczce ciasno; w fotelu do przodu więcej niż na bok
        float maks = Mathf.DegToRad(fotelTeraz.StartsWith("turret") ? 12 : siedzi ? Mathf.Lerp(34, 46, przod) : 58);
        float skret = Mathf.DegToRad(siedzi ? 26 : 20) * (0.35f + 0.65f * przod) * (s == 1 ? 1 : -1);
        var os = Vector3.Up.Cross(k).Normalized();
        Quaternion Q(float u) => new Quaternion(os, maks * u) * new Quaternion(Vector3.Up, skret * u);
        // element nad głową: pochylenie oddala bark, wystarczy sam wysunięty bark
        var qm = Q(1);
        if (Bark(kt, s, Quaternion.Identity, p, 1).DistanceTo(p) is var prosto && prosto <= Bark(kt, s, qm, p, 1).DistanceTo(p)) qm = Quaternion.Identity;
        if (prosto <= zas) return (Quaternion.Identity, 1, Vector3.Zero);
        if (Bark(kt, s, qm, p, 1).DistanceTo(p) > zas) return Przesun(kt, s, p, zas, qm, siedzi);
        float a = 0, b = 1;
        for (int i = 0; i < 9; i++) { float m = (a + b) / 2; if (Bark(kt, s, Q(m), p, m).DistanceTo(p) > zas) a = m; else b = m; }
        return (Q(b), b, Vector3.Zero);
    }

    const float PrzesFotel = 0.36f, PrzesStoi = 0.40f, PrzesWstaje = 0.75f, ObrotOd = 1.2f, ObrotMaks = 1.3f, ObrotStojac = 2.3f, DoTylu = 0.06f;     // [m] o tyle najwyżej przesuną się biodra; stopy zostają na miejscu
    Vector3 przesStart, przes;               // przesunięcie bioder (układ awatara, m)
    /// <summary>Samo pochylenie nie wystarcza: tułów schyla się głębiej, a biodra przesuwają się w stronę elementu (do wysokiego siedzący unosi się
    /// z fotela, do niskiego stojący przykuca). Pierwszy taki układ, który dosięga; gdy żaden, najbliższy.</summary>
    (Quaternion, float, Vector3) Przesun(Transform3D kt, int s, Vector3 p, float zas, Quaternion q, bool siedzi)
    {
        bool ciasno = fotelTeraz.StartsWith("turret");
        var d = p - Bark(kt, s, q, p, 1); float poziom = new Vector2(d.X, d.Z).Length();
        d.Y = siedzi ? Mathf.Clamp(d.Y, 0.12f * poziom, 0.7f * poziom + 0.1f) : Mathf.Max(d.Y, -poziom - 0.1f);   // siedzący: poduszka pod spodem
        d = d.Normalized(); float wstaje = siedzi && !ciasno ? Mathf.Clamp((d.Y - 0.2f) / 0.15f, 0, 1) : 0;
        d *= ciasno ? 0.10f : siedzi ? Mathf.Lerp(PrzesFotel, PrzesWstaje, wstaje) : PrzesStoi;
        // element z tyłu: obraca się do niego cały tułów
        var l = kt.Basis.Inverse() * (p - kt.Origin / Skala);
        float kat = Mathf.Atan2(-l.X, -l.Z), obrot = ciasno ? 0 : Mathf.Sign(kat) * Mathf.Clamp(Mathf.Abs(kat) - ObrotOd * (1 - wstaje), 0, Mathf.Lerp(ObrotMaks, ObrotStojac, wstaje));
        float glebiej = ciasno ? 0 : Mathf.Lerp(siedzi ? 0.7f : 0.5f, -0.85f, wstaje);   // gdy wstaje do wysokiego elementu, prostuje się
        (Quaternion Q, Vector3 D) U(float t) => ((Quaternion.Identity.Slerp(q, 1 + glebiej * t) * new Quaternion(Vector3.Up, obrot * t)).Normalized(), DoOparcia(d * t));
        // za plecami jest oparcie: siedzący przesuwa biodra na bok i do przodu, do tyłu tylko tyle, ile zwolniło pochylenie
        Vector3 DoOparcia(Vector3 v)
        {
            if (!siedzi || wstaje >= 1 || fotelTeraz == "bombardier") return v;   // bombardier siedzi na poduszce bez oparcia
            var w = kt.Basis.Inverse() * v; w.Z = Mathf.Min(w.Z, Mathf.Lerp(DoTylu, 1, wstaje)); return kt.Basis * w;
        }
        float Odl(float t) { var (qt, dt) = U(t); return Bark(new Transform3D(kt.Basis, kt.Origin + dt), s, qt, p, 1).DistanceTo(p); }
        const int N = 12; float naj = 0, odl = Odl(0);
        for (int k = 1; k <= N; k++)
        {
            float t = k / (float)N, o = Odl(t);
            if (o <= zas)
            {
                float a = t - 1f / N, b = t;
                for (int i = 0; i < 7; i++) { float m = (a + b) / 2; if (Odl(m) > zas) a = m; else b = m; }
                var (qb, db) = U(b); return (qb, 1, db);
            }
            if (o < odl) { odl = o; naj = t; }
        }
        var (qn, dn) = U(naj); return (qn, 1, dn);
    }
    string fotelTeraz => klatkaFotela + 1 >= Engine.GetProcessFrames() ? fotel : "";

    /// <summary>Bot patrzy na to, co przełącza.</summary>
    Basis NaReke(Transform3D gt, StanReki r)
    {
        var d = r.Pos * Skala - gt.Origin;
        if (d.LengthSquared() < 0.01f) return gt.Basis;
        var q = new Basis(Vector3.Up, Mathf.Clamp(Mathf.Atan2(-d.X, -d.Z), -1.2f, 1.2f)) * new Basis(Vector3.Right, Mathf.Clamp(Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length()), -0.9f, 0.9f));
        return new Basis(gt.Basis.GetRotationQuaternion().Slerp(q.GetRotationQuaternion(), 0.75f * r.K));
    }

    static float Gladko(float u) => u * u * u * (u * (u * 6 - 15) + 10);

    /// <summary>Co klatkę przed ułożeniem kości: koniec trzymania, kolejka, powrót; daje pochylenie tułowia.</summary>
    Quaternion KrokSiegania(Transform3D kt)
    {
        if (!Siega) { przes = Vector3.Zero; return Quaternion.Identity; }
        for (int s = 0; s < 2; s++)
        {
            var r = rece[s];
            if (!r.Czynna) continue;
            double odDotyku = zegar - (r.T0 + r.T);
            if (r.Idx < 0) { if (odDotyku >= 0) { r.Czynna = false; r.K = 0; } continue; }
            if (odDotyku < 0) continue;
            bool dalej = kolejka.Count > 0 && odDotyku > DotykKolejki && zegar - r.OstatniRuch > DotykKolejki;
            bool koniec = odDotyku > Dotyk && zegar - r.OstatniRuch > r.Trzymaj && !(Wcisniety?.Invoke(r.Idx) ?? false);
            if (!dalej && !koniec && Wolna(s)) continue;
            r.Idx = -1; r.Start = r.Pos; r.KStart = r.K; r.ZawiasStart = r.Zawias; r.T0 = zegar; r.T = Powrot + 0.7f * przes.Length(); sklonStart = sklon; wyciagStart = wyciag; przesStart = przes;
            while (kolejka.Count > 0 && Zacznij(kolejka.Dequeue(), 0) == null) { }
        }
        if (prowadzi < 0) return Quaternion.Identity;
        var p = rece[prowadzi];
        float u = p.Czynna ? Gladko(Mathf.Clamp((float)((zegar - p.T0) / p.T), 0, 1)) : 1;
        var (cel, wyc, prz) = p.Idx >= 0 && Cel(p.Idx) is { } c ? Sklon(kt, prowadzi, c.P, c.Chwyt) : (Quaternion.Identity, 0f, Vector3.Zero);
        wyciag = Mathf.Lerp(wyciagStart, wyc, u); przes = przesStart.Lerp(prz, u);
        return sklon = sklonStart.Slerp(cel, u).Normalized();
    }

    /// <summary>Nadgarstek i zawias łokcia sięgającej ręki; bark, spoczynek i wynik w układzie awatara (jednostki modelu).</summary>
    void NadgarstekSiegania(int s, Basis tulow, Vector3 bark, float l1, float l2, ref Vector3 cel, ref Vector3 zawias)
    {
        var r = rece[s]; float zn = s == 0 ? -1 : 1;
        float u = Mathf.Clamp((float)((zegar - r.T0) / r.T), 0, 1), g = Gladko(u), kCel = 0;
        var doc = cel; var zaw = zawias;
        if (r.Idx >= 0 && Cel(r.Idx) is { } c)
        {
            float lp = l2 + (c.Chwyt ? DlonDoChwytu : DlonDoPalcow);
            var p = c.P;
            // naciśnięcie: palce dochodzą 2 cm przed element, dotykają go i cofają się
            float po = (float)(zegar - r.T0 - r.T);
            if (!c.Chwyt) p -= (p - bark).Normalized() * 0.02f * (po < 0 ? 1 : (Wcisniety?.Invoke(r.Idx) ?? false) ? 0 : 1 - Mathf.Max(0, 1 - Mathf.Abs(po - 0.06f) / 0.12f));
            var d = p - bark; float dl = Mathf.Clamp(d.Length(), Mathf.Abs(lp - l1) + 0.02f, (l1 + lp) * 0.995f); d = d.Normalized();
            // łokieć zwisa w dół, trochę na zewnątrz i do tyłu: ręka nie zasłania twarzy, gdy element jest na wysokości głowy
            var lk = tulow * new Vector3(zn * 0.35f, -1, 0.3f); var os = lk.Cross(d);
            os = os.LengthSquared() > 1e-4f ? os.Normalized() : tulow.X;
            float ka = Mathf.Acos(Mathf.Clamp((l1 * l1 + dl * dl - lp * lp) / (2 * l1 * dl), -1, 1));
            var lok = bark + d.Rotated(os, -ka) * l1;
            doc = lok + (bark + d * dl - lok).Normalized() * l2; zaw = os; kCel = 1;
        }
        r.K = Mathf.Lerp(r.KStart, kCel, g);
        // łuk: w połowie drogi dłoń bliżej piersi i wyżej, żeby ominąć wolant, kolana i krawędź pulpitu
        var luk = tulow * new Vector3(0, 0.05f, 0.11f) * Mathf.Sin(Mathf.Pi * g) * Mathf.Min(1, r.Start.DistanceTo(doc) / 0.3f);
        r.Pos = r.Start.Lerp(doc, g) + luk;
        r.Zawias = r.ZawiasStart.Lerp(zaw, g);
        cel = r.Pos; zawias = r.Zawias;
    }

    /// <summary>0 = siedzi, 1 = podniósł się z fotela, żeby dosięgnąć.</summary>
    float Wstal => Mathf.Clamp((przes.Y - 0.12f) / 0.2f, 0, 1);

    /// <summary>Wstając do elementu z tyłu, postać obraca się razem z nogami.</summary>
    Basis ObrotNog()
    {
        float w = Wstal; if (w <= 0) return Basis.Identity;
        var f = new Basis(sklon) * Vector3.Forward;
        return new Basis(Vector3.Up, Mathf.Atan2(-f.X, -f.Z) * w);
    }

    /// <summary>Miednica idzie za tułowiem częściowo; u siedzącego nie skręca się, bo biodro weszłoby w oparcie.</summary>
    Quaternion ObrotMiednicy(Quaternion skl)
    {
        var skret = new Quaternion(0, skl.Y, 0, skl.W); if (skret.LengthSquared() < 1e-6f) return skl;
        bool siedzi = Mathf.Abs(udo[0]!.Rotation.X) > 1.2f;
        var nogi = ObrotNog().GetRotationQuaternion();
        return nogi.Slerp(siedzi && Wstal < 1 ? nogi * (skl * skret.Normalized().Inverse()) : skl, 0.35f);
    }
    /// <summary>Przegląd: o ile [m] pośladki są dalej w tył niż przy siedzeniu prosto.</summary>
    public float TylMiednicy { get; private set; }

    /// <summary>Biodra odjechały, stopa zostaje: udo i łydka zginają się tak, żeby stopa była tam, gdzie przedtem (obroty całych kości).</summary>
    (Vector3 Udo, Vector3 Lydka) NogaDoStopy(Vector3 biodro, Vector3 stopaCel, Vector3 kolanoPrzed, float l1, float l2)
    {
        // biodra za daleko od stopy: stopa robi krok po podłodze za nimi
        float zas = (l1 + l2) * 0.97f, h = biodro.Y - stopaCel.Y;
        var bok = new Vector3(stopaCel.X - biodro.X, 0, stopaCel.Z - biodro.Z); float r = Mathf.Sqrt(Mathf.Max(0, zas * zas - h * h));
        if (bok.Length() > r) stopaCel = new Vector3(biodro.X, stopaCel.Y, biodro.Z) + bok.Normalized() * r;
        var d = stopaCel - biodro; float dl = Mathf.Clamp(d.Length(), 0.15f, (l1 + l2) * 0.998f); d = d.Normalized();
        var w = kolanoPrzed - biodro; w -= d * w.Dot(d); w = w.LengthSquared() > 1e-5f ? w.Normalized() : Vector3.Forward;
        float c = Mathf.Clamp((l1 * l1 + dl * dl - l2 * l2) / (2 * l1 * dl), -1, 1);
        var kolano = biodro + (d * c + w * Mathf.Sqrt(1 - c * c)) * l1;
        return ((kolano - biodro).Normalized(), (biodro + d * dl - kolano).Normalized());
    }

    Vector3 SpoczynekNadgarstka(int s) => ostatniNadgarstek[s];
    readonly Vector3[] ostatniNadgarstek = new Vector3[2];

    /// <summary>Przegląd (--audyt-siegania): od razu ułożona ręka na elemencie; punkty w układzie awatara [m]: bark, łokieć, nadgarstek, palce i brakująca odległość.</summary>
    public (int Reka, Vector3 Bark, Vector3 Lokiec, Vector3 Nadg, Vector3 Palce, float Brak, float Sklon, Vector3 Biodra, Vector3 Oczy, float Przes)? Sprawdz(int idx, float ulamek = 1)
    {
        PrzerwijSieganie(); _Process(0);
        if (Zacznij(idx, 9) == null) return null;
        int s = prowadzi; var r = rece[s]; r.T0 = zegar - r.T * ulamek - (ulamek >= 1 ? 0.06 : 0);
        _Process(0);
        var c = Cel(idx)!.Value; int d = I(K.Dlon, s);
        float dl = c.Chwyt ? DlonDoChwytu : DlonDoPalcow;
        var pd = poza[I(K.Przedramie, s)].Origin; var palce = poza[d].Origin + (poza[d].Origin - pd).Normalized() * dl;
        return (s, poza[I(K.Ramie, s)].Origin * Skala, pd * Skala, poza[d].Origin * Skala, palce * Skala, palce.DistanceTo(c.P) * Skala, 2 * Mathf.Acos(Mathf.Clamp(Mathf.Abs(sklon.W), 0, 1)), poza[(int)K.Miednica].Origin * Skala, poza[(int)K.Glowa].Origin * Skala + Vector3.Up * 0.08f, przes.Length());
    }
}
