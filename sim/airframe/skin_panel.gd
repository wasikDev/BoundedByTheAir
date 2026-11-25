## Stan panelu poszycia (docs/AIRFRAME.md §4.2): dziury (wlot/wylot,
## płatki, osmalenie), otwarta powierzchnia, rozdzieranie w strumieniu
## i zerwanie całego panelu.
class_name SkinPanel
extends SystemElement

## Rozrywanie: otwarta powierzchnia rośnie, gdy q·A > tear_n [m²/s na 1 nadwyżki].
const TEAR_RATE: float = 0.02
## Zerwany, gdy otwarte > tej części panelu.
const DETACH_FRACTION: float = 0.45

var d: SkinPanelData
var holes: Array[Dictionary] = []
var open_area_m2: float = 0.0
var detached: bool = false
## Płótno/pleksi/szkło: pęknięcia i zerwanie łatwiejsze.
var _tear_k: float = 1.0


func _init(p_data: SkinPanelData) -> void:
	d = p_data
	id = p_data.id
	position = p_data.center
	zone = p_data.zone
	match p_data.material:
		SkinPanelData.Mat.FABRIC:
			_tear_k = 4.0
		SkinPanelData.Mat.PLEXI, SkinPanelData.Mat.GLASS:
			_tear_k = 2.5
		SkinPanelData.Mat.ARMOR:
			_tear_k = 0.0


func open_fraction() -> float:
	return 1.0 if detached else clampf(open_area_m2 / maxf(d.area_m2(), 1e-6), 0.0, 1.0)


## Dziura w punkcie `point` (układ samolotu), średnica [m]. `exit` = wylot
## (płatki na zewnątrz, większa). Zwraca słownik dziury (dla grafiki).
func add_hole(point: Vector3, diameter_m: float, exit: bool, kind: HitEvent.Kind, rng: RandomNumberGenerator) -> Dictionary:
	var b: Basis = d.basis()
	# Rzut na płaszczyznę panelu.
	var rel: Vector3 = point - d.center
	var p: Vector3 = d.center + b.x * clampf(rel.dot(b.x), -0.5 * d.size.x, 0.5 * d.size.x) + b.y * clampf(rel.dot(b.y), -0.5 * d.size.y, 0.5 * d.size.y)
	var h: Dictionary = {
		"pos": p, "normal": b.z, "d": diameter_m, "exit": exit, "kind": kind,
		"seed": rng.randi(), "scorch": 1.0 if kind == HitEvent.Kind.HE or kind == HitEvent.Kind.INCENDIARY else 0.0,
		"panel": id, "glass": d.material == SkinPanelData.Mat.GLASS or d.material == SkinPanelData.Mat.PLEXI,
	}
	holes.append(h)
	open_area_m2 += PI * 0.25 * diameter_m * diameter_m
	health = 1.0 - open_fraction()
	return h


## Rozdzieranie dziur strumieniem; zwraca true, gdy panel właśnie odpadł.
func step(dt: float, q_pa: float) -> bool:
	if detached or holes.is_empty() or _tear_k <= 0.0:
		return false
	var load: float = q_pa * open_area_m2 * _tear_k
	if load > d.tear_n:
		var grow: float = TEAR_RATE * (load / d.tear_n - 1.0) * dt
		open_area_m2 += grow * d.area_m2() * 0.1
		# Największa dziura rośnie (płatki wywinięte w strumień rwą dalej).
		var big: Dictionary = holes[0]
		for h: Dictionary in holes:
			if float(h["d"]) > float(big["d"]):
				big = h
		big["d"] = sqrt(float(big["d"]) ** 2 + 4.0 / PI * grow * d.area_m2() * 0.1)
	health = 1.0 - open_fraction()
	if open_fraction() >= DETACH_FRACTION:
		detached = true
		open_area_m2 = d.area_m2()
		return true
	return false
