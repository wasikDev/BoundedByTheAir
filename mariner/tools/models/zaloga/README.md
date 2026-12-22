# Modele załogi (w budowie, wstrzymane 2026-12-22, nie ma ich w grze)

- `pobierz_mh.sh [katalog]` pobiera siatkę bazową i cele kształtu MakeHuman (zasoby CC0; kodu AGPL nie używamy). Ścieżka: zmienna `MH_DANE`, domyślnie `/tmp/net/mh`.
- `cialo.py` ciało 1,75 m i 4 twarze (A–D); przód −Z po eksporcie, stopy w 0.
- `ubrania.py`, `sym.py` ubrania przez Blender Cloth: kombinezon M-426A, koszula, spodnie. Pierwsza wersja kombinezonu dała dobre fałdy; druga (mniejszy naddatek 4%, szyja przypięta tylko na brzegu) oraz koszula i spodnie jeszcze NIE policzone. Kombinezon v1 liczył się ok. 3 min.
- `dodatki.py` kołnierz, pas, kamizelka AN6519-1, buty, włosy, hełm AN-H-15, gogle AN6530, czapka, słuchawki. Napisane, ani razu NIE uruchomione.
- `scena.py` siatki, światła, rendery. `podglad.py` składa trzy postacie do podglądu (nieuruchomiony, ścieżki w /tmp/w).

Wymaga Pythona 3.13 i `pip install bpy==5.3.1 scipy pillow`.
Dalej: symulacje, podgląd, UV, wypalenie normalnych i AO, tekstury, szkielet z wag MakeHuman, próbne pozy, rendery do akceptacji użytkownika, dopiero potem gra.

Szkielet (_L/_P): Miednica, Brzuch, Klatka, Szyja, Glowa, Obojczyk, Ramie, Przedramie, Dlon, Palce1, Palce2, Kciuk1, Kciuk2, Udo, Lydka, Stopa, PalceStopy.
Czyta obroty dotychczasowych węzłów awatara (Biodra, Glowa, Reka*, Udo*, Lydka); nowe opcjonalne: Reka*/Przedramie (0, −0,29, 0) i Przedramie/Dlon (0, −0,26, 0).
Wymiary dodatków są ocenione na oko, bez rysunków z epoki.
