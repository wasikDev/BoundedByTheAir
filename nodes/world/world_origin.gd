## Floating origin: punkt świata (DVec3), który w scenie jest w (0,0,0).
##
## Symulacja liczy pozycje w świecie w podwójnej precyzji; scena dostaje
## tylko pozycje względem originu. Gdy samolot graczy oddali się od originu
## o więcej niż `shift_threshold_m`, origin przeskakuje na jego pozycję,
## a wszystkie dzieci (Node3D) są przesuwane o ten sam wektor z resetem
## interpolacji fizyki (bez "przeskoku" na ekranie).
class_name WorldOrigin
extends Node3D

signal origin_shifted(offset: DVec3)

## 500 m: pozycje w scenie w float32 mają wtedy rozdzielczość ok. 0,06 mm.
## Przy 2 km było to 0,24 mm, a oko 0,5 m od tablicy widziało drżenie
## kamery względem kabiny (zaokrąglenia transformacji co klatkę).
@export var shift_threshold_m: float = 500.0
@export var enabled: bool = true

var origin: DVec3 = DVec3.new()
var shift_count: int = 0


func to_scene(world_pos: DVec3) -> Vector3:
	return world_pos.relative_to(origin)


func to_world(scene_pos: Vector3) -> DVec3:
	return DVec3.new(origin.x + scene_pos.x, origin.y + scene_pos.y, origin.z + scene_pos.z)


## Wywoływane przez samolot graczy po kroku symulacji.
func update_focus(focus_world: DVec3) -> void:
	if not enabled:
		return
	if focus_world.relative_to(origin).length() > shift_threshold_m:
		shift_to(focus_world)


func shift_to(new_origin: DVec3) -> void:
	var offset: DVec3 = new_origin.sub(origin)
	origin = new_origin.copy()
	var off3: Vector3 = Vector3(offset.x, offset.y, offset.z)
	for child: Node in get_children():
		var n3: Node3D = child as Node3D
		if n3 == null:
			continue
		n3.position -= off3
		n3.reset_physics_interpolation()
	shift_count += 1
	origin_shifted.emit(offset)
