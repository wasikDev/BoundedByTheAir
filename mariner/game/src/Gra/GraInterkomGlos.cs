// Rozmowa głosowa przez interkom: żądanie nadawania, powód odmowy, głośność w słuchawkach (Gra/InterkomGlosNode.cs, Sim/InterkomGlos.cs).
using Godot;
using Mariner.Sim;
using Mariner.Ustawienia;

namespace Mariner.Gra;

public partial class Gra
{
    void InterkomGlosKlatka(float[] tel, double dt)
    {
        string klucz = MojKlucz();
        double napiecie = tel.Length >= Tel.Ile ? tel[Tel.Napiecie] : 0;
        bool klawisz = !hud.Pisze && !hud.MenuWidoczne && Input.IsActionPressed("interkom_ptt");
        bool ptt = Sprawny() && (klawisz || InterkomGlos.PrzyciskFizyczny(sys.K, klucz));
        string brak = InterkomGlos.BrakNadawania(sys.K, klucz, napiecie);
        interkomGlos.Aktualizuj(dt, ptt, brak, InterkomGlos.Slyszalnosc(sys.K, klucz, napiecie), Ustawienia.D);
        string mowia = interkomGlos.Mowia();
        pulpitEkran.GlosNapis = interkomGlos.Stan != "" ? interkomGlos.Stan : mowia != "" ? $"INTERKOM: {mowia} mówi" : "";
    }
}
