# Wydajność grafiki — zasady

Pomiary: 2026-12-26, Godot 4.7.2 w chmurze (render programowy), preset Wysokie, 640×360. Liczba klatek na prawdziwej karcie nie była mierzona.

| | przed | po |
|---|---|---|
| Pamięć tekstur | 2296 MB | 943 MB |
| Wywołania rysowania z zewnątrz (35 m), bez cieni | 1305 | 827 |
| Cienie w kabinie pilotów (na wodzie, słońce): wywołania / trójkąty | 900 / 2,16 mln | 444 / 1,19 mln |

## Tekstury
Każda tekstura modelu 3D ma w pliku `.import`: `compress/mode=2`, `compress/high_quality=false`; mapa normalnych także `compress/normal_map=1`.
`high_quality=true` (BC7) daje na napisach i tarczach prawie ten sam obraz, a import całości trwał 9 min zamiast 6 s.
Bez kompresji zostają obrazy interfejsu 2D (`assets/hud`, `APTECZKA_pelna/pusta`).

## Kabina (`src/Gra/KokpitOszczednosc.cs`)
- Część bez własnego zasięgu znika w odległości 100 × jej przekątna (najmniej 14 m); większe niż 1,5 m widać zawsze. Włazy i szybki bez ograniczeń.
- Duże bryły rzucają cień jedną uproszczoną siatką (odchylenie do 2 cm, bez części mniejszych niż 3 cm).
- Wnętrze komór bombowych i ładunek rysują się tylko przy uchylonych drzwiach (`KomoryBombowe.cs`).

Wartości 100×, 1,5 m, 2 cm i 3 cm dobrano na oko i sprawdzono na zrzutach.
