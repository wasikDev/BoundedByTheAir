## Odbiornik na szynie razem ze swoim obwodem: przełącznik, zabezpieczenie,
## przewód (rezystancja) i sam odbiornik.
class_name DcLoadData
extends Resource

enum Kind {
	## Grzałka, żarówka: R = U²/P przy napięciu znamionowym.
	RESISTIVE,
	## Przetwornica, inwerter, radio: stała moc, odpada poniżej `dropout_v`.
	CONSTANT_POWER,
	## Silnik elektryczny: prąd rozruchowy, SEM wsteczna z obrotów.
	MOTOR,
}

@export var id: StringName = &""
@export var kind: Kind = Kind.RESISTIVE
@export var bus: StringName = &""
@export var position: Vector3 = Vector3.ZERO
@export var zone: StringName = &""
@export var control: StringName = &""
## true: pusty `control` albo brak wartości = włączony.
@export var default_on: bool = true
@export var nominal_v: float = 28.0
## RESISTIVE/CONSTANT_POWER: moc przy napięciu znamionowym [W].
@export var power_w: float = 100.0
@export var dropout_v: float = 18.0
## MOTOR: prąd zatrzymanego wirnika i prąd pracy przy obciążeniu 1 [A].
@export var stall_a: float = 300.0
@export var run_a: float = 60.0
## MOTOR: czas rozpędzania do pełnych obrotów przy pełnym napięciu [s].
@export var spin_up_s: float = 1.0
@export var wire_r_ohm: float = 0.005
@export var protection: DcProtectionData
