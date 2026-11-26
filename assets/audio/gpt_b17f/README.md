# Dźwięki wnętrza B-17F

50 syntetycznych efektów i warstw tła. Pliki WAV mają format PCM 16-bit, 48 kHz. Dwa tła przestrzenne (silniki i opływ powietrza) są stereofoniczne. Pozostałe efekty są monofoniczne i można je pozycjonować w modelu. Ścieżki są suche lub zawierają krótki pogłos blachy. Barwa jest interpretacją dźwiękową na potrzeby sceny.

## Użycie w Godot

- Kokpit, Kadlub, Interkom: odtwarzaj ponumerowane pliki jednokrotnie. Losuj wariant 01–04 z pominięciem ostatnio odtworzonego. Wciśnięcie i zwolnienie przycisku są oddzielnymi zdarzeniami.
- Tlo: zmiksuj osobno pomruk silników i opływ powietrza. Podczas odsłuchu w kabinie zacznij od warstwy silników, po czym dodawaj słabszy wiatr i drżenie poszycia według potrzeb sceny.
- Wiezyczki: dla wybranego napędu odtwórz start → petla → stop. Start trwa 0,53 s, pętla 4 s, wyhamowanie 0,74 s. Przy zmianie fragmentu na granicy pełnej pętli zachowano ciągłość przebiegu. Przy zatrzymaniu w dowolnej fazie albo przed końcem rozruchu zastosuj krótkie przenikanie około 35–60 ms między aktualnym dźwiękiem a wyhamowaniem, z użyciem dwóch odtwarzaczy.
- Wszystkie pliki z końcówką _petla.wav zawierają znacznik WAV smpl obejmujący cały przebieg. Jeśli po imporcie edytor odtwarza plik tylko raz, wybierz dla niego w opcjach importu Loop Mode → Forward i ponownie zaimportuj. Start i stop mają być odtwarzane jednokrotnie.
- manifest.csv podaje lokalizację, czas, liczbę kanałów, tryb odtwarzania i poziom szczytowy każdego WAV.

## Próbka odsłuchowa

Odsluch_B17F.mp3 trwa 34 sekundy. Od początku słychać silniki i powietrze, od 2 s elementy kokpitu, od 7 s zatrzask, kroki i fotel, od 12 s napęd górny, od 19 s dolny, od 26 s interkom, a od 29 s drżenie poszycia.
