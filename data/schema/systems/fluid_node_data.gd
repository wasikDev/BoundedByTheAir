## Węzeł sieci płynowej: objętość z ciśnieniem (zbiornik, odcinek przewodu,
## akumulator, butla gazowa). Ciśnienia nadciśnieniowe [kPa] względem
## otoczenia, objętości [L] (gaz: litry w warunkach normalnych).
class_name FluidNodeData
extends Resource

enum Kind {
	## Zbiornik odpowietrzony: ciśnienie hydrostatyczne słupa płynu.
	TANK,
	## Przewód/korpus wypełniony cieczą: sztywny, pusty = 0 kPa.
	LINE,
	## Akumulator z poduszką gazową (ciśnienie wstępne `precharge_kpa`).
	ACCUMULATOR,
	## Objętość gazu (butla tlenowa, przewód podciśnienia): gaz doskonały.
	GAS,
}

@export var id: StringName = &""
@export var kind: Kind = Kind.LINE
## Położenie w układzie samolotu (trafienia, wycieki, efekty, hydrostatyka).
@export var position: Vector3 = Vector3.ZERO
## Strefa pożarowa/termiczna.
@export var zone: StringName = &""
@export var volume_l: float = 1.0
## TANK: wysokość słupa płynu w pełnym zbiorniku [m].
@export var height_m: float = 0.5
## LINE: sztywność efektywna (sprężystość płynu i węży) [kPa].
@export var bulk_kpa: float = 20000.0
## ACCUMULATOR: ciśnienie wstępne gazu [kPa].
@export var precharge_kpa: float = 0.0
## Napełnienie początkowe 0..1 (GAS: 1 = ciśnienie normalne w objętości).
@export var initial_fill: float = 1.0
@export_group("Temperatura")
@export var initial_temp_c: float = 15.0
## Stała czasowa wyrównania z otoczeniem [s] (0 = stała temperatura).
@export var thermal_tau_s: float = 0.0
@export_group("Zbiornik samouszczelniający")
@export var self_sealing: bool = false
## Czas, w którym guma pęczniejąca zamyka przestrzelinę [s].
@export var seal_time_s: float = 20.0
## Największy otwór, który ścianka jeszcze zamknie [mm²].
@export var seal_max_mm2: float = 400.0
## Nieszczelność resztkowa jako ułamek otworu (sączenie).
@export var seal_residual: float = 0.03
