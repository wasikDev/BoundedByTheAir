// Sieć od pierwszego dnia: host liczy fizykę (host-authoritative), klienci dostają migawki 30 Hz
// i rysują samolot z interpolacją (bufor 100 ms). Każdy gracz sam liczy swój ruch pieszo w kadłubie,
// host przekazuje pozy dalej. Stery wysyła tylko gracz siedzący w fotelu pilota lub drugiego pilota.
using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public class InfoGracza
{
    public long Id;
    public string Nazwa = "";
    public int Fotel = -1;           // −1 stoi, 0 pilot, 1 drugi pilot, 2+ pozostałe stanowiska (bez sterów lotu)
    public Vector3 Poz;              // układ modelu
    public float Yaw, Pitch;
}

public struct Migawka
{
    public double Czas;
    public W3 Poz, V;
    public Kw Q;
    public StanWizualny Wiz;
    public float[] Tel;
}

public partial class Siec : Node
{
    public const int Port = 24680;
    public const int MaxGraczy = 9;
    public readonly Dictionary<long, InfoGracza> Gracze = new();
    public readonly List<Migawka> Bufor = new();
    public readonly Sterowanie[] SteryFoteli = { new(), new() };
    public readonly double[] ZmianaDzwigni = { 0, 0 };
    public readonly bool[] SteryAktywne = { false, false };
    public string Status = "";
    public double PrzesuniecieZegara;   // czas hosta − czas lokalny (klient)
    public bool PrzesuniecieUstalone;
    public event Action<int, int>? ZdarzenieOdebrane;
    public event Action<int, int, long>? PolecenieOdebrane;
    public event Action<int, float>? KabinaZmieniona;        // host: gracz przestawił element kabiny
    public event Action<byte[]>? StanKabinyOdebrany;         // klient: cały stan kabiny od hosta
    public event Action<byte[]>? ZmianyKabinyOdebrane;       // klient: tylko zmienione elementy
    public event Action<string>? MeldunekOdebrany;           // wszyscy: meldunek mechanika
    public event Action<byte[]>? RaportOdebrany;              // wszyscy: omówienie po misji (RaportMisji)
    public event Action<long>? RaportProszony;                // host: gracz chce raport wstępny (klawisz O w locie)
    public event Action<long, float[]>? NawigacjaOdebrana;    // host: wynik arkusza nawigatora do raportu
    public event Action? NowyGracz;                          // host: ktoś dołączył (wyślij mu stan kabiny)
    public event Action<string>? Rozlaczono;                  // klient: host zniknął albo nie udało się połączyć (powrót do menu)

    public bool Polaczony => Multiplayer.MultiplayerPeer != null && Multiplayer.MultiplayerPeer is not OfflineMultiplayerPeer
                             && Multiplayer.MultiplayerPeer.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Connected;
    bool Aktywny => Multiplayer.MultiplayerPeer != null && Multiplayer.MultiplayerPeer.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Connected;
    public bool JestHostem => Aktywny && Multiplayer.IsServer();
    public long MojeId => Aktywny ? Multiplayer.GetUniqueId() : 0;

    public override void _Ready()
    {
        Multiplayer.PeerConnected += id => { if (JestHostem) { Status = $"Dołączył gracz {id}"; NowyGracz?.Invoke(); } };
        Multiplayer.PeerDisconnected += id =>
        {
            if (!JestHostem) return;
            if (Gracze.TryGetValue(id, out var g))
            {   // fotel pilota zwolniony: jego stery przestają działać (inaczej samolot leciałby na ostatnim wychyleniu)
                if (g.Fotel is 0 or 1) SteryAktywne[g.Fotel] = false;
                WyslijMeldunek($"{g.Nazwa} opuścił grę.");
            }
            Gracze.Remove(id);
            WyslijListe();
        };
        Multiplayer.ConnectedToServer += () => { Status = "Połączono z hostem"; RpcId(1, MethodName.Przedstaw, NazwaLokalna); };
        Multiplayer.ConnectionFailed += () => { Status = "Nie udało się połączyć (adres, Hamachi, zapora Windows, port UDP 24680)"; Zamknij(); Rozlaczono?.Invoke(Status); };
        Multiplayer.ServerDisconnected += () => { Status = "Host zakończył grę albo połączenie zerwane"; Gracze.Clear(); Zamknij(); Rozlaczono?.Invoke(Status); };
    }

