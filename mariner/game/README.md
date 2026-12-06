# game/

Nasza gra (Godot 4.7.2 .NET, C#, .NET 8) — właściciel: Claude. Opis wersji testowej: [../docs/LOT_TESTOWY.md](../docs/LOT_TESTOWY.md).

| Katalog | Zawartość |
| --- | --- |
| `src/Sim/` | fizyka: atmosfera, fale, wiatr, silniki ze śmigłami, aerodynamika pasowa, woda, obciążenia skrzydeł (bez Godota) |
| `src/Gra/` | Godot: świat, wygląd samolotu, gracze i fotele, sieć, HUD, wejście |
| `shadery/` | ocean, chmury, płatowiec (ugięcie skrzydła, urwana część) |
| `assets/samolot/` | model z `tools/models/przygotuj_do_gry.py` + geometria do fizyki |
| `testy/` | testy fizyki w konsoli (`dotnet run -c Release [scenariusz]`) |

Build: `godot --headless --import`, potem `godot --headless --export-release "Windows" build/windows/MarinerPBM3D.exe`
(potrzebne szablony eksportu 4.7.2 mono). Zrzut bez okna: `godot --path . -- --solo --kamera=zewn --zrzut=plik.png --czekaj=6`.
