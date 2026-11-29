# B-17F R95 · pulpit podłogowy

B17F_R95_Pulpit_podlogowy.glb to kompletny zespół. Zawiera podstawę, trzy sektory dźwigni i górną płytę przełączników R94. Tekstury górnej płyty są osadzone w GLB, napisy na dolnych listwach i uchwytach są geometrią. Oś +Y w glTF wskazuje górę, -Z przód samolotu. Jednostką jest metr. Początek leży na podłodze, pośrodku stopy o wymiarach 0,395 × 0,839 m.

W R93 środek podstawy Center_Pedestal po zastosowaniu SCALE, OFFSET i PEDESTAL_SHIFT_Z wypada w przybliżeniu w (0, -0,209, -2,960) m w układzie samolotu. To proponowane miejsce umieszczenia korzenia R95 przy skali 1. Przy montażu pod przeskalowanym węzłem Rev2 uwzględnij transformację rodzica. Po osadzeniu sprawdź wolne miejsce przy nogach i widok z obu foteli.

Węzły Throttle_1…4, Prop_1…4 i Mixture_1…4 są osiami obrotu wokół lokalnego X. Ramię, rękojeść i jej oznaczenie należą do tego samego węzła. Kąty spoczynkowe w pliku różnią się dla czytelności podglądu. Ustal kąty docelowe względem osi modelu, bez sumowania z pozycją demonstracyjną. Oznaczenia P i M oraz kolor rękojeści dolnego rzędu są interpretacją modelarską. Te detale są słabo widoczne na dostarczonym ujęciu.

Przy montażu zastąp starą podstawę, pokrywające się prowadnice, dźwignie i górną płytę. Pozostałe funkcje starego kokpitu, w tym osobne sterowanie turbo, wymagają rozpatrzenia przy scalaniu. Górna płyta jest już zamontowana pod węzłem Gniazdo_Pulpit_R94. Model i osie sprawdzono po imporcie w Blenderze. Interakcje i kolizje należą do sceny gry.
