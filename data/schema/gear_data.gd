## Punkt kontaktu z ziemią: koło z amortyzatorem albo płoza (kadłub,
## gondole, schowane koła przy lądowaniu na brzuchu).
##
## `position` to punkt styku opony z ziemią przy całkowicie wysuniętej
## goleni (w układzie samolotu). Siła normalna = sprężyna + tłumik wzdłuż
## pionu, tarcie opony z poślizgu (tanh, bez skoków przy zerowej prędkości).
class_name GearData
extends SimData

enum Kind { MAIN, TAIL, SKID }

@export var name: StringName = &""
@export var kind: Kind = Kind.MAIN
@export var position: Vector3 = Vector3.ZERO
## Skok goleni [m], sztywność [N/m] i tłumienie [N s/m].
@export var travel_m: float = 0.3
@export var spring_n_m: float = 800000.0
@export var damper_n_s_m: float = 120000.0
## Tarcie toczne, hamowania (przy pełnym hamulcu) i boczne opony.
@export var rolling_mu: float = 0.02
@export var brake_mu: float = 0.5
@export var side_mu: float = 0.8
## Hamulec: -1 = lewy pedał, 1 = prawy, 0 = brak hamulca.
@export var brake_side: int = 0
## Kółko samonastawne (bez blokady prawie nie stawia oporu bokiem).
@export var castering: bool = false
## Chowane: brak kontaktu, gdy podwozie schowane.
@export var retractable: bool = true
## Opór wysuniętej goleni [m^2].
@export var drag_area_m2: float = 0.0


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	var label: String = "%s/%s" % [_label(), name]
	for f: String in ["travel_m", "spring_n_m", "damper_n_s_m"]:
		_require_positive(errors, label, f, float(get(f)))
	return errors
