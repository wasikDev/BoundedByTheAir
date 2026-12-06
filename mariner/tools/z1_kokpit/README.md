# Generator arkuszy Z1 / KOKPIT (K-1…K-9)

Python 3 + matplotlib. Arkusze A3 (PNG 200 dpi) zapisują się do `/mnt/project-files/pbm3d/z1/kokpit/` (stała `OUT` w `sheets.py`); PNG nie trafiają do repo (LFS).

- `geom.py` — geometria kokpitu (wręgi, podest, fotele, tablica, osłona) w metrach
- `data.py` — wykaz elementów K01–K32 (wymiary, materiał, pewność A/B/C, źródło)
- `views.py` — widoki: A-A, rzut, sufit, B-B, C-C, ściany
- `sheets.py` — K-1…K-4; `k5.py` tablica; `k6.py` pulpit/kwadrant/trymery; `k7.py` fotel/kolumna/pedały; `k89.py` K-8, K-9

Uruchomienie: `python3 sheets.py K1 K2 K3 K4 && python3 k5.py && python3 k6.py && python3 k7.py && python3 k89.py K8 K9` (z dowolnego katalogu).
