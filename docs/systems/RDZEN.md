# Jak działają instalacje (rdzeń S1)

Ten plik opisuje mechanikę wspólną dla wszystkich instalacji. Schematy
konkretnych instalacji B-17F: [ELEKTRYKA.md](ELEKTRYKA.md), [PALIWO.md](PALIWO.md)
(generowane z danych symulacji). Plan całości: [../SYSTEMS.md](../SYSTEMS.md).

## Instalacja = graf prawdziwych części

Żadna instalacja nie jest zbiorem flag typu `fuel_ok = true`. Każda jest siecią
części, takich jak w samolocie: zbiornik, odcinek przewodu, pompa, zawór,
szyna, kabel, bezpiecznik, odbiornik. Wskaźnik w kokpicie czyta czujnik
wpięty w konkretną część, więc pokazuje to, co naprawdę dzieje się w tym
miejscu, łącznie z usterką czujnika albo brakiem prądu dla wskaźnika.

```mermaid
flowchart LR
  classDef sim fill:#bfdbfe,stroke:#1d4ed8,color:#111
  classDef io fill:#fde68a,stroke:#b45309,color:#111
  classDef out fill:#bbf7d0,stroke:#15803d,color:#111
  SW(["Przełączniki i dźwignie<br/>kokpit, mechanik, nawigator"]):::io --> SC["SystemControls<br/>położenia przełączników"]:::sim
  ENG(["Silniki<br/>obroty, zużycie paliwa"]):::io --> ENV["SystemEnv<br/>obroty, przeciążenie, ciśnienie<br/>i temperatura otoczenia"]:::sim
  SC --> DC["Sieć elektryczna<br/>szyny, prądnice, odbiorniki"]:::sim
  ENV --> DC
  DC -- "obroty silników elektrycznych<br/>(booster, zawory, pompy)" --> ENV
  SC --> FL["Sieci płynów<br/>paliwo, później olej, hydraulika, tlen"]:::sim
  ENV --> FL
  FL --> CZ["Czujniki<br/>bezwładność, zasilanie, usterki"]:::sim
  DC --> CZ
  CZ --> GA(["Wskaźniki w kokpicie"]):::out
  FL -- "paliwo w gaźniku" --> ENG
  FL -- "zdarzenia: wyciek, ogień" --> FX(["Efekty wizualne i dźwięk"]):::out
  HIT(["Trafienie, pożar"]):::io -- "usterka części" --> FL
  HIT -- "usterka części" --> DC
```

Zależności idą w obie strony: silnik kręci prądnicę, prądnica zasila pompę
booster, booster podaje paliwo do gaźnika, a gaźnik karmi silnik. Dlatego
przecięty kabel w skrzydle może, przez kilka kroków pośrednich, zgasić silnik
na dużej wysokości (brak boostera, korek parowy).

## Jeden krok sieci płynów

Każda sieć płynów liczy się z własną częstotliwością (paliwo: 30 razy na
sekundę). Krok jest „niejawny”: najpierw liczymy ciśnienia we wszystkich
węzłach naraz z jednego układu równań, potem z nich przepływy. Dzięki temu
sztywne przewody pełne cieczy nie drgają, nawet przy dużym kroku.

```mermaid
flowchart TB
  A["1. Węzły: temperatura płynu, zasklepianie dziur,<br/>ciśnienie z ilości płynu (hydrostatyka z przeciążeniem,<br/>sprężystość cieczy, prężność par)"] --> B
  B["2. Połączenia: położenie zaworów (czas przestawienia,<br/>czy jest prąd), obroty pomp (z silnika albo z sieci DC),<br/>prawo przepływu Q = G·√Δp"] --> C
  C["3. Wycieki przez dziury do otoczenia<br/>i pobory odbiorników (gaźnik)"] --> D
  D["4. Układ równań na ciśnienia; zawory zwrotne i nadmiarowe<br/>otwierane/zamykane metodą zbioru aktywnego"] --> E
  E["5. Przepływy; nigdy więcej, niż jest płynu w węźle<br/>(bilans masy zachowany co do 0,000001 L)"] --> F
  F["6. Zdarzenia: wyciek zaczął się / zmienił / ustał"]
```

## Jeden krok sieci elektrycznej

Sieć 24 V liczy się 20 razy na sekundę metodą węzłową: każda szyna to
niewiadoma napięcia, każdy kabel i odbiornik to przewodność, każde źródło to
napięcie z opornością wewnętrzną.

```mermaid
flowchart TB
  A["1. Źródła: prądnica (wzbudzenie zależy od obrotów, regulator<br/>napięcia, przekaźnik zwrotny), akumulator (stan naładowania,<br/>zimno), APU"] --> B
  B["2. Odbiorniki: włączone? bezpiecznik cały? opornik / stała moc /<br/>silnik z siłą przeciwelektromotoryczną"] --> C
  C["3. Napięcia wszystkich szyn z jednego układu równań"] --> D
  D["4. Prądy; bezpieczniki grzeją się (I²t) i przepalają;<br/>silniki elektryczne rozpędzają się albo zwalniają"] --> E
  E["5. Obroty silników elektrycznych idą do sieci płynów<br/>(np. booster, napęd zaworu)"]
```

## Usterki

Usterka to stan jednej części. Ta sama lista działa w każdej instalacji:

| Usterka | Co znaczy | Przykład |
|---|---|---|
| `LEAK` | dziura o polu w mm² | przestrzelony zbiornik, przewód |
| `BLOCK` | przepływ zmniejszony | zgnieciony przewód |
| `STUCK` | zawór/czujnik zablokowany w położeniu | zawór odcinający bez prądu, zacięty wskaźnik |
| `SEIZED` | pompa/silnik stoi | zatarta pompa, zablokowany silnik podwozia |
| `OPEN` | przerwany obwód | przecięty kabel |
| `SHORT` | zwarcie z opornością w Ω | przetarta izolacja |
| `DEGRADED` | część działa słabiej | zużyta pompa |
| `CONTAMINATED` | zanieczyszczony płyn | woda w paliwie (później) |

Skutki nie są pisane ręcznie, tylko wynikają z fizyki: przecięty kabel
zasilający booster nie „wyłącza silnika”, tylko zatrzymuje pompę, a co
z tego wyniknie, zależy od wysokości, temperatury paliwa i tego, co zrobi
załoga.
