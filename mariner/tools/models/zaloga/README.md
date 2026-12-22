# Modele załogi (v01 z 2026-12-22, zaakceptowane; w grze: `game/assets/postacie/ZALOGA.glb`, `game/src/Gra/PostacModel.cs`)

Budowa: `sh pobierz_mh.sh; sh wszystko.sh /tmp/w` (ok. 8 min; `bez_sym` pomija symulacje, `CZ="buty helm"` przelicza wybrane części), potem
`python3 rendery.py /tmp/w/ZALOGA.glb /tmp/w rzad tyl twarze siedzi`. Python 3.13, `pip install bpy==5.3.1 scipy pillow`.

- `cialo.py` ciało 1,75 m, 4 twarze (A–D), szkielet 29 kości: siatka, cele i wagi MakeHuman (zasoby CC0; kodu AGPL nie używamy).
- `ubrania.py`, `sym.py` kombinezon M-426A, koszula, spodnie: symulacja materiału w Blenderze.
- `dodatki.py` kołnierz, pas, kamizelka AN6519-1, buty, włosy, hełm AN-H-15 z goglami AN6530, czapki, słuchawki.
- `czesci.py` uproszczenie, UV, wypalenie normalnych i AO, tekstury. `zloz.py` składa ZALOGA.glb, `rendery.py` stroje i próbne pozy.

GLB: jeden szkielet, osobne siatki do włączania (zestawy strojów: `ZALOGA` w rendery.py). Ok. 25 tys. trójkątów na postać (dalsze LOD robi import Godota), stopy (kostka 0,07) w y=0, podeszwa −0,022, przód −Z.
Kości (_L/_P): Miednica, Brzuch, Klatka, Szyja, Glowa, Obojczyk, Ramie, Przedramie, Dlon, Palce1, Palce2, Kciuk1, Kciuk2, Udo, Lydka, Stopa, PalceStopy.
`rece_A..D` to ramiona do 70% przedramienia: włączać tylko przy krótkim rękawie (pod kombinezonem przebijały przez materiał).
W grze `PostacModel` czyta położenie węzłów awatara (Biodra, Glowa, Reka*, Przedramie, Udo*, Lydka, Stopa) i układa kości; logika ruchu nie zna modelu.
Po podmianie GLB: import w Godocie, w `ZALOGA_*.jpg.import` zostaje `compress/mode=2` (normalne: `normal_map=1`).

Ocenione na oko, bez rysunków z epoki: wymiary i kroje dodatków, kolory, przebarwienia, przydział strojów do stanowisk, twarze (nikogo prawdziwego nie przedstawiają).
Znane drobiazgi: przy siedzeniu zagniecenie w biodrze, kanciasty dekolt podkoszulka, włosy to powłoka, nie pasma.
