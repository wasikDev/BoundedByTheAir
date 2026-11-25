## Trwałe ślady na poszyciu (kalkomanie Decal, układ samolotu): dziury po
## pociskach i odłamkach, okopcenie po pożarach, smugi oleju za gondolą.
## Kalkomania rzutuje się na każdą bryłę w swoim pudełku, więc działa na
## dowolnym modelu kadłuba (także nowym) bez map UV. Najstarsze znikają
## po przekroczeniu limitu.
class_name HullDamage
extends Node3D

const MAX_DECALS: int = 192
## Głębokość rzutowania [m]: punkt trafienia bywa przybliżony (np. odłamki flak).
const DEPTH_M: float = 1.2

var _decals: Array[Decal] = []
var holes: int = 0


## Dziura po trafieniu (`normal` na zewnątrz poszycia, układ samolotu).
## size: .30 ~0.04 m, .50 ~0.06 m, odłamek flak 0.05–0.25 m, 20 mm ~0.3 m.
func add_hole(local_pos: Vector3, normal: Vector3, size: float = 0.08) -> Decal:
	holes += 1
	return _add(FxTextures.hole(), local_pos, normal, Vector3(size, DEPTH_M, size) * Vector3(4.0, 1.0, 4.0), randf() * TAU, Color.WHITE)


## Okopcenie wokół pożaru (rośnie z czasem: `grow` 0..1).
func add_scorch(local_pos: Vector3, normal: Vector3, size: float = 2.0) -> Decal:
	var d: Decal = _add(FxTextures.scorch(), local_pos, normal, Vector3(size, DEPTH_M * 1.5, size * 1.6), 0.0, Color(1, 1, 1, 0.0))
	return d


## Smuga oleju: od punktu wycieku do tyłu wzdłuż spodu gondoli/skrzydła.
func add_oil_streak(local_pos: Vector3, length: float = 3.0) -> Decal:
	var d: Decal = _add(FxTextures.streak(), local_pos + Vector3(0, 0, 0.45 * length), Vector3.DOWN,
			Vector3(0.6, DEPTH_M, length), 0.0, Color(1, 1, 1, 0.0))
	return d


func count() -> int:
	return _decals.size()


func _add(tex: Texture2D, local_pos: Vector3, normal: Vector3, size: Vector3, roll: float, modulate_c: Color) -> Decal:
	var d: Decal = Decal.new()
	d.texture_albedo = tex
	d.size = size
	d.modulate = modulate_c
	d.upper_fade = 0.15
	d.lower_fade = 0.15
	d.normal_fade = 0.3
	var n: Vector3 = normal.normalized() if normal.length_squared() > 0.001 else Vector3.UP
	# Decal rzutuje wzdłuż swojej -Y: oś Y = normalna poszycia.
	var ref: Vector3 = Vector3.BACK if absf(n.dot(Vector3.BACK)) < 0.95 else Vector3.RIGHT
	var x: Vector3 = ref.cross(n).normalized()
	var z: Vector3 = x.cross(n).normalized()
	d.transform = Transform3D(Basis(x, n, z).rotated(n, roll) if roll != 0.0 else Basis(x, n, z), local_pos)
	add_child(d)
	_decals.append(d)
	while _decals.size() > MAX_DECALS:
		var old: Decal = _decals.pop_front()
		old.queue_free()
	return d
