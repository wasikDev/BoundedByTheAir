# Kuchnia (2026-12-26)

Przedział pod pokładem lotniczym, między grodziami 5 i 11. Kod: `Sim/Kuchnia.cs` (palniki i naczynia), `Sim/Prowiant.cs` (skutki),
`Gra/KuchniaGra.cs` (gracz, podawanie, dyżur bota), `Gra/KokpitKuchnia.cs` (żar, para, dźwięk). Model: `assets/stanowiska/KUCHNIA.glb` (GPT, 2026-12-29, w tym samym układzie co dawny ze skryptu); stare bryły usuwa `tools/models/lozka_gpt.py`.
Test: `cd game/testy && dotnet run -c Release -- kuchnia`.

## Jak się tego używa
1. Kliknij pusty imbryk (woda i kawa) albo pusty garnek (puszki z gulaszem).
2. Włącz palnik pokrętłem na kuchence: MEDIUM albo HIGH. Prąd idzie z MAIN BUS 4 u mechanika (tablica 29), palnik bierze do 22 A.
3. Gdy przyjdzie meldunek „Kuchnia: …”, kliknij naczynie, żeby nalać albo nałożyć. W rękach mieszczą się dwie porcje jednego rodzaju.
4. R podaje temu, na kogo patrzysz, człowiekowi albo botowi. Gdy nikogo nie ma obok, R wypija się albo zjada samemu.
5. LOW trzyma ciepło bez przypalania. Zapomniana kawa na HIGH przypala się po ok. 4 minutach wrzenia i trzeba ją wylać (klik).
6. Czekolada z racji leży w kartonie na górnej półce, 12 sztuk na lot.

Dłuższe przeciążenie powyżej 2,4 g albo poniżej 0,05 g wylewa naczynia. Kto upadnie z kubkiem, rozlewa. Kto siada w fotelu, wypija.

## Co to daje
- Człowiek: gorąca kawa grzeje 4 min, gulasz 7 min (+9°C odczuwalnej i szybsze ogrzewanie, `ZimnoZalogi.cs`), trochę spada strach.
- Bot: podnosi się duch i spada strach, bot dziękuje. Tego samego nie weźmie drugi raz przez 15 minut. Wystygłe działa słabiej.
- Gdy w załodze są boty, a w kuchni nie ma ludzi, bot parzy kawę po 8 minutach lotu i potem co 40 minut (wcześniej robiła to sama kuchenka).

## Źródła
- A: przekrój prasowy PBM: kuchenka z dwoma palnikami, czterema pokrętłami i piekarnikiem przy tylnej grodzi, obok niska skrzynia z klapą, wąski stół na cienkich nogach, dwie półki przy prawej burcie, słupek.
- B: SAD s. 85: GALLEY między wręgami 5 i 11. Z tego rysunku (życzenie usera) jest stół w poprzek z siedziskami-skrzyniami z obu stron: blat z 4,01–4,44, 0,65 m nad podłogą, siedziska 0,35 m nad podłogą, niska skrzynia przy przedniej grodzi. Przekrój A ma w tym miejscu stół wzdłuż burty. Zagłębienie podłogi dla kucharza (z 4,80–5,23) jeszcze nie zrobione.
- C: AN 01-35EE-1 (PBM-3D) rys. 23 poz. 15: beczułka z wodą pod otwartą ławką. Do 2026-12-29 stała na lewym blacie (wg AN 01-35ED-1 rys. 2).

## Zgadnięte
Wszystkie wymiary i kolory, szerokość stołu w poprzek (dwie osoby na siedzisko), kształt naczyń i paczek, druga beczułka (rysunek pokazuje jedną na pewno), pasy, kraniki i nogi ławek, karty i zapasy na półkach,
obudowy skrzyń akumulatora i przetwornicy, moc i napięcie kuchenki, czasy gotowania, liczba porcji, wszystkie skutki, próg rozlania, dyżur bota.
Prawe dwa pokrętła i piekarnik są tylko w modelu.

## Zrzuty
`--kuchnia=1` gorące garnki i żar, `2` kawa w ręku, `3` gulasz, `4` czekolada.
