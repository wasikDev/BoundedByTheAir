## Broń obsługiwana przez załoganta: ruchomy karabin na czopie (FlexibleGun)
## albo wieżyczka z napędem (PoweredTurret: górna, kulowa). Wspólny interfejs
## dla AircraftNode (prowadzenie wzrokiem strzelca), PlayerCrewController
## (kamera za celownikiem, spust) i efektów luf (GunFx na wylotach).
## Kąty: yaw + w lewo, pitch + w górę, względem kierunku spoczynkowego.
class_name CrewWeapon
extends Node3D

## Stanowisko załoganta, który prowadzi broń ("" = nieobsadzana).
var station: StringName = &""
## Typ amunicji (RoundBallistics): .50 albo .30 (radio).
var caliber_30: bool = false
## Spust (ustawia strzelec): GunFx na wylotach strzela, dopóki true.
var trigger: bool = false:
	set(v):
		trigger = v
		for g: GunFx in gun_fx:
			g.trigger = v
## Efekty luf podpięte pod wyloty (AircraftFx.attach_gun).
var gun_fx: Array[GunFx] = []


## Celuj w kierunku `dir` (układ rodzica); przycięte do ograniczeń.
func aim_direction(_dir: Vector3) -> void:
	pass


## Kierunek, w który broń faktycznie wyceluje (po przycięciu do ograniczeń).
func target_direction() -> Vector3:
	return barrel_direction()


func snap() -> void:
	pass


func update(_dt: float) -> void:
	pass


## Kierunek luf w układzie rodzica.
func barrel_direction() -> Vector3:
	return -transform.basis.z


func muzzle_positions() -> PackedVector3Array:
	return PackedVector3Array()


## Węzły w wylotach luf (-Z = kierunek strzału), poruszają się z bronią.
func muzzle_nodes() -> Array[Node3D]:
	return []


## Oko strzelca przy celowniku (układ rodzica).
func sight_eye_point() -> Vector3:
	return position


## Kamera strzelca: oko przy celowniku, patrzy wzdłuż luf.
func sight_basis() -> Basis:
	var f: Vector3 = barrel_direction().normalized()
	var up: Vector3 = Vector3.UP if absf(f.dot(Vector3.UP)) < 0.98 else Vector3.BACK
	return Basis.looking_at(f, up)


## Strzelec patrzy przez wizjer z dala od broni (wieżyczka kulowa): chowa
## własne części, które zasłaniałyby widok. Domyślnie nic.
func set_manned_by_local(_on: bool) -> void:
	pass