    public string NazwaLokalna = "Pilot";

    /// <summary>Zamyka połączenie (przed powrotem do menu albo ponownym dołączeniem).</summary>
    public void Zamknij()
    {
        Multiplayer.MultiplayerPeer?.Close();
        Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
        Bufor.Clear(); PrzesuniecieUstalone = false;
        SteryAktywne[0] = SteryAktywne[1] = false;
    }

    public void Solo()
    {
        Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
        Gracze.Clear();
        Gracze[1] = new InfoGracza { Id = 1, Nazwa = NazwaLokalna };
        Status = "Lot solo";
    }

    public Error Hostuj(int port = Port)
    {
        var p = new ENetMultiplayerPeer();
        var e = p.CreateServer(port, MaxGraczy - 1);
        if (e != Error.Ok) { Status = $"Nie można otworzyć portu {port}: {e}"; return e; }
        p.Host.Compress(ENetConnection.CompressionMode.RangeCoder);
        Multiplayer.MultiplayerPeer = p;
        Gracze.Clear();
        Gracze[1] = new InfoGracza { Id = 1, Nazwa = NazwaLokalna };
        Status = $"Host na porcie {port}";
        return Error.Ok;
    }

    public Error Polacz(string adres, int port = Port)
    {
        var p = new ENetMultiplayerPeer();
        var e = p.CreateClient(adres, port);
        if (e != Error.Ok) { Status = $"Błąd połączenia: {e}"; return e; }
        p.Host.Compress(ENetConnection.CompressionMode.RangeCoder);
        Multiplayer.MultiplayerPeer = p;
        Bufor.Clear(); PrzesuniecieUstalone = false;
        Status = $"Łączenie z {adres}:{port}…";
        return Error.Ok;
    }

    // ---------------- gracze ----------------
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Przedstaw(string nazwa)
    {
        if (!JestHostem) return;
        long id = Multiplayer.GetRemoteSenderId();
        Gracze[id] = new InfoGracza { Id = id, Nazwa = nazwa.Length > 24 ? nazwa[..24] : nazwa, Poz = new Vector3(0, 2.1f, 6f) };
        WyslijListe();
        WyslijMeldunek($"{Gracze[id].Nazwa} dołączył do załogi.");
        Status = $"Dołączył: {Gracze[id].Nazwa}";
    }

    public void WyslijListe()
    {
        var ms = new MemoryStream(); var w = new BinaryWriter(ms);
        w.Write(Gracze.Count);
        foreach (var g in Gracze.Values) { w.Write(g.Id); w.Write(g.Nazwa); w.Write(g.Fotel); }
        if (Polaczony) Rpc(MethodName.ListaGraczy, ms.ToArray());
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void ListaGraczy(byte[] dane)
    {
        var r = new BinaryReader(new MemoryStream(dane));
        int n = r.ReadInt32();
        var ids = new HashSet<long>();
        for (int i = 0; i < n; i++)
        {
            long id = r.ReadInt64(); string nazwa = r.ReadString(); int fotel = r.ReadInt32();
            ids.Add(id);
            if (!Gracze.TryGetValue(id, out var g)) { g = new InfoGracza { Id = id }; Gracze[id] = g; }
            g.Nazwa = nazwa; g.Fotel = fotel;
        }
        foreach (var id in new List<long>(Gracze.Keys)) if (!ids.Contains(id)) Gracze.Remove(id);
    }

    /// <summary>Klient -> host: własna poza (układ modelu).</summary>
    public void WyslijPoze(InfoGracza ja)
    {
        if (!Polaczony) return;
        if (JestHostem) return;
        RpcId(1, MethodName.Poza, ja.Poz, ja.Yaw, ja.Pitch);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered, TransferChannel = 2)]
    void Poza(Vector3 poz, float yaw, float pitch)
    {
        if (!JestHostem) return;
        if (Gracze.TryGetValue(Multiplayer.GetRemoteSenderId(), out var g)) { g.Poz = poz; g.Yaw = yaw; g.Pitch = pitch; }
    }

