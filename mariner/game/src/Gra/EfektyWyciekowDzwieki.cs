// Nagrania ElevenLabs z etapu 3 (2026-12-20, assets/audio/biblioteka/): ogień silnika i ogień w kadłubie zamiast syntezy,
// gaśnica CO2 przy gaszeniu, woda wlewająca się przez przeciek, ręczna pompa zęzowa. Brak pliku = jak dawniej.
// Wszystko z telemetrii i stanu kabiny, więc host i klienci słyszą to samo bez nowego ruchu w sieci.
using Godot;
using Mariner.Sim;

namespace Mariner.Gra;

public partial class EfektyWyciekow
{
    AudioStreamPlayer3D? gasnicaDzw, przeciekDzw, pompaDzw;
    readonly float[] gasnicePoprz = new float[4];
    readonly float[] wodaPoprz = new float[5];
    double gasiCzas, leciCzas;

    static AudioStream? Nagr(string n, bool petla)
    {
        var p = $"res://assets/audio/biblioteka/{n}.ogg";
        if (!ResourceLoader.Exists(p) || GD.Load<AudioStream>(p) is not AudioStreamOggVorbis o) return null;
        o.Loop = petla;
        return o;
    }

    /// <summary>Wołane z budowy dźwięków: podmienia syntezę ognia i dokłada nowe pętle.</summary>
    void ZbudujNagrania()
    {
        if (Nagr("ogien_silnik", true) is AudioStream os) foreach (var a in ogienDzw) { a.Stream = os; a.VolumeDb = 4; }
        if (Nagr("ogien_kadlub", true) is AudioStream ok) { ogienKadDzw.Stream = ok; ogienKadDzw.VolumeDb = 2; }
        AudioStreamPlayer3D? G(string n, Vector3 poz, float db, float zasieg)
        {
            if (Nagr(n, true) is not AudioStream s) return null;
            var a = new AudioStreamPlayer3D { Stream = s, Bus = Ustawienia.SzynaEfekty, Position = poz, VolumeDb = db, UnitSize = 3, MaxDistance = zasieg };
            AddChild(a);
            return a;
        }
        gasnicaDzw = G("gasnica", new Vector3(0, 2.6f, 6f), 2, 40);
        przeciekDzw = G("woda_przeciek", new Vector3(0, 0.9f, 8f), 0, 40);
        pompaDzw = G("pompa_zezowa", Kokpit.OsPompyZezy, -2, 30);   // jedno nagranie dla obu pomp ręcznych (KokpitPompy.cs)
    }

    /// <summary>Co klatkę, po Aktualizuj: gaśnica (ubywa CO2), przeciek (przybywa wody w przedziale przecieku), pompa zęzowa (dźwignia).</summary>
    public void AktualizujNagrania(float[]? t, StanKabiny? k, double dt)
    {
        if (t == null || t.Length < Tel.Ile) return;
        bool gasi = false;
        for (int g = 0; g < 4; g++) { gasi |= t[Tel.Gasnica0 + g] < gasnicePoprz[g] - 1e-4f; gasnicePoprz[g] = t[Tel.Gasnica0 + g]; }
        gasiCzas = gasi ? 0.25 : gasiCzas - dt;   // migawki przychodzą rzadziej niż klatki: trzymamy dźwięk chwilę
        if (gasnicaDzw != null)
        {
            if (t[Tel.PozarKad] > 0.01f) { int m = Mathf.Clamp((int)t[Tel.PozarMiejsce], 0, StacjePozaru.Length - 1); gasnicaDzw.Position = new Vector3(0, 2.6f, StacjePozaru[m]); }
            Gra(gasnicaDzw, gasiCzas > 0);
        }
        int pm = (int)t[Tel.PrzeciekMiejsce];
        bool leci = false;
        for (int p = 0; p < 5; p++) { if (p == pm && t[Tel.Woda0 + p] > wodaPoprz[p] + 1e-6f) leci = true; wodaPoprz[p] = t[Tel.Woda0 + p]; }
        leciCzas = leci ? 0.6 : leciCzas - dt;
        if (przeciekDzw != null)
        {
            if (pm >= 0 && pm < 5) przeciekDzw.Position = new Vector3(0, 0.9f, (float)(0.5 * (Systemy.PrzedzialS[pm] + Systemy.PrzedzialS[pm + 1])));
            Gra(przeciekDzw, leciCzas > 0);
        }
        if (pompaDzw != null && k != null)
        {
            bool zeza = k.Wl(Kabina.I("ZEZA_POMPA")), paliwo = k.Wl(Kabina.I("POMPA_PAL_RECZNA"));
            if (zeza || paliwo) pompaDzw.Position = zeza ? Kokpit.OsPompyZezy : Kokpit.OsPompyPaliwa;
            Gra(pompaDzw, zeza || paliwo);
        }
    }
}
