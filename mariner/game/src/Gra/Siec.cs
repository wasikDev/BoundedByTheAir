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
    public int Rana;                 // 0 zdrowy, 1 ranny, 2 ciężko ranny, 3 zabity (Sim/RanyZalogi.cs; liczy host)
    // od 2026-12-21: postawa przy przeciążeniach (Sim/PostawaZalogi.cs): 0 stoi, 1 leży, 2 leci, 3 wisi na rękach;
    // środek ciała (kula) w układzie modelu i obniżenie oczu stojącego (przykucnięcie przy dużym g)
    public byte Postawa;
    public Vector3 Srodek;
    public float Obnizenie;
    public byte Latarka;             // Gra/Latarka.cs: 0 wyłączona, 1 czerwona, 2 biała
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
    /// <summary>Boty na wolnych stanowiskach (Gra/Boty.cs): klucz = fotel, Id = IdBota(fotel) &lt; 0. Host ustala, klienci dostają w liście i pozach.
    /// Nie są graczami: nie zajmują fotela (gracz siada, bot ustępuje), nie liczą się do „graczy”.</summary>
    public readonly Dictionary<int, InfoGracza> Boty = new();
    public static long IdBota(int fotel) => -100 - fotel;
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
    public event Action<int, bool, int>? OgienOdebrany;       // wszyscy: km nr, spust, stan skrzynki (Km.Pakuj) od innego strzelca
    public event Action<float[]>? DziuryOdebrane;             // klienci: lista dziur w poszyciu od hosta (x, y, z, promień)
    public event Action<long, int, Vector3>? NaprawaOdebrana;  // host: gracz skończył naprawę instalacji nr w miejscu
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
                if (g.Fotel >= 0)
                {   // zerwane połączenie (np. Hamachi): stanowisko czeka na tego samego gracza (po nazwie)
                    Rezerwacje[g.Nazwa.ToLowerInvariant()] = (g.Fotel, Teraz());
                    WyslijMeldunek($"{g.Nazwa} stracił połączenie — stanowisko czeka {RezerwacjaS / 60:F0} min.");
                }
                else WyslijMeldunek($"{g.Nazwa} opuścił grę.");
            }
            Gracze.Remove(id);
            WyslijListe();
        };
        Multiplayer.ConnectedToServer += () =>
        {
            Status = ponawiam ? "Połączono ponownie" : "Połączono z hostem";
            ponawiam = false; bylPolaczony = true;
            RpcId(1, MethodName.Przedstaw, NazwaLokalna);
        };
        Multiplayer.ConnectionFailed += () =>
        {
            if (ponawiam && Teraz() < ponawiamDo) { Zamknij(); nastepnaProba = Teraz() + 3; return; }
            ponawiam = false;
            Status = bylPolaczony ? "Nie udało się wrócić do gry (host niedostępny)" : "Nie udało się połączyć (adres, Hamachi, zapora Windows, port UDP 24680)";
            Zamknij(); Rozlaczono?.Invoke(Status);
        };
        Multiplayer.ServerDisconnected += () =>
        {
            Gracze.Clear(); Boty.Clear(); Zamknij();
            if (bylPolaczony && ostatniAdres != "") { ZacznijPonawiac(); return; }   // zerwanie w trakcie gry: próbujemy wrócić
            Status = "Host zakończył grę albo połączenie zerwane"; Rozlaczono?.Invoke(Status);
        };
    }

    // ---------------- ponowne dołączenie ----------------
    public const double RezerwacjaS = 180;          // jak długo stanowisko czeka na gracza po zerwaniu
    public const double PonawiajS = 120;            // jak długo klient próbuje wrócić
    public readonly Dictionary<string, (int Fotel, double Czas)> Rezerwacje = new();
    string ostatniAdres = ""; bool bylPolaczony, ponawiam; double ponawiamDo, nastepnaProba;
    public bool Ponawiam => ponawiam;
    static double Teraz() => Time.GetTicksMsec() / 1000.0;

    void ZacznijPonawiac()
    {
        ponawiam = true; ponawiamDo = Teraz() + PonawiajS; nastepnaProba = Teraz() + 1;
        Status = "Połączenie z hostem zerwane — łączę ponownie…";
    }

    /// <summary>Gracz sam wybrał coś w menu: koniec prób powrotu.</summary>
    public void PrzerwijPonawianie() => ponawiam = false;

    /// <summary>Próba (flaga --test-zerwij=s): klient zrywa połączenie, jak przy padnięciu Hamachi.</summary>
    public void SymulujZerwanie()
    {
        if (JestHostem || !Polaczony) return;
        Gracze.Clear(); Boty.Clear(); Zamknij(); ZacznijPonawiac();
    }

    public override void _Process(double delta)
    {
        if (!ponawiam || Teraz() < nastepnaProba) return;
        if (Teraz() > ponawiamDo) { ponawiam = false; Status = "Nie udało się wrócić do gry (host niedostępny)"; Rozlaczono?.Invoke(Status); return; }
        nastepnaProba = Teraz() + 6;   // ENet sam zgłosi porażkę; to tylko zabezpieczenie
        int nr = (int)((PonawiajS - (ponawiamDo - Teraz())) / 3) + 1;
        var p = new ENetMultiplayerPeer();
        if (p.CreateClient(ostatniAdres, Port) == Error.Ok)
        {
            p.Host.Compress(ENetConnection.CompressionMode.RangeCoder);
            Multiplayer.MultiplayerPeer = p;
            Status = $"Połączenie z hostem zerwane — łączę ponownie (próba {nr})…";
        }
    }

    public string NazwaLokalna = "Pilot";

    // pomiar ruchu (flaga --siec-stat): bajty z nagłówkami ENet, licznik zeruje się przy odczycie
    double statT; double statWys, statOdb;
    public string? Statystyka(double teraz)
    {
        if (Multiplayer.MultiplayerPeer is not ENetMultiplayerPeer p || p.Host == null) return null;
        statWys += p.Host.PopStatistic(ENetConnection.HostStatistic.SentData);
        statOdb += p.Host.PopStatistic(ENetConnection.HostStatistic.ReceivedData);
        if (statT == 0) { statT = teraz; statWys = statOdb = 0; return null; }
        if (teraz - statT < 5) return null;
        double dt = teraz - statT;
        string w = $"SIEC {(JestHostem ? "host" : "klient")} graczy={Gracze.Count} wysylane={statWys / dt / 1024:F1} kB/s odbierane={statOdb / dt / 1024:F1} kB/s"
            + (JestHostem ? "" : $" migawka={OstatniRozmiarMigawki} B opoznienie={OpoznienieInterpolacji * 1000:F0} ms rozrzut={rozrzut * 1000:F1} ms ekstrapolacja={100.0 * KlatkiEkstrapolacji / Math.Max(1, KlatkiWszystkie):F1}%");
        KlatkiEkstrapolacji = KlatkiWszystkie = 0;
        statT = teraz; statWys = statOdb = 0;
        return w;
    }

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
        Gracze.Clear(); Boty.Clear();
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
        Gracze.Clear(); Boty.Clear();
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
        ostatniAdres = adres; bylPolaczony = false; ponawiam = false;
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
        string klucz = Gracze[id].Nazwa.ToLowerInvariant();
        UsunStareRezerwacje();
        if (Rezerwacje.TryGetValue(klucz, out var rez) && !Zajety(rez.Fotel))
        {
            Gracze[id].Fotel = rez.Fotel;
            Rezerwacje.Remove(klucz);
            WyslijListe();
            WyslijMeldunek($"{Gracze[id].Nazwa} wrócił na stanowisko.");
            Status = $"Wrócił: {Gracze[id].Nazwa}";
            NowyGracz?.Invoke();
            return;
        }
        WyslijListe();
        WyslijMeldunek($"{Gracze[id].Nazwa} dołączył do załogi.");
        Status = $"Dołączył: {Gracze[id].Nazwa}";
    }

    public void WyslijListe()
    {
        var ms = new MemoryStream(); var w = new BinaryWriter(ms);
        w.Write(Gracze.Count);
        foreach (var g in Gracze.Values) { w.Write(g.Id); w.Write(g.Nazwa); w.Write(g.Fotel); w.Write((byte)g.Rana); }
        w.Write(Boty.Count);
        foreach (var f in Boty.Keys) w.Write(f);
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
            long id = r.ReadInt64(); string nazwa = r.ReadString(); int fotel = r.ReadInt32(); int rana = r.ReadByte();
            ids.Add(id);
            if (!Gracze.TryGetValue(id, out var g)) { g = new InfoGracza { Id = id }; Gracze[id] = g; }
            g.Nazwa = nazwa; g.Fotel = fotel; g.Rana = rana;
        }
        foreach (var id in new List<long>(Gracze.Keys)) if (!ids.Contains(id)) Gracze.Remove(id);
        if (r.BaseStream.Position >= r.BaseStream.Length) return;
        int nb = r.ReadInt32();
        var fotele = new HashSet<int>();
        for (int i = 0; i < nb; i++) fotele.Add(r.ReadInt32());
        foreach (var f in new List<int>(Boty.Keys)) if (!fotele.Contains(f)) Boty.Remove(f);
        foreach (var f in fotele) if (!Boty.ContainsKey(f)) Boty[f] = new InfoGracza { Id = IdBota(f), Nazwa = "bot", Fotel = f };
    }

    /// <summary>Klient -> host: własna poza (układ modelu).</summary>
    public void WyslijPoze(InfoGracza ja)
    {
        if (!Polaczony) return;
        if (JestHostem) return;
        RpcId(1, MethodName.Poza, ja.Poz, ja.Yaw, ja.Pitch, (int)ja.Postawa, ja.Srodek, ja.Obnizenie, (int)ja.Latarka);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered, TransferChannel = 2)]
    void Poza(Vector3 poz, float yaw, float pitch, int postawa, Vector3 srodek, float obnizenie, int latarka)
    {
        if (!JestHostem) return;
        if (Gracze.TryGetValue(Multiplayer.GetRemoteSenderId(), out var g))
        { g.Poz = poz; g.Yaw = yaw; g.Pitch = pitch; g.Postawa = (byte)postawa; g.Srodek = srodek; g.Obnizenie = obnizenie; g.Latarka = (byte)latarka; }
    }

    public void WyslijPozy()
    {
        if (!Polaczony || !JestHostem) return;
        var ms = new MemoryStream(); var w = new BinaryWriter(ms);
        w.Write(Gracze.Count);
        foreach (var g in Gracze.Values)
        {
            w.Write(g.Id); w.Write(g.Poz.X); w.Write(g.Poz.Y); w.Write(g.Poz.Z); w.Write(g.Yaw); w.Write(g.Pitch);
            w.Write(g.Postawa); w.Write(g.Srodek.X); w.Write(g.Srodek.Y); w.Write(g.Srodek.Z); w.Write((Half)g.Obnizenie); w.Write(g.Latarka);
        }
        w.Write(Boty.Count);   // boty: fotel (−1 = stoi przy naprawie), pozycja, wzrok (strzelcy: lufa idzie za wzrokiem)
        foreach (var (f, b) in Boty) { w.Write(f); w.Write(b.Fotel); w.Write(b.Poz.X); w.Write(b.Poz.Y); w.Write(b.Poz.Z); w.Write(b.Yaw); w.Write(b.Pitch); }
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
            byte po = r.ReadByte(); var sr = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); float ob = (float)r.ReadHalf(); byte la = r.ReadByte();
            if (id == MojeId) continue;
            if (Gracze.TryGetValue(id, out var g)) { g.Poz = p; g.Yaw = y; g.Pitch = pi; g.Postawa = po; g.Srodek = sr; g.Obnizenie = ob; g.Latarka = la; }
        }
        if (r.BaseStream.Position >= r.BaseStream.Length) return;
        int nb = r.ReadInt32();
        for (int i = 0; i < nb; i++)
        {
            int f = r.ReadInt32(), fot = r.ReadInt32();
            var p = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); float y = r.ReadSingle(), pi = r.ReadSingle();
            if (Boty.TryGetValue(f, out var b)) { b.Fotel = fot; b.Poz = p; b.Yaw = y; b.Pitch = pi; }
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

    void UsunStareRezerwacje()
    {
        foreach (var k in new List<string>(Rezerwacje.Keys)) if (Teraz() - Rezerwacje[k].Czas > RezerwacjaS) Rezerwacje.Remove(k);
    }

    /// <summary>Kto ma zarezerwowane stanowisko (do listy graczy).</summary>
    public string? RezerwacjaFotela(int fotel)
    {
        UsunStareRezerwacje();
        foreach (var (k, v) in Rezerwacje) if (v.Fotel == fotel) return k;
        return null;
    }

    void ObsluzFotel(long id, int fotel)
    {
        if (!Gracze.TryGetValue(id, out var g)) return;
        if (fotel >= 0 && RezerwacjaFotela(fotel) is string r && r != g.Nazwa.ToLowerInvariant()) return;   // czeka na gracza, który stracił połączenie
        if (fotel >= 0) foreach (var x in Gracze.Values) if (x.Fotel == fotel && x.Id != id) return; // zajęty
        if (g.Fotel is 0 or 1) SteryAktywne[g.Fotel] = false;
        g.Fotel = fotel;
        WyslijListe();
    }

    /// <summary>Host: opróżnia fotel (zabity zdjęty przez kolegę).</summary>
    public void ZwolnijFotel(long id) { if (JestHostem) ObsluzFotel(id, -1); }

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
        // ranny pilot steruje słabiej (0,75 / 0,45 siły), zabity wcale (Sim/RanyZalogi.cs)
        double ka = SilaPilota(0), kb = SilaPilota(1);
        bool a = SteryAktywne[0] && ka > 0, b = SteryAktywne[1] && kb > 0;
        if (!a && !b) { cel.Pochylenie = cel.Przechylenie = cel.Kierunek = 0; return; }
        var s0 = SteryFoteli[0]; var s1 = SteryFoteli[1];
        cel.Pochylenie = Math.Clamp((a ? s0.Pochylenie * ka : 0) + (b ? s1.Pochylenie * kb : 0), -1, 1);
        cel.Przechylenie = Math.Clamp((a ? s0.Przechylenie * ka : 0) + (b ? s1.Przechylenie * kb : 0), -1, 1);
        cel.Kierunek = Math.Clamp((a ? s0.Kierunek * ka : 0) + (b ? s1.Kierunek * kb : 0), -1, 1);
        // dźwignie silników, klapy, trymery i zapłon nie idą stąd: są w stanie kabiny (Kabina.cs, od 2026-12-09)
    }

    double SilaPilota(int fotel)
    {
        foreach (var g in Gracze.Values) if (g.Fotel == fotel) return g.Rana switch { 0 => 1, 1 => 0.75, 2 => 0.45, _ => 0 };
        return 0;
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
        // stery, śmigła, ugięcia i profil skrzydła: Half (2 B) wystarcza dla kątów i metrów; flagi w jednym bajcie
        foreach (var v in new[] { z.SterWys, z.Lotki, z.SterKier, z.Klapy, z.OmegaSmigla0, z.OmegaSmigla1, z.UgiecieL, z.UgiecieR, z.PogiecieL, z.PogiecieR }) w.Write((Half)v);
        w.Write((byte)((z.UrwaneL ? 1 : 0) | (z.UrwaneR ? 2 : 0) | (z.PlywakL ? 4 : 0) | (z.PlywakR ? 8 : 0)));
        foreach (var v in z.Profil!) w.Write((Half)v);
        PiszTelemetrie(w, tel);
        Rpc(MethodName.MigawkaStanu, msMig.ToArray());
    }

    /// <summary>Telemetria: maska bitów (1 = float), potem wartości. Half (2 B) dla zwykłych wskazań, float dla dużych
    /// liczb (|v| ≥ 1000: odległości, paliwo, masa) i tych, gdzie liczy się dokładność (zegar, wysokość).</summary>
    static void PiszTelemetrie(BinaryWriter w, float[] tel)
    {
        int n = tel.Length;
        w.Write((ushort)n);   // od 2026-12-21 ponad 255 wartości
        var maska = new byte[(n + 7) / 8];
        for (int i = 0; i < n; i++) if (PotrzebaFloat(i, tel[i])) maska[i / 8] |= (byte)(1 << (i % 8));
        w.Write(maska);
        for (int i = 0; i < n; i++) { if ((maska[i / 8] & (1 << (i % 8))) != 0) w.Write(tel[i]); else w.Write((Half)tel[i]); }
    }

    static bool PotrzebaFloat(int i, float v) => i == Tel.Wys || i == Tel.Zegar || i == Tel.WrogNadT || i >= Tel.Wr0 && i < Tel.Wr0 + Tel.WrIle * Systemy.IleWrogow && (i - Tel.Wr0) % Tel.WrIle is >= Tel.WrX and <= Tel.WrZ || !(Math.Abs(v) < 1000);   // + czas depeszy okrętu (kluczowanie 60 ms); NaN/∞ też jako float

    static float[] CzytajTelemetrie(BinaryReader r)
    {
        int n = r.ReadUInt16();
        var maska = r.ReadBytes((n + 7) / 8);
        var t = new float[n];
        for (int i = 0; i < n; i++) t[i] = (maska[i / 8] & (1 << (i % 8))) != 0 ? r.ReadSingle() : (float)r.ReadHalf();
        return t;
    }

    // bufor interpolacji: opóźnienie dobierane do rozrzutu czasu przychodzenia migawek (Hamachi ma większy niż LAN)
    double rozrzut = 0.01;
    public double StalyBufor;   // > 0: stałe opóźnienie (porównanie ze starym 100 ms), --siec-bufor=ms
    public double OpoznienieInterpolacji => StalyBufor > 0 ? StalyBufor : Math.Clamp(0.06 + 1.2 * rozrzut, 0.07, 0.20);
    public int KlatkiEkstrapolacji, KlatkiWszystkie;

    // próba bez prawdziwej sieci: --siec-opoznienie=ms,rozrzut_ms (klient przetrzymuje migawki)
    public double SymOpoznienie, SymRozrzut;
    readonly List<(double T, byte[] D)> wstrzymane = new();
    readonly Random losSym = new();

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    void MigawkaStanu(byte[] d)
    {
        if (SymOpoznienie > 0 || SymRozrzut > 0)
        {
            double t = Time.GetTicksUsec() / 1e6 + SymOpoznienie + SymRozrzut * (losSym.NextDouble() * 2 - 1);
            wstrzymane.Add((t, d));
            return;
        }
        PrzyjmijMigawke(d);
    }

    public int OstatniRozmiarMigawki;

    void PrzyjmijMigawke(byte[] d)
    {
        OstatniRozmiarMigawki = d.Length;
        var r = new BinaryReader(new MemoryStream(d));
        var m = new Migawka { Czas = r.ReadDouble() };
        m.Poz = new W3(r.ReadDouble(), r.ReadDouble(), r.ReadDouble());
        m.Q = new Kw(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()).Norm();
        m.V = new W3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        float H() => (float)r.ReadHalf();
        m.Wiz = new StanWizualny
        {
            SterWys = H(), Lotki = H(), SterKier = H(), Klapy = H(), OmegaSmigla0 = H(), OmegaSmigla1 = H(), UgiecieL = H(), UgiecieR = H(),
            PogiecieL = H(), PogiecieR = H(),
        };
        byte fl = r.ReadByte();
        m.Wiz.UrwaneL = (fl & 1) != 0; m.Wiz.UrwaneR = (fl & 2) != 0; m.Wiz.PlywakL = (fl & 4) != 0; m.Wiz.PlywakR = (fl & 8) != 0;
        m.Wiz.Profil = new double[2 * Samolot.Wezly];
        for (int i = 0; i < m.Wiz.Profil.Length; i++) m.Wiz.Profil[i] = H();
        m.Tel = CzytajTelemetrie(r);
        double lok = Time.GetTicksUsec() / 1e6;
        double off = m.Czas - lok;
        if (!PrzesuniecieUstalone || Math.Abs(off - PrzesuniecieZegara) > 1.0) { PrzesuniecieZegara = off; PrzesuniecieUstalone = true; }
        else
        {
            rozrzut += (Math.Abs(off - PrzesuniecieZegara) - rozrzut) * 0.05;
            PrzesuniecieZegara += (off - PrzesuniecieZegara) * 0.05;
        }
        if (Bufor.Count > 0 && m.Czas <= Bufor[^1].Czas) { if (m.Czas < Bufor[^1].Czas - 1) Bufor.Clear(); else return; }
        Bufor.Add(m);
        if (Bufor.Count > 40) Bufor.RemoveRange(0, Bufor.Count - 40);
    }

    /// <summary>Klient: stan samolotu w chwili renderu (100 ms za hostem), interpolacja między migawkami.</summary>
    public bool Interpoluj(out Migawka wynik)
    {
        wynik = default;
        if (wstrzymane.Count > 0)
        {
            double teraz = Time.GetTicksUsec() / 1e6;
            wstrzymane.Sort((a, b) => a.T.CompareTo(b.T));
            while (wstrzymane.Count > 0 && wstrzymane[0].T <= teraz) { var d = wstrzymane[0].D; wstrzymane.RemoveAt(0); PrzyjmijMigawke(d); }
        }
        if (Bufor.Count == 0) return false;
        KlatkiWszystkie++;
        double t = Time.GetTicksUsec() / 1e6 + PrzesuniecieZegara - OpoznienieInterpolacji;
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
                // myśliwce: pozycja i obrót też płynnie między migawkami (150 m/s = 5 m skoku co migawkę)
                if (a.Tel != null && b.Tel != null && a.Tel.Length >= Tel.Ile && b.Tel.Length >= Tel.Ile)
                {
                    var t2 = (float[])b.Tel.Clone();
                    for (int w = 0; w < Systemy.IleWrogow; w++)
                    {
                        int o = Tel.Wr0 + Tel.WrIle * w;
                        if (a.Tel[o + Tel.WrEtap] != b.Tel[o + Tel.WrEtap]) continue;
                        for (int k = Tel.WrX; k <= Tel.WrZ; k++) t2[o + k] = (float)(a.Tel[o + k] + (b.Tel[o + k] - a.Tel[o + k]) * u);
                        var ea = new Quaternion(a.Tel[o + Tel.WrQX], a.Tel[o + Tel.WrQY], a.Tel[o + Tel.WrQZ], a.Tel[o + Tel.WrQW]).Normalized();
                        var eb = new Quaternion(b.Tel[o + Tel.WrQX], b.Tel[o + Tel.WrQY], b.Tel[o + Tel.WrQZ], b.Tel[o + Tel.WrQW]).Normalized();
                        var e = ea.Slerp(eb, (float)u);
                        t2[o + Tel.WrQW] = e.W; t2[o + Tel.WrQX] = e.X; t2[o + Tel.WrQY] = e.Y; t2[o + Tel.WrQZ] = e.Z;
                    }
                    wynik.Tel = t2;
                }
                return true;
            }
        }
        // brak nowszej migawki: krótka ekstrapolacja (do 0,25 s)
        KlatkiEkstrapolacji++;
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
    public const int ZdReset = 1, ZdUrwanie = 2, ZdPlywak = 3, ZdNamiar = 4, ZdKontakt = 5;
    public const int PolResetWoda = 1, PolResetPowietrze = 2, PolMasa = 3, PolMorze = 4, PolPauza = 5,
        PolRozruch = 6, PolAwarieLosowe = 7, PolAwariaTeraz = 8, PolNapraw = 9, PolZimnyStart = 10, PolPokazAwarie = 11, PolDepesza = 12, PolNamiar = 13, PolKontakt = 14,
        PolWrog = 15, PolCelownik = 16, PolKotwica = 17, PolPonton = 18, PolPontonOdczep = 19, PolOpusc = 20, PolUderzenie = 21, PolZdejmij = 22;   // 22: zdjęcie zabitego z fotela (arg = fotel)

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
        // wyjątek: uderzenie ciałem o kadłub zgłasza stojący (Sim/PostawaZalogi.cs, rana liczy host)
        if (Gracze.TryGetValue(id, out var g) && (g.Fotel >= 0 || rodzaj is PolUderzenie or PolZdejmij)) PolecenieOdebrane?.Invoke(rodzaj, arg, id);
    }

    // ---------------- ogień km (strzelcy): początek/koniec serii i stan skrzynki; host rozsyła dalej ----------------
    public void WyslijOgien(int bron, bool spust, int stan)
    {
        if (!Polaczony) return;
        if (JestHostem) Rpc(MethodName.Ogien_, MojeId, bron, spust, stan);
        else RpcId(1, MethodName.OgienDoHosta, bron, spust, stan);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 4)]
    void OgienDoHosta(int bron, bool spust, int stan)
    {
        if (!JestHostem) return;
        long id = Multiplayer.GetRemoteSenderId();
        OgienOdebrany?.Invoke(bron, spust, stan);
        Rpc(MethodName.Ogien_, id, bron, spust, stan);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 4)]
    void Ogien_(long od, int bron, bool spust, int stan)
    {
        if (od != MojeId) OgienOdebrany?.Invoke(bron, spust, stan);
    }

    // ---------------- dziury w poszyciu (host → wszyscy) i naprawy instalacji (gracz → host) ----------------
    public void WyslijDziury(float[] d)
    {
        if (Polaczony && JestHostem) Rpc(MethodName.Dziury_, d);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 4)]
    void Dziury_(float[] d) => DziuryOdebrane?.Invoke(d);

    public void WyslijNaprawe(int nr, Vector3 gdzie)
    {
        if (Polaczony && !JestHostem) RpcId(1, MethodName.NaprawaDoHosta, nr, gdzie);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 4)]
    void NaprawaDoHosta(int nr, Vector3 gdzie)
    {
        if (JestHostem) NaprawaOdebrana?.Invoke(Multiplayer.GetRemoteSenderId(), nr, gdzie);
    }
}
