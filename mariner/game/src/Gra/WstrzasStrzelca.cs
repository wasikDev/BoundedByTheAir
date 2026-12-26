// Odczucie strzelania u strzelca (2026-12-22, uwaga z testu we czwórkę: „strzelanie z wieżyczek nie oddaje wrażeń i mocy”).
// Każdy własny strzał uderza w dwie sprężyny z tłumieniem: tułów (oko cofa się i skacze względem broni, więc ramy wieżyczki
// i celownik widocznie latają przed oczami) i głowę (obrót kamery). Celność się nie zmienia: lufa i tor pocisku są z Gra.AktualizujBron,
// a znak kolimatora jest liczony z kierunku patrzenia, więc zostaje na celu. Siłę mnoży suwak „Drgania kabiny” (0 = brak),
// „Komfort kamery” zostawia ćwierć obrotów i połowę przesunięć. Wszystkie wartości liczbowe są zgadnięte.
using System;
using Godot;

namespace Mariner.Gra;

public sealed class WstrzasStrzelca
{
    const float WTulow = 2 * Mathf.Pi * 6, WGlowa = 2 * Mathf.Pi * 8, Tlumienie = 0.35f;   // rad/s: ciało w pasach, głowa na karku
    Vector3 poz, vPoz;     // m, układ patrzenia: +X w prawo, +Y w górę, +Z do tyłu
    Vector3 kat, vKat;     // rad: pochylenie, odchylenie, przechylenie
    readonly Random los = new(17);

    float R() => (float)(los.NextDouble() * 2 - 1);

    /// <summary>Własny strzał. Policzone (1080p, 58°): pierwszy strzał rzuca obrazem o ok. 20 pikseli, potem drży o ok. 5, broń skacze o 3–4 mm. Km burtowy trzymany w rękach kopie pojedynczo mocniej; w wieżyczce dwa km dają ~26 uderzeń/s.</summary>
    public void Strzal(bool wieza)
    {
        float s = wieza ? 1f : 1.35f;
        vPoz += new Vector3(0.25f * R(), 0.15f + 0.40f * R(), 0.50f) * s;
        vKat += new Vector3(0.60f + 0.90f * R(), 0.80f * R(), 0.80f * R()) * s;
    }

    /// <summary>Rzucony członek załogi uderzył o podłogę albo burtę: kier = kierunek uderzenia w układzie patrzenia, v m/s (zgadnięte).</summary>
    public void Uderzenie(Vector3 kier, float v)
    {
        float s = Mathf.Clamp(v / 3f, 0.3f, 1.5f);
        vPoz += kier * (1.6f * s);
        vKat += new Vector3(kier.Z * 1.2f + 0.5f * R(), 0.7f * R(), -kier.X * 1.5f + 0.5f * R()) * s;
    }

    /// <summary>Co klatkę, przed ustawieniem kamery. Stały podkrok, żeby przy 30 i 144 kl./s było tak samo.</summary>
    public void Krok(float dt)
    {
        int n = Math.Clamp((int)Mathf.Ceil(dt * 240), 1, 60);
        float h = Mathf.Min(dt, 0.25f) / n;
        for (int i = 0; i < n; i++)
        {
            vPoz += (-WTulow * WTulow * poz - 2 * Tlumienie * WTulow * vPoz) * h; poz += vPoz * h;
            vKat += (-WGlowa * WGlowa * kat - 2 * Tlumienie * WGlowa * vKat) * h; kat += vKat * h;
        }
        poz = poz.LimitLength(0.035f); kat = kat.LimitLength(0.03f);
    }

    /// <summary>Przesunięcie oka w układzie patrzenia (m).</summary>
    public Vector3 Przesuniecie(bool komfort) => poz * Drgania.Sila * (komfort ? 0.5f : 1);

    /// <summary>Obrót kamery; fov (stopnie, pionowo) — przy przybliżeniu ten sam kąt byłby na ekranie kilka razy większy.</summary>
    public Basis Obrot(bool komfort, float fov)
    {
        var k = kat * Drgania.Sila * (komfort ? 0.25f : 1) * Mathf.Min(1, fov / 58f);
        return k.LengthSquared() < 1e-10f ? Basis.Identity : new Basis(Vector3.Up, k.Y) * new Basis(Vector3.Right, k.X) * new Basis(Vector3.Back, k.Z);
    }
}
