// Tratwa ratunkowa (od 2026-12-27): wsiadanie, siedzenie na burcie, boty po opuszczeniu samolotu, lina do kadłuba i lina kotwiczna.
// Ruch tratwy: Sim/Ponton.cs (host, Tel.Ponton*). Do innych idzie zwykła poza gracza: postawa 17, Srodek = biodra w świecie; miejsce wynika
// z kolejności graczy (każdy liczy to samo), a boty (fotel −2) siedzą za nimi.
// Wsiada się tam, gdzie się stoi: E przy prawym włazie burtowym albo z wody obok tratwy. Rozkaz pilotów „opuścić samolot” (0) sadza wszystkich.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class Gra
{
    const int FotelTratwy = -2;            // InfoGracza.Fotel bota, który siedzi w tratwie
    const double ZasiegTratwy = 2.8;       // m od pływaka do środka najbliższej tratwy (burta jest 0,9–1,8 m od niego)
    Node3D? tratwaW; Lina? linaTratwy, linaKotw;
    W3 tratwaP; Basis tratwaB = Basis.Identity; bool tratwaByla; double zFotelaT;

    static bool JestTel(float[]? t) => t != null && t.Length >= Tel.Ile;
    bool TratwaJest => JestTel(ostatniaTel) && (int)ostatniaTel![Tel.Ponton] is 1 or 2;
    bool SamolotZatonal => JestTel(ostatniaTel) && ((int)ostatniaTel![Tel.Awaryjne] & 8) != 0;
    bool SamolotOpuszczony => JestTel(ostatniaTel) && ostatniaTel![Tel.WTratwie] > 0.5f;
    static bool WTratwie(InfoGracza g) => g.Fotel == FotelTratwy || g.Fotel < 0 && g.Postawa == PozaSamolotem.KodTratwa;

    // ---------------- host ----------------

    /// <summary>Żywi gracze i boty, najwyżej tylu, ilu liczy załoga PBM-3D.</summary>
    int IluZalogi()
    {
        int gracze = siec.Gracze.Values.Count(g => !g.Zdr.Zabity);
        return Math.Max(Math.Max(1, gracze), Math.Min(Ponton.Zaloga, gracze + siec.Boty.Values.Count(b => !b.Zdr.Zabity)));
    }

    const double CzasWynoszenia = 15;   // s (C): tyle trwa wyniesienie nieprzytomnych, gdy sprawni są już w tratwie
    double wynoszaT;

    /// <summary>Host, w fizyce: liczy ludzi w tratwie; gdy samolot tonie i zeszli wszyscy żywi (albo właśnie idzie pod wodę), odcina linę.</summary>
    void TratwaHost()
    {
        var p = sys.Ponton; int sprawni = 0, nieprzytomni = 0; p.Ludzie = 0;   // sprawni i nieprzytomni, którzy jeszcze nie są w tratwie
        foreach (var g in Ludzie())
        {
            if (WTratwie(g)) p.Ludzie++;
            else if (g.Id < 0 && !wn.Jest || g.Zdr.Zabity) continue;
            else if (g.Sprawny) sprawni++; else nieprzytomni++;
        }
        bool tonie = sys.Misja.Zagrozenie > 0 || sys.KadlubRozbity;
        bool zeszli = tonie && p.Ludzie > 0 && sprawni == 0;
        wynoszaT = zeszli && p.ZalogaNaPontonie == 0 ? wynoszaT + GetPhysicsProcessDeltaTime() : 0;
        if (p.ZalogaNaPontonie == 0 && p.Ludzie > 0 && (sys.OpuscicTonacy || zeszli && (nieprzytomni == 0 || wynoszaT > CzasWynoszenia))) siec.WyslijMeldunek(p.Opusc(sim, IluZalogi(), true));
        sys.OpuscicTonacy = false;
    }

    void BotyWTratwie()
    {
        marsz.Clear();
        int zostaje = Math.Max(0, sys.Ponton.ZalogaNaPontonie - siec.Gracze.Values.Count(g => !g.Zdr.Zabity)); bool zmiana = false;
        bool Plynie(InfoGracza b) => b.Fotel == FotelTratwy || !b.Zdr.Zabity;   // zabici zostają w samolocie
        foreach (int f in siec.Boty.Where(x => Plynie(x.Value)).Select(x => x.Key).OrderBy(x => x).Skip(zostaje).ToList()) { siec.Boty.Remove(f); zmiana = true; }
        foreach (var b in siec.Boty.Values) if (Plynie(b)) { b.Fotel = FotelTratwy; b.Postawa = 0; }
        if (zmiana) siec.WyslijListe();
        wersjaBotow = -1;
        EmocjeDoSieci();
    }

    /// <summary>Stojący przy prawym włazie burtowym może sam wyrzucić tratwę.</summary>
    bool PrzyLukuTratwy(InfoGracza g) => g.Fotel < 0 && g.Postawa == 0 && Math.Abs(g.Poz.Z - Ponton.Luk.Z) < 1.4 && g.Poz.X > -0.6f;

    // ---------------- wsiadanie ----------------

    int MiejsceWTratwie(InfoGracza g)
    {
        if (g.Id < 0) return siec.Gracze.Count + siec.Boty.Values.Count(b => b.Fotel == FotelTratwy && b.Id > g.Id);
        long id = g.Id == 0 ? siec.MojeId : g.Id; return siec.Gracze.Keys.Count(k => k < id);
    }
    (W3 P, float Yaw) SiedziWTratwie(int nr) { var (b, y) = Ponton.Miejsce(nr); return (tratwaP + W(tratwaB * V3(b)), (float)y); }

    double OdLukuDoTratwy() { var l = RamaKlatki().Swiat(Ponton.Luk); return Math.Sqrt((l.X - tratwaP.X) * (l.X - tratwaP.X) + (l.Z - tratwaP.Z) * (l.Z - tratwaP.Z)); }

    /// <summary>Prawy właz burtowy na wodzie: do tratwy, a gdy jej nie ma, można ją stąd wyrzucić.</summary>
    bool WlazDoTratwy(WlazZalogi w) => w.DoWody && w.Zewn.X > 0 && w.Zewn.Z > 5 && JestTel(ostatniaTel) && ostatniaTel![Tel.NaWodzie] > 0.5f && !PoLocie
        && (TratwaJest ? OdLukuDoTratwy() <= Ponton.ZasiegZebrania : ((int)ostatniaTel[Tel.Awaryjne] & 1) != 0);

    bool WsiadzPrzezWlaz()
    {
        if (!Input.IsActionJustPressed("wlaz") || !TratwaJest || WlazPrzyMnie() is not { } w || !WlazDoTratwy(w)) return false;
        OtworzWlaz(w); ZacznijPrzejscie(WsiadzDoTratwy); return true;
    }

    bool DoTratwyZWody()
    {
        if (!TratwaJest || zew is not { S: PozaSamolotem.Stan.Plywa }) return false;
        if (SamolotZatonal && (zew.Swiat - tratwaP).Dl > PozaSamolotem.ZaDaleko) return true;   // ułatwienie gry: załoga podpływa po rozbitka
        for (int i = 0; i < 2; i++) { var s = tratwaP + W(tratwaB * new Vector3((float)(i * Ponton.OdstepTratw), 0, 0)); if (new W3(s.X - zew.Swiat.X, 0, s.Z - zew.Swiat.Z).Dl < ZasiegTratwy) return true; }
        return false;
    }

    void WsiadzDoTratwy()
    {
        if (!TratwaJest) return;
        wed.Schowaj(); postawa.Reset(); GlowaPrzes = Vector2.Zero; oczyDojscie = Vector3.Zero;
        var (p, yaw) = SiedziWTratwie(MiejsceWTratwie(ja)); zew!.WTratwie(p, RamaKlatki());
        var doSam = pozKlatki - p;             // pierwsze spojrzenie na samolot
        ja.Yaw = Mathf.Wrap((float)Math.Atan2(-doSam.X, -doSam.Z) - KursKlatki(), -Mathf.Pi, Mathf.Pi); ja.Pitch = 0.05f;
        dzwiek.Efekt("zero_plusk", 0.15);
    }

    /// <summary>Co klatkę, z KrokPoza; true = gracz siedzi w tratwie albo właśnie do niej schodzi.</summary>
    bool KrokTratwy(double dt)
    {
        PolozTratwe(dt);
        if (SamolotOpuszczony && TratwaJest && !naBazie && rejs == null && !MojeZdrowie().Zabity && zew!.S is PozaSamolotem.Stan.Wewnatrz or PozaSamolotem.Stan.Stoi)
        {   // piloci kazali opuścić samolot: najpierw z fotela (host musi to potwierdzić), potem do tratwy
            if (MojFotel() is int f and >= 0) { if ((zFotelaT -= dt) <= 0) { zFotelaT = 1; StanPrzyFotelu(f); siec.ProsbaOFotel(-1); } }
            else ZacznijPrzejscie(WsiadzDoTratwy);
            return true;
        }
        zFotelaT = 0;
        if (zew!.S != PozaSamolotem.Stan.Tratwa) return false;
        float kurs = KursKlatki(); ja.Yaw = Mathf.Wrap(ja.Yaw - Mathf.Wrap(kurs - kursPoprz, -Mathf.Pi, Mathf.Pi), -Mathf.Pi, Mathf.Pi); kursPoprz = kurs;
        if (!TratwaJest) { zew.DoWody(zew.Swiat, RamaKlatki()); return true; }
        zew.WTratwie(SiedziWTratwie(MiejsceWTratwie(ja)).P, RamaKlatki()); ja.Poz = V3(zew.M);
        dzwiek.PozaPokladem((zew.Swiat - pozKlatki).Dl, 0);
        if (!hud.Pisze && !hud.MenuWidoczne && przejscieT < 0 && Sprawny() && Input.IsActionJustPressed("wlaz") && MoznaWrocic())
            ZacznijPrzejscie(() => { var w = zew.Wlazy.Find(x => x.DoWody && x.Zewn.X > 0 && x.Zewn.Z > 5)!; OtworzWlaz(w); ja.Poz = V3(zew.Wejdz(w)); postawa.Reset(); oczyDojscie = Vector3.Zero; ja.Pitch = 0; });
        return true;
    }
    bool MoznaWrocic() => !SamolotOpuszczony && !SamolotZatonal && OdLukuDoTratwy() <= Ponton.ZasiegZebrania;

    string? PodpowiedzTratwy()
    {
        if (zew!.S == PozaSamolotem.Stan.Tratwa) return MoznaWrocic() ? "E — wróć na pokład prawym włazem burtowym" : "";
        if (DoTratwyZWody()) return "E — wsiądź do tratwy";
        if (zew.S == PozaSamolotem.Stan.Plywa && SamolotZatonal && TratwaJest) return $"Płyń do tratwy: {(zew.Swiat - tratwaP).Dl:F0} m. WASD, Shift — szybciej";
        return null;
    }

    // ---------------- obraz ----------------

    void PolozTratwe(double dt)
    {
        bool jest = TratwaJest;
        if (tratwaW == null) { if (!jest) return; tratwaW = TratwaWizual.Zrob(); AddChild(tratwaW); }
        tratwaW.Visible = jest;
        if (!jest) { tratwaByla = false; return; }
        var t = ostatniaTel!; double x = t[Tel.PontonX], z = t[Tel.PontonZ]; float k = tratwaByla ? 1 - Mathf.Exp(-(float)dt / 0.18f) : 1;
        if (tratwaByla && Math.Abs(x - tratwaP.X) + Math.Abs(z - tratwaP.Z) > 8) k = 1;
        tratwaByla = true;
        // fala pod końcami i burtami obu związanych tratew
        var kr = new Basis(Vector3.Up, -t[Tel.PontonKurs]); float sx = (float)Ponton.OdstepTratw / 2;
        double H(float a, float b) { var o = kr * new Vector3(sx + a, 0, b); return Fala(x + o.X, z + o.Z); }
        double p = H(0, -1.5f), r = H(0, 1.5f), l = H(-1.6f, 0), pr = H(1.6f, 0);
        var cel = kr * new Basis(Vector3.Right, (float)Math.Atan((p - r) / 3.0)) * new Basis(Vector3.Back, (float)Math.Atan((pr - l) / 3.2));
        var srodek = new W3(x, (p + r + l + pr) / 4 - (cel * new Vector3(sx, 0, 0)).Y, z);
        tratwaP += (srodek - tratwaP) * k;
        tratwaB = new Basis(tratwaB.GetRotationQuaternion().Slerp(cel.GetRotationQuaternion(), k));
    }

    /// <summary>Siedzi na burcie, nogi do środka, jedna ręka na linie burtowej; głowa patrzy tam, gdzie gracz.</summary>
    void AwatarWTratwie(Node3D a, InfoGracza g)
    {
        if (ragdolle.Remove(a)) PrzywrocCzesci(a);
        int nr = MiejsceWTratwie(g); var (p, yaw) = SiedziWTratwie(nr); float u = Mathf.Sin((float)czasGry * 0.7f + nr * 1.9f);
        UstawAwatar(a, -1, Vector3.Zero, 0, 0, true);
        float garb = 0.12f + 0.05f * (nr % 3) + 0.015f * u;
        foreach (var (l, zn) in new[] { ("L", -1f), ("P", 1f) })
        {
            float ugiecie = 0.12f * ((nr * 7 + (zn > 0 ? 3 : 0)) % 3);
            if (a.GetNodeOrNull<Node3D>("Udo" + l) is Node3D ud) ud.Rotation = new Vector3(1.38f + 0.1f * ugiecie, 0, 0.10f * zn);
            if (a.GetNodeOrNull<Node3D>($"Udo{l}/Lydka") is Node3D ly) ly.Rotation = new Vector3(-1.30f + ugiecie, 0, 0);
            bool lina = zn > 0 == (nr % 2 == 0);
            if (a.GetNodeOrNull<Node3D>("Biodra/Reka" + l) is Node3D rk) rk.Rotation = lina ? new Vector3(0.05f, 0, 0.35f * zn) : new Vector3(0.75f, 0, -0.08f * zn);
            if (a.GetNodeOrNull<Node3D>($"Biodra/Reka{l}/Przedramie") is Node3D pr) pr.Rotation = new Vector3(lina ? 0.15f : 0.45f, 0, 0);
        }
        if (a.GetNodeOrNull<Node3D>("Biodra") is Node3D bi) bi.Rotation = new Vector3(-garb, 0, 0);
        var b = tratwaB * new Basis(Vector3.Up, yaw);
        if (a.GetNodeOrNull<Node3D>("Biodra/Glowa") is Node3D gl)
        {
            float przod = Mathf.Atan2(-(b * Vector3.Forward).X, -(b * Vector3.Forward).Z), wzrok = g.Fotel == FotelTratwy ? przod + 0.5f * Mathf.Sin((float)czasGry * 0.23f + nr * 2.1f) : KursKlatki() + g.Yaw;
            gl.Rotation = new Vector3(Mathf.Clamp((g.Fotel == FotelTratwy ? 0 : g.Pitch) + garb, -0.9f, 1.1f), Mathf.Clamp(Mathf.Wrap(wzrok - przod, -Mathf.Pi, Mathf.Pi), -1.3f, 1.3f), 0);
        }
        var r = RamaKlatki(); var q = SamolotWizual.Kwat(r.Q).Inverse();
        a.Transform = new Transform3D(new Basis(q) * b, V3(r.Model(p)) - q * (b * new Vector3(0, HBiodra, 0)));
        skoczkowie.Remove(a);
    }

    /// <summary>Lina kotwiczna od dziobu w głąb i lina tratwy do prawego włazu.</summary>
    void LinyNaWodzie(W3 poz, Kw q, float[] t)
    {
        var r = new Rama(poz, q, sim.SrodekMasyModelu, vKlatki); bool jest = t.Length >= Tel.Ile;
        bool kotw = jest && ((int)t[Tel.Kotwica] & 1) != 0;
        if (kotw)
        {
            if (linaKotw == null) AddChild(linaKotw = new Lina(0.026f, new Color(0.66f, 0.58f, 0.40f)));
            var od = r.Swiat(new W3(0, 2.05, 0.05));   // luk kotwiczny w dziobie pod wieżyczką (miejsce przewłoki zgadnięte)
            linaKotw.Ustaw(LinaKotwicy.Punkty(od, new W3(t[Tel.KotwicaX], -Samolot.KotwicaGlebokosc, t[Tel.KotwicaZ]), Samolot.KotwicaLina, 14).ConvertAll(p => SamolotWizual.Wek(p - poczatek)));
        }
        else if (linaKotw != null) linaKotw.Visible = false;
        if (tratwaW != null) tratwaW.Transform = new Transform3D(tratwaB, SamolotWizual.Wek(tratwaP - poczatek));
        if (jest && (int)t[Tel.Ponton] == 1 && tratwaByla)
        {
            if (linaTratwy == null) AddChild(linaTratwy = new Lina(0.014f, new Color(0.62f, 0.56f, 0.42f)));
            var a = SamolotWizual.Wek(r.Swiat(Ponton.Luk + new W3(0.02, -0.45, 0)) - poczatek);
            var b = SamolotWizual.Wek(tratwaP - poczatek) + tratwaB * new Vector3(0, 0.36f, -(float)Ponton.Dlugosc / 2 + 0.1f);
            float zwis = Mathf.Sqrt(Mathf.Max(0, (float)(Ponton.Lina * Ponton.Lina) - a.DistanceSquaredTo(b))) * 0.35f; var l = new List<Vector3>();
            for (int i = 0; i <= 16; i++) { float u = i / 16f; l.Add(a.Lerp(b, u) + Vector3.Down * zwis * 4 * u * (1 - u)); }
            linaTratwy.Ustaw(l);
        }
        else if (linaTratwy != null) linaTratwy.Visible = false;
    }
}
