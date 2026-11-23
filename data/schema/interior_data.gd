## Geometria wnętrza kadłuba w układzie samolotu (= układ przestrzeni
## fizyki kadłuba). Z tych samych prostopadłościanów powstają kolizje
## (HullSpace) i grafika wnętrza, więc nie mogą się rozjechać.
## M1: proste bryły; szczegółowe wnętrze B-17G od M2.
class_name InteriorData
extends SimData

enum BoxKind { STRUCTURE, CATWALK, HANDHOLD, SEAT, GLASS }

@export var box_names: PackedStringArray = PackedStringArray()
@export var box_centers: PackedVector3Array = PackedVector3Array()
@export var box_sizes: PackedVector3Array = PackedVector3Array()
## BoxKind dla każdego prostopadłościanu.
@export var box_kinds: PackedInt32Array = PackedInt32Array()
## Stanowiska: nazwa, pozycja siedziska (punkt bioder) i kierunek patrzenia (yaw w stopniach, 0 = -Z).
@export var station_names: PackedStringArray = PackedStringArray()
@export var station_positions: PackedVector3Array = PackedVector3Array()
@export var station_yaw_deg: PackedFloat32Array = PackedFloat32Array()
## Gdzie pojawia się załogant gracza.
@export var spawn_position: Vector3 = Vector3.ZERO
## Obrys kadłuba z zewnątrz (do grafiki zewnętrznej): środek i rozmiar.
@export var exterior_center: Vector3 = Vector3.ZERO
@export var exterior_size: Vector3 = Vector3.ONE


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	var n: int = box_centers.size()
	if box_sizes.size() != n or box_kinds.size() != n or box_names.size() != n:
		errors.append("%s: tablice boxów mają różne długości" % _label())
	if station_positions.size() != station_names.size() or station_yaw_deg.size() != station_names.size():
		errors.append("%s: tablice stanowisk mają różne długości" % _label())
	for i: int in mini(n, box_sizes.size()):
		var s: Vector3 = box_sizes[i]
		if s.x <= 0.0 or s.y <= 0.0 or s.z <= 0.0:
			errors.append("%s: box %d ma niedodatni rozmiar" % [_label(), i])
	return errors


func station_index(station: StringName) -> int:
	return station_names.find(String(station))
