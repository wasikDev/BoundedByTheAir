## Wyposażenie kabiny, które można wziąć do ręki: ręczne gaśnice CO2
## i przenośne butle tlenu A-4 (modele Rodin z detali wnętrza,
## FuselageModel.take_equipment). Każdy przedmiot ma swój zapas (kg CO2,
## litry tlenu) i wisi na uchwycie; uchwyt bez przedmiotu przyjmie każdy
## przedmiot tego samego rodzaju (odkłada się tam, gdzie jest wolne miejsce).
## Układ: rodzic = układ samolotu (jak kadłub), więc pozycje są w układzie
## kadłuba, tak jak CrewMember i kamera gracza (PlayerEquipment).
class_name CabinEquipment
extends Node3D

enum Kind { EXTINGUISHER, OXYGEN }

## Nazwy modeli w detalach (Det_Rodin_<nazwa>_<i>) i ich rodzaje.
const MODEL_NAMES: PackedStringArray = ["gasnica", "butla_a4"]
const KIND_OF: Dictionary = {"gasnica": Kind.EXTINGUISHER, "butla_a4": Kind.OXYGEN}
## Ręczna gaśnica CO2 (HIST-TODO: AN 01-20EF-1 podaje gaśnice CO2 w kabinach;
## typowa ręczna lotnicza ok. 2 kg CO2, wyładowanie ok. 12 s).
const CO2_KG: float = 2.0
## Promień pola wskazywania przedmiotu / uchwytu [m] i zasięg ręki od oka.
const PICK_RADIUS_M: float = 0.16
const REACH_M: float = 1.6

class Item:
	var kind: Kind = Kind.EXTINGUISHER
	var mesh: MeshInstance3D
	## Uchwyt, na którym wisi (indeks w mounts), albo -1 (w ręce).
	var mount: int = -1
	var co2_kg: float = CO2_KG
	var o2_l: float = CrewOxygen.PORTABLE_L

class Mount:
	var kind: Kind = Kind.EXTINGUISHER
	## Transformacja modelu na uchwycie (układ samolotu, ze skalą).
	var xf: Transform3D = Transform3D.IDENTITY
	## Środek bryły przedmiotu na uchwycie (pole wskazywania).
	var center: Vector3 = Vector3.ZERO
	var item: int = -1

var items: Array[Item] = []
var mounts: Array[Mount] = []


## `taken`: wynik FuselageModel.take_equipment (nazwa -> siatki z transformacją
## w układzie `parent`). Null, gdy nie ma żadnego przedmiotu.
static func build(parent: Node3D, taken: Dictionary) -> CabinEquipment:
	var eq: CabinEquipment = CabinEquipment.new()
	eq.name = "CabinEquipment"
	for nm: String in MODEL_NAMES:
		for mi: MeshInstance3D in taken.get(nm, []):
			var it: Item = Item.new()
			it.kind = KIND_OF[nm]
			it.mesh = mi
			mi.name = "%s_%d" % [nm, eq.items.size()]
			var m: Mount = Mount.new()
			m.kind = it.kind
			m.xf = mi.transform
			m.center = mi.transform * mi.get_aabb().get_center()
			m.item = eq.items.size()
			it.mount = eq.mounts.size()
			eq.mounts.append(m)
			eq.items.append(it)
			eq.add_child(mi)
	if eq.items.is_empty():
		eq.free()
		return null
	parent.add_child(eq)
	return eq


## Przedmiot na uchwycie albo wolny uchwyt rodzaju `empty_kind` (gdy gracz
## trzyma taki przedmiot), w który celuje promień z oka (układ samolotu).
## Zwraca indeks uchwytu albo -1. Przy kilku trafieniach wygrywa najbliższy.
func pick(origin: Vector3, dir: Vector3, empty_kinds: Array = []) -> int:
	var best: int = -1
	var best_t: float = REACH_M
	for i: int in mounts.size():
		var m: Mount = mounts[i]
		if m.item < 0 and not empty_kinds.has(m.kind):
			continue
		var to: Vector3 = m.center - origin
		var t: float = to.dot(dir)
		if t <= 0.0 or t > best_t:
			continue
		if (to - dir * t).length() <= PICK_RADIUS_M:
			best = i
			best_t = t
	return best


## Zdejmuje przedmiot z uchwytu; zwraca jego indeks (siatka zostaje w drzewie,
## PlayerEquipment pokazuje ją w ręce albo chowa).
func take(mount_i: int) -> int:
	var m: Mount = mounts[mount_i]
	var ii: int = m.item
	if ii < 0:
		return -1
	m.item = -1
	items[ii].mount = -1
	return ii


## Odkłada przedmiot na wolny uchwyt tego samego rodzaju.
func put_back(item_i: int, mount_i: int) -> bool:
	var it: Item = items[item_i]
	var m: Mount = mounts[mount_i]
	if m.item >= 0 or m.kind != it.kind:
		return false
	m.item = item_i
	it.mount = mount_i
	if it.mesh.get_parent() != self:
		it.mesh.reparent(self, false)
	it.mesh.transform = m.xf
	it.mesh.visible = true
	return true


static func kind_title(k: Kind) -> String:
	return "gaśnicę CO2" if k == Kind.EXTINGUISHER else "butlę tlenu A-4"


func item_text(item_i: int) -> String:
	var it: Item = items[item_i]
	if it.kind == Kind.EXTINGUISHER:
		return "pusta" if it.co2_kg <= 0.01 else ("%.1f kg" % it.co2_kg).replace(".", ",")
	return "%.0f / %.0f L" % [it.o2_l, CrewOxygen.PORTABLE_L]
