## Wektor 3D w podwójnej precyzji (GDScript `float` jest 64-bitowy).
##
## Standardowy build Godota ma `Vector3` w pojedynczej precyzji, co przy
## setkach kilometrów daje drgania. Pozycje w świecie trzymamy w DVec3,
## a do sceny trafia tylko pozycja względem bieżącego floating origin.
## Klasa jest celowo prosta, żeby dało się ją 1:1 przenieść do C#/C++.
class_name DVec3
extends RefCounted

var x: float
var y: float
var z: float


func _init(px: float = 0.0, py: float = 0.0, pz: float = 0.0) -> void:
	x = px
	y = py
	z = pz


static func from_vector3(v: Vector3) -> DVec3:
	return DVec3.new(v.x, v.y, v.z)


func copy() -> DVec3:
	return DVec3.new(x, y, z)


func add(o: DVec3) -> DVec3:
	return DVec3.new(x + o.x, y + o.y, z + o.z)


func sub(o: DVec3) -> DVec3:
	return DVec3.new(x - o.x, y - o.y, z - o.z)


func scaled(s: float) -> DVec3:
	return DVec3.new(x * s, y * s, z * s)


## Dodaje w miejscu (bez alokacji) — do pętli integratora.
func add_in_place(o: DVec3) -> void:
	x += o.x
	y += o.y
	z += o.z


## Dodaje v * s w miejscu, np. pozycja += prędkość * dt.
func add_scaled_vector3_in_place(v: Vector3, s: float) -> void:
	x += v.x * s
	y += v.y * s
	z += v.z * s


func dot(o: DVec3) -> float:
	return x * o.x + y * o.y + z * o.z


func length_squared() -> float:
	return x * x + y * y + z * z


func length() -> float:
	return sqrt(length_squared())


func distance_to(o: DVec3) -> float:
	return sub(o).length()


func is_equal_approx_eps(o: DVec3, eps: float) -> bool:
	return absf(x - o.x) <= eps and absf(y - o.y) <= eps and absf(z - o.z) <= eps


## Pozycja względem originu jako Vector3 (32-bit) do użycia w scenie.
func relative_to(origin: DVec3) -> Vector3:
	return Vector3(x - origin.x, y - origin.y, z - origin.z)


func _to_string() -> String:
	return "DVec3(%.4f, %.4f, %.4f)" % [x, y, z]
