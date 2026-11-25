## Połączenie dwóch węzłów sieci płynowej (albo węzła z otoczeniem:
## `to = &"ambient"`). Przepływ [L/s] = przewodność × prawo przepływu.
class_name FluidLinkData
extends Resource

enum Kind {
	## Przewód/kryza: Q = G·√Δp (laminarnie przy małym Δp).
	PIPE,
	## Zawór: jak PIPE × otwarcie 0..1 (sterowanie `control`, czas przestawienia).
	VALVE,
	## Zawór zwrotny: tylko od `from` do `to`, powyżej `cracking_kpa`.
	CHECK,
	## Zawór nadmiarowy: jak CHECK, `cracking_kpa` = ciśnienie otwarcia.
	RELIEF,
	## Pompa: Q = G·(Δp + wysokość podnoszenia × obroty²), tylko do przodu.
	PUMP,
	## Reduktor: otwarcie maleje, gdy ciśnienie za nim zbliża się do `set_kpa`.
	REGULATOR,
}

@export var id: StringName = &""
@export var kind: Kind = Kind.PIPE
@export var from: StringName = &""
@export var to: StringName = &""
@export var position: Vector3 = Vector3.ZERO
@export var zone: StringName = &""
## Przewodność [L/s / √kPa] (PUMP: [L/s / kPa], liniowa charakterystyka).
@export var conductance: float = 1.0
## Rura ssąca wystająca nad dno zbiornika źródłowego: poniżej tego
## napełnienia (0..1) połączenie nie ciągnie płynu. Olej: zasilanie silnika
## nad rezerwą, z której korzysta tylko pompa chorągiewkowania.
@export_range(0.0, 1.0) var min_source_fill: float = 0.0
## Identyfikator sterowania (SystemControls). Pusty = `normally_open`.
@export var control: StringName = &""
@export var normally_open: bool = true
## Napęd: klucz w SystemEnv.drives (np. "rpm/0" albo "<sieć DC>/<odbiornik>").
## VALVE: zawór przestawia się tylko, gdy napęd > 0,5 (zasilanie silnika zaworu).
## PUMP: obroty = napęd / `drive_full`.
@export var drive: StringName = &""
@export var drive_full: float = 1.0
## VALVE: czas pełnego przestawienia [s] (0 = natychmiast).
@export var travel_time_s: float = 0.0
@export var cracking_kpa: float = 0.0
## PUMP: wysokość podnoszenia przy zerowym wydatku i pełnych obrotach [kPa].
@export var head_kpa: float = 0.0
## PUMP: przewodność obejścia, gdy pompa nie pracuje [L/s / √kPa] (0 = brak).
@export var bypass_conductance: float = 0.0
## REGULATOR: ciśnienie wyjściowe i pasmo regulacji [kPa].
@export var set_kpa: float = 0.0
@export var band_kpa: float = 10.0
## Nastawa sterowana (zawór dozujący, np. hamulca z pedału): wartość
## sterowania 0..1 mnoży `set_kpa` (REGULATOR), a RELIEF otwiera się przy
## `cracking_kpa + set_kpa · wartość` (powrót z cylindra po puszczeniu pedału).
@export var set_control: StringName = &""
## VALVE: zawór otwarty, gdy sterowanie = 0 (druga droga zaworu wyboru).
@export var invert_control: bool = false
