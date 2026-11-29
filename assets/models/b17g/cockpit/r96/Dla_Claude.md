# B-17F R96 · złożony kokpit

B17F_Kokpit_R96.glb zawiera wyposażenie obu stanowisk, tablicę R94, centralny pulpit R95 z górną płytą przełączników oraz kompletny panel sufitowy R96. W modelu są fragment poszycia R87, ramy, szyby i pokład do podglądu położenia wyposażenia. Przy integracji z kadłubem gry użyj tylko jednej kopii tych elementów. Jednostką jest metr. Osie i początek złożenia odpowiadają układowi samolotu z R93 (+Y w górę, -Z ku nosowi).

Panel_sufitowy_R96.glb to ten sam sufit jako osobny moduł z licem skierowanym w lokalne +Z. Dołącz go osobno tylko przy integracji modułowej. W złożeniu węzeł Pulpit_nad_pilotami jest ustawiony w (0, 1.466, -2.84) i obrócony o 73° wokół X. Położenie jest dopasowaniem wizualnym. Kasety korzystają z nadruków i kontrolek R94. Dodatkowy mostek ma trzy niezależne wskazówki. Ich nazwy to Wskazowka_VOLTS, Wskazowka_SUCTION i Wskazowka_AMPS. Rozmieszczenie drobnej aparatury, typy trzech wskaźników i przebieg przewodów są interpretacją nieczytelnych szczegółów referencji.

Modele mają osadzone tekstury i zachowują osobne węzły dźwigni, pokręteł oraz wskazówek. Oba modele ponownie zaimportowano do Blendera przed wykonaniem podglądów. Podłączenie odczytów, obszarów interakcji, kamer i kolizji pozostaje po stronie sceny Godot. To wizualny model kabiny, a nie skrypt stanowiska.
