## Źródło prądu stałego wpięte między szynę a masę.
class_name DcSourceData
extends Resource

enum Kind {
	## Prądnica z regulatorem napięcia i przekaźnikiem zwrotnym.
	GENERATOR,
	## Akumulator: SEM ze stanu naładowania, rezystancja wewnętrzna.
	BATTERY,
	## Źródło zewnętrzne/APU: stała SEM, gdy napęd pracuje.
	EXTERNAL,
}

@export var id: StringName = &""
@export var kind: Kind = Kind.GENERATOR
@export var bus: StringName = &""
@export var position: Vector3 = Vector3.ZERO
@export var zone: StringName = &""
## Przełącznik (pusty = zawsze włączone).
@export var control: StringName = &""
## GENERATOR/EXTERNAL: napięcie regulowane [V]; BATTERY: SEM pełnego.
@export var nominal_v: float = 28.5
## BATTERY: SEM rozładowanego.
@export var empty_v: float = 22.0
@export var r_internal_ohm: float = 0.01
## Prąd znamionowy [A] (przeciążenie grzeje i degraduje).
@export var rated_a: float = 200.0
## Napęd (SystemEnv.drives): GENERATOR — obroty silnika; EXTERNAL — praca APU.
@export var drive: StringName = &""
## GENERATOR: obroty, od których regulator utrzymuje pełne napięcie.
@export var drive_full: float = 1.0
## Przekaźnik zwrotny: załącza przy SEM > szyna + `relay_close_v`,
## odłącza przy prądzie wstecznym > `relay_reverse_a`.
@export var relay_close_v: float = 0.35
@export var relay_reverse_a: float = 15.0
## BATTERY: pojemność [Ah] i stan początkowy 0..1.
@export var capacity_ah: float = 34.0
@export var initial_charge: float = 1.0
