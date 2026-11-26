## Ruchome powierzchnie modelu zewnętrznego: lotki, klapy, stery wysokości
## i ster kierunku wychylają się jak w symulacji (FlightModel.panel_deflection,
## razem z uszkodzeniami: zaklinowany ster stoi, przecięta linka wisi).
##
## Model ma węzły zawiasów "Zawias_<część>[_L|_P]" (tools/import_r76_exterior.py):
## początek na osi zawiasu, lokalna oś X wzdłuż zawiasu, obrót dodatni =
## wychylenie dodatnie w FDM (krawędź spływu w stronę -normalnej panelu).
## Wymiana modelu (np. nowe usterzenie) nie zmienia kodu, wystarczą te węzły.
class_name ExteriorControls
extends RefCounted

const PREFIX: String = "Zawias_"
const KINDS: Dictionary = {
	"Lotka_L": SurfaceData.ControlSurface.AILERON_LEFT, "Lotka_P": SurfaceData.ControlSurface.AILERON_RIGHT,
	"Klapa_L": SurfaceData.ControlSurface.FLAP, "Klapa_P": SurfaceData.ControlSurface.FLAP,
	"Ster_wysokosci_L": SurfaceData.ControlSurface.ELEVATOR, "Ster_wysokosci_P": SurfaceData.ControlSurface.ELEVATOR,
	"Ster_kierunku": SurfaceData.ControlSurface.RUDDER,
}

## [{node: Node3D, rest: Transform3D, panel: int}]
var hinges: Array[Dictionary] = []


## Zawiasy w modelu powiązane z panelami FDM (ster i strona jak w nazwie).
static func build(model: Node, fm: FlightModel) -> ExteriorControls:
	var ec: ExteriorControls = ExteriorControls.new()
	if model == null or fm == null:
		return ec
	for n: Node in model.find_children(PREFIX + "*", "Node3D", true, false):
		var key: String = String(n.name).trim_prefix(PREFIX)
		if not KINDS.has(key):
			push_warning("ExteriorControls: nieznany zawias '%s'" % n.name)
			continue
		var side: float = -1.0 if key.ends_with("_L") else (1.0 if key.ends_with("_P") else 0.0)
		var pi: int = _panel_for(fm, KINDS[key], side)
		if pi < 0:
			continue
		ec.hinges.append({"node": n, "rest": (n as Node3D).transform, "panel": pi})
	return ec


## Pierwszy panel z danym sterem po danej stronie (0 = dowolna).
static func _panel_for(fm: FlightModel, kind: int, side: float) -> int:
	for i: int in fm.panels.size():
		var s: SurfaceData = fm.panels[i].data
		if s.control == kind and (side == 0.0 or signf(s.position.x) == side):
			return i
	return -1


func update(fm: FlightModel) -> void:
	for h: Dictionary in hinges:
		var n: Node3D = h["node"]
		var pi: int = h["panel"]
		var ang: float = deg_to_rad(fm.panel_deflection[pi])
		n.transform = (h["rest"] as Transform3D) * Transform3D(Basis(Vector3.RIGHT, ang), Vector3.ZERO)
