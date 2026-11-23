## Geometria wnętrza kadłuba w układzie samolotu (= układ przestrzeni
## fizyki kadłuba). Z tych samych prostopadłościanów powstają kolizje
## (HullSpace) i grafika wnętrza, więc nie mogą się rozjechać.
## Do tego grafika bez kolizji: poszycie kadłuba (przekrój zmienny wzdłuż
## osi, wręgi, podłużnice, okna, obicia) i grodzie z drzwiami.
class_name InteriorData
extends SimData

## Rodzaj bryły: decyduje o kolorze, kształcie (BOMB i OXYGEN to kapsuły)
## i o kolizji (patrz InteriorBuilder.has_collision).
## HIDDEN: tylko kolizja (ściany i sufit; widać poszycie kadłuba).
## DETAIL: tylko grafika (karabiny, mechanizmy, obudowy).
enum BoxKind { STRUCTURE, CATWALK, HANDHOLD, SEAT, GLASS, HIDDEN, PADDING, WOOD, METAL, EQUIPMENT, OXYGEN, BOMB, DETAIL }

@export var box_names: PackedStringArray = PackedStringArray()
@export var box_centers: PackedVector3Array = PackedVector3Array()
@export var box_sizes: PackedVector3Array = PackedVector3Array()
## BoxKind dla każdego prostopadłościanu.
@export var box_kinds: PackedInt32Array = PackedInt32Array()
## Stanowiska: nazwa, pozycja siedziska (punkt bioder) i kierunek patrzenia (yaw w stopniach, 0 = -Z).
@export var station_names: PackedStringArray = PackedStringArray()
@export var station_positions: PackedVector3Array = PackedVector3Array()
@export var station_yaw_deg: PackedFloat32Array = PackedFloat32Array()
## Przekrój poszycia (superelipsa) w punktach wzdłuż osi z: środek w pionie,
## półszerokość i półwysokość [m]; między punktami interpolacja liniowa.
@export var shell_z: PackedFloat32Array = PackedFloat32Array()
@export var shell_center_y: PackedFloat32Array = PackedFloat32Array()
@export var shell_half_width: PackedFloat32Array = PackedFloat32Array()
@export var shell_half_height: PackedFloat32Array = PackedFloat32Array()
@export var shell_exponent: float = 2.4
## Okna w poszyciu: (z0, z1, kąt0, kąt1), kąt w stopniach od góry, + w prawo.
@export var shell_windows: PackedVector4Array = PackedVector4Array()
## Obszary poszycia z pikowanym obiciem: (z0, z1, kąt0, kąt1).
@export var shell_padding: PackedVector4Array = PackedVector4Array()
## Grodzie (grafika): (z, szerokość drzwi, górna krawędź drzwi, górna krawędź grodzi).
@export var bulkheads: PackedVector4Array = PackedVector4Array()
## 1 = gródź obita pikowaniem.
@export var bulkhead_padded: PackedInt32Array = PackedInt32Array()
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
	var m: int = shell_z.size()
	if shell_center_y.size() != m or shell_half_width.size() != m or shell_half_height.size() != m:
		errors.append("%s: tablice przekroju poszycia mają różne długości" % _label())
	for i: int in range(1, m):
		if shell_z[i] <= shell_z[i - 1]:
			errors.append("%s: shell_z nie rośnie" % _label())
	if bulkhead_padded.size() != bulkheads.size():
		errors.append("%s: bulkhead_padded ma inną długość niż bulkheads" % _label())
	return errors


## Przekrój poszycia w punkcie z: (środek y, półszerokość, półwysokość).
func shell_section(z: float) -> Vector3:
	var n: int = shell_z.size()
	if n == 0:
		return Vector3(0.0, 1.0, 1.0)
	if z <= shell_z[0]:
		return Vector3(shell_center_y[0], shell_half_width[0], shell_half_height[0])
	for i: int in range(1, n):
		if z <= shell_z[i]:
			var t: float = inverse_lerp(shell_z[i - 1], shell_z[i], z)
			return Vector3(lerpf(shell_center_y[i - 1], shell_center_y[i], t),
					lerpf(shell_half_width[i - 1], shell_half_width[i], t),
					lerpf(shell_half_height[i - 1], shell_half_height[i], t))
	return Vector3(shell_center_y[n - 1], shell_half_width[n - 1], shell_half_height[n - 1])


## Punkt poszycia (układ kadłuba) dla z i kąta od góry [rad].
func shell_point(z: float, angle: float) -> Vector3:
	var sec: Vector3 = shell_section(z)
	var e: float = 2.0 / shell_exponent
	var s: float = sin(angle)
	var c: float = cos(angle)
	return Vector3(sec.y * signf(s) * pow(absf(s), e), sec.x + sec.z * signf(c) * pow(absf(c), e), z)


func station_index(station: StringName) -> int:
	return station_names.find(String(station))