    public void WyslijPozy()
    {
        if (!Polaczony || !JestHostem) return;
        var ms = new MemoryStream(); var w = new BinaryWriter(ms);
        w.Write(Gracze.Count);
        foreach (var g in Gracze.Values) { w.Write(g.Id); w.Write(g.Poz.X); w.Write(g.Poz.Y); w.Write(g.Poz.Z); w.Write(g.Yaw); w.Write(g.Pitch); }
        Rpc(MethodName.Pozy, ms.ToArray());
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered, TransferChannel = 2)]
    void Pozy(byte[] dane)
    {
        var r = new BinaryReader(new MemoryStream(dane));
        int n = r.ReadInt32();
        for (int i = 0; i < n; i++)
        {
            long id = r.ReadInt64(); var p = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); float y = r.ReadSingle(), pi = r.ReadSingle();
            if (id == MojeId) continue;
            if (Gracze.TryGetValue(id, out var g)) { g.Poz = p; g.Yaw = y; g.Pitch = pi; }
        }
    }

    // ---------------- fotele ----------------
    public void ProsbaOFotel(int fotel)
    {
        if (JestHostem) ObsluzFotel(1, fotel);
        else if (Polaczony) RpcId(1, MethodName.Fotel, fotel);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Fotel(int fotel)
    {
        if (JestHostem) ObsluzFotel(Multiplayer.GetRemoteSenderId(), fotel);
    }

    void ObsluzFotel(long id, int fotel)
    {
        if (!Gracze.TryGetValue(id, out var g)) return;
        if (fotel >= 0) foreach (var x in Gracze.Values) if (x.Fotel == fotel && x.Id != id) return; // zajęty
        if (g.Fotel is 0 or 1) SteryAktywne[g.Fotel] = false;
        g.Fotel = fotel;
        WyslijListe();
    }

    // ---------------- stery ----------------
    public void WyslijStery(int fotel, Sterowanie s)
    {
        if (JestHostem) { PrzyjmijStery(fotel, s); return; }
        if (Polaczony) RpcId(1, MethodName.Stery, Pakuj(s));
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered, TransferChannel = 1)]
    void Stery(byte[] dane)
    {
        if (!JestHostem) return;
        if (!Gracze.TryGetValue(Multiplayer.GetRemoteSenderId(), out var g) || g.Fotel is < 0 or > 1) return;
        var s = new Sterowanie();
        Rozpakuj(dane, s);
        PrzyjmijStery(g.Fotel, s);
    }

    void PrzyjmijStery(int fotel, Sterowanie s)
    {
        var poprz = SteryFoteli[fotel];
        bool zmiana = Math.Abs(poprz.Przepustnica[0] - s.Przepustnica[0]) + Math.Abs(poprz.Przepustnica[1] - s.Przepustnica[1])
                      + Math.Abs(poprz.Obroty[0] - s.Obroty[0]) + Math.Abs(poprz.Obroty[1] - s.Obroty[1]) + Math.Abs(poprz.Klapy - s.Klapy)
                      + Math.Abs(poprz.TrymWys - s.TrymWys) + Math.Abs(poprz.TrymKier - s.TrymKier) > 1e-4
                      || poprz.Choragiewka[0] != s.Choragiewka[0] || poprz.Choragiewka[1] != s.Choragiewka[1]
                      || poprz.Zaplon[0] != s.Zaplon[0] || poprz.Zaplon[1] != s.Zaplon[1];
        if (zmiana) ZmianaDzwigni[fotel] = Time.GetTicksMsec() / 1000.0;
        poprz.Kopiuj(s);
        SteryAktywne[fotel] = true;
    }

    /// <summary>Host: łączy stery obu foteli (wolanty i pedały sprzężone mechanicznie, dźwignie wspólne).</summary>
    public void ZlozStery(Sterowanie cel)
    {
        bool a = SteryAktywne[0] && Zajety(0), b = SteryAktywne[1] && Zajety(1);
        if (!a && !b) { cel.Pochylenie = cel.Przechylenie = cel.Kierunek = 0; return; }
        var s0 = SteryFoteli[0]; var s1 = SteryFoteli[1];
        cel.Pochylenie = Math.Clamp((a ? s0.Pochylenie : 0) + (b ? s1.Pochylenie : 0), -1, 1);
        cel.Przechylenie = Math.Clamp((a ? s0.Przechylenie : 0) + (b ? s1.Przechylenie : 0), -1, 1);
        cel.Kierunek = Math.Clamp((a ? s0.Kierunek : 0) + (b ? s1.Kierunek : 0), -1, 1);
        // dźwignie silników, klapy, trymery i zapłon nie idą stąd: są w stanie kabiny (Kabina.cs, od 2026-12-09)
    }

    bool Zajety(int fotel) { foreach (var g in Gracze.Values) if (g.Fotel == fotel) return true; return false; }

    static byte[] Pakuj(Sterowanie s)
    {
        var ms = new MemoryStream(64); var w = new BinaryWriter(ms);
        w.Write((float)s.Pochylenie); w.Write((float)s.Przechylenie); w.Write((float)s.Kierunek);
        for (int i = 0; i < 2; i++) { w.Write((float)s.Przepustnica[i]); w.Write((float)s.Obroty[i]); w.Write(s.Choragiewka[i]); w.Write(s.Zaplon[i]); }
        w.Write((float)s.Klapy); w.Write((float)s.TrymWys); w.Write((float)s.TrymKier);
        return ms.ToArray();
    }

    static void Rozpakuj(byte[] d, Sterowanie s)
    {
        var r = new BinaryReader(new MemoryStream(d));
        s.Pochylenie = Math.Clamp(r.ReadSingle(), -1, 1); s.Przechylenie = Math.Clamp(r.ReadSingle(), -1, 1); s.Kierunek = Math.Clamp(r.ReadSingle(), -1, 1);
        for (int i = 0; i < 2; i++) { s.Przepustnica[i] = Math.Clamp(r.ReadSingle(), 0, 1); s.Obroty[i] = Math.Clamp(r.ReadSingle(), 0, 1); s.Choragiewka[i] = r.ReadBoolean(); s.Zaplon[i] = r.ReadBoolean(); }
        s.Klapy = Math.Clamp(r.ReadSingle(), 0, 1); s.TrymWys = Math.Clamp(r.ReadSingle(), -1, 1); s.TrymKier = Math.Clamp(r.ReadSingle(), -1, 1);
    }

    // ---------------- migawki stanu samolotu ----------------
    readonly MemoryStream msMig = new(512);

    public void WyslijMigawke(Samolot s, float[] tel)
    {
        if (!Polaczony || !JestHostem) return;
        msMig.SetLength(0);
        var w = new BinaryWriter(msMig);
        w.Write(s.Czas);
        w.Write(s.Poz.X); w.Write(s.Poz.Y); w.Write(s.Poz.Z);
        w.Write((float)s.Q.W); w.Write((float)s.Q.X); w.Write((float)s.Q.Y); w.Write((float)s.Q.Z);
        w.Write((float)s.V.X); w.Write((float)s.V.Y); w.Write((float)s.V.Z);
        var z = StanWizualny.Z(s);
        w.Write((float)z.SterWys); w.Write((float)z.Lotki); w.Write((float)z.SterKier); w.Write((float)z.Klapy);
        w.Write((float)z.OmegaSmigla0); w.Write((float)z.OmegaSmigla1); w.Write((float)z.UgiecieL); w.Write((float)z.UgiecieR);
        w.Write(z.UrwaneL); w.Write(z.UrwaneR);
        w.Write((float)z.PogiecieL); w.Write((float)z.PogiecieR); w.Write(z.PlywakL); w.Write(z.PlywakR);
        foreach (var v in z.Profil!) w.Write((float)v);
        w.Write((byte)tel.Length);
        foreach (var f in tel) w.Write(f);
        Rpc(MethodName.MigawkaStanu, msMig.ToArray());
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    void MigawkaStanu(byte[] d)
    {
        var r = new BinaryReader(new MemoryStream(d));
        var m = new Migawka { Czas = r.ReadDouble() };
        m.Poz = new W3(r.ReadDouble(), r.ReadDouble(), r.ReadDouble());
        m.Q = new Kw(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()).Norm();
        m.V = new W3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        m.Wiz = new StanWizualny
        {
            SterWys = r.ReadSingle(), Lotki = r.ReadSingle(), SterKier = r.ReadSingle(), Klapy = r.ReadSingle(),
            OmegaSmigla0 = r.ReadSingle(), OmegaSmigla1 = r.ReadSingle(), UgiecieL = r.ReadSingle(), UgiecieR = r.ReadSingle(),
            UrwaneL = r.ReadBoolean(), UrwaneR = r.ReadBoolean(),
            PogiecieL = r.ReadSingle(), PogiecieR = r.ReadSingle(), PlywakL = r.ReadBoolean(), PlywakR = r.ReadBoolean(),
        };
        m.Wiz.Profil = new double[2 * Samolot.Wezly];
        for (int i = 0; i < m.Wiz.Profil.Length; i++) m.Wiz.Profil[i] = r.ReadSingle();
        int n = r.ReadByte(); m.Tel = new float[n];
        for (int i = 0; i < n; i++) m.Tel[i] = r.ReadSingle();
        double lok = Time.GetTicksUsec() / 1e6;
        double off = m.Czas - lok;
        if (!PrzesuniecieUstalone || Math.Abs(off - PrzesuniecieZegara) > 1.0) { PrzesuniecieZegara = off; PrzesuniecieUstalone = true; }
        else PrzesuniecieZegara += (off - PrzesuniecieZegara) * 0.05;
        if (Bufor.Count > 0 && m.Czas <= Bufor[^1].Czas) { if (m.Czas < Bufor[^1].Czas - 1) Bufor.Clear(); else return; }
        Bufor.Add(m);
        if (Bufor.Count > 40) Bufor.RemoveRange(0, Bufor.Count - 40);
    }

    /// <summary>Klient: stan samolotu w chwili renderu (100 ms za hostem), interpolacja między migawkami.</summary>
    public bool Interpoluj(out Migawka wynik)
    {
        wynik = default;
        if (Bufor.Count == 0) return false;
        double t = Time.GetTicksUsec() / 1e6 + PrzesuniecieZegara - 0.10;
        if (t <= Bufor[0].Czas) { wynik = Bufor[0]; return true; }
        for (int i = 0; i < Bufor.Count - 1; i++)
        {
            var a = Bufor[i]; var b = Bufor[i + 1];
            if (t >= a.Czas && t <= b.Czas)
            {
                double u = (t - a.Czas) / Math.Max(1e-6, b.Czas - a.Czas);
                wynik = b;
                wynik.Czas = t;
                wynik.Poz = a.Poz + (b.Poz - a.Poz) * u;
                var qa = SamolotWizual.Kwat(a.Q); var qb = SamolotWizual.Kwat(b.Q);
                var q = qa.Slerp(qb, (float)u);
                wynik.Q = new Kw(q.W, q.X, q.Y, q.Z);
                return true;
            }
        }
        // brak nowszej migawki: krótka ekstrapolacja (do 0,25 s)
        var l = Bufor[^1];
        double dt = Math.Min(t - l.Czas, 0.25);
        wynik = l; wynik.Czas = l.Czas + dt; wynik.Poz = l.Poz + l.V * dt;
        return true;
    }

    // ---------------- kabina (od 2026-12-09): wspólny stan przełączników, liczony u hosta ----------------
    public void UstawElement(int idx, float v)
    {
        if (JestHostem || !Polaczony) { KabinaZmieniona?.Invoke(idx, v); return; }
        RpcId(1, MethodName.Element, idx, v);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 3)]
    void Element(int idx, float v)
    {
        if (!JestHostem || idx < 0 || idx >= Kabina.Ile || !Gracze.ContainsKey(Multiplayer.GetRemoteSenderId())) return;
        KabinaZmieniona?.Invoke(idx, v);
    }

    public void WyslijKabine(byte[] stan)
    {
        if (Polaczony && JestHostem) Rpc(MethodName.Kabina_, stan);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 3)]
    void Kabina_(byte[] stan) => StanKabinyOdebrany?.Invoke(stan);

    /// <summary>Host: tylko zmienione elementy kabiny (pary indeks u16 + wartość f32), ten sam kanał co pełny stan, więc kolejność się zgadza.</summary>
    public void WyslijKabineZmiany(byte[] zmiany)
    {
        if (Polaczony && JestHostem) Rpc(MethodName.KabinaZmiany_, zmiany);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 3)]
    void KabinaZmiany_(byte[] zmiany) => ZmianyKabinyOdebrane?.Invoke(zmiany);

    public void WyslijMeldunek(string tekst)
    {
        MeldunekOdebrany?.Invoke(tekst);
        if (Polaczony && JestHostem) Rpc(MethodName.Meldunek, tekst);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 3)]
    void Meldunek(string tekst) => MeldunekOdebrany?.Invoke(tekst);

    // ---------------- omówienie po misji ----------------
    /// <summary>Host: raport do wszystkich (id = 0) albo do jednego gracza.</summary>
    public void WyslijRaport(byte[] raport, long id = 0)
    {
        if (id == 0 || id == MojeId) RaportOdebrany?.Invoke(raport);
        if (!Polaczony || !JestHostem) return;
        if (id == 0) Rpc(MethodName.Raport_, raport);
        else if (id != MojeId) RpcId(id, MethodName.Raport_, raport);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 3)]
    void Raport_(byte[] raport) => RaportOdebrany?.Invoke(raport);

    public void ProsbaORaport()
    {
        if (JestHostem || !Polaczony) RaportProszony?.Invoke(MojeId == 0 ? 1 : MojeId);
        else RpcId(1, MethodName.ChceRaport);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 3)]
    void ChceRaport() { if (JestHostem) RaportProszony?.Invoke(Multiplayer.GetRemoteSenderId()); }

    /// <summary>Nawigator → host: błędy zliczenia drogi (km) i liczba pozycji ustalonych.</summary>
    public void WyslijNawigacje(float[] dane)
    {
        if (JestHostem || !Polaczony) { NawigacjaOdebrana?.Invoke(MojeId == 0 ? 1 : MojeId, dane); return; }
        RpcId(1, MethodName.Nawigacja_, dane);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 3)]
    void Nawigacja_(float[] dane) { if (JestHostem && dane.Length >= 5) NawigacjaOdebrana?.Invoke(Multiplayer.GetRemoteSenderId(), dane); }

    // ---------------- zdarzenia i polecenia ----------------
    public const int ZdReset = 1, ZdUrwanie = 2, ZdPlywak = 3;
    public const int PolResetWoda = 1, PolResetPowietrze = 2, PolMasa = 3, PolMorze = 4, PolPauza = 5,
        PolRozruch = 6, PolAwarieLosowe = 7, PolAwariaTeraz = 8, PolNapraw = 9, PolZimnyStart = 10, PolPokazAwarie = 11;

    public void WyslijZdarzenie(int rodzaj, int arg)
    {
        ZdarzenieOdebrane?.Invoke(rodzaj, arg);
        if (Polaczony && JestHostem) Rpc(MethodName.Zdarzenie, rodzaj, arg);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Zdarzenie(int rodzaj, int arg)
    {
        if (rodzaj == ZdReset) Bufor.Clear();
        ZdarzenieOdebrane?.Invoke(rodzaj, arg);
    }

    public void WyslijPolecenie(int rodzaj, int arg)
    {
        if (JestHostem) PolecenieOdebrane?.Invoke(rodzaj, arg, 1);
        else if (Polaczony) RpcId(1, MethodName.Polecenie, rodzaj, arg);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Polecenie(int rodzaj, int arg)
    {
        if (!JestHostem) return;
        long id = Multiplayer.GetRemoteSenderId();
        // polecenia testowe może wydać tylko gracz w fotelu pilota lub drugiego pilota
        if (Gracze.TryGetValue(id, out var g) && g.Fotel >= 0) PolecenieOdebrane?.Invoke(rodzaj, arg, id);
    }
}
