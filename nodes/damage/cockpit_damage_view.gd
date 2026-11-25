## Uszkodzenia tarcz kokpitu (docs/AIRFRAME.md §2.3, §6): na każdą tarczę
## z usterką nakłada szybkę z pęknięciami (pęknięta / rozbita z wyrwanym
## środkiem), przestrzelinę tarczy w punkcie uderzenia i film oleju/sadzy.
## Wskazówki pokazują to, co liczy Avionics (zablokowane, luźne).
## Węzeł pod Cockpit (układ samolotu), odświeżany, gdy stan tarczy się zmienia.
class_name CockpitDamageView
extends Node3D

var avionics: Avionics
var _overlays: Dictionary = {}
var _state: Dictionary = {}


func setup(p_avionics: Avionics) -> void:
	avionics = p_avionics
	refresh()


func _process(_dt: float) -> void:
	refresh()


func refresh() -> void:
	if avionics == null:
		return
	for u: InstrumentUnit in avionics.units:
		if u.inst.style == InstrumentData.Style.LAMP:
			continue
		var sig: String = "%d|%.2f|%d|%s" % [u.glass, u.obscured, u.crack_seed, u.has_fault(SystemFault.Kind.STUCK) or u.loose]
		if _state.get(u.inst.name, "") == sig:
			continue
		_state[u.inst.name] = sig
		_rebuild(u)


func _rebuild(u: InstrumentUnit) -> void:
	var old: Node3D = _overlays.get(u.inst.name) as Node3D
	if old != null:
		old.queue_free()
		_overlays.erase(u.inst.name)
	if not u.is_damaged():
		return
	var root: Node3D = Node3D.new()
	root.name = "Dmg_" + String(u.inst.name).replace("/", "_")
	root.transform = Transform3D(InstrumentUnit.dial_basis(u.inst.facing), u.inst.position)
	add_child(root)
	_overlays[u.inst.name] = root
	var r: float = u.inst.radius_m
	var impact: Vector3 = Vector3(u.impact_uv.x, u.impact_uv.y, 0.0) * r * 0.8
	if u.glass != InstrumentUnit.Glass.INTACT:
		var shattered: bool = u.glass == InstrumentUnit.Glass.SHATTERED
		# Szybka: pajęczyna pęknięć (brzegi tekstury przezroczyste).
		var q: MeshInstance3D = _quad(root, Vector2(2.1 * r, 2.1 * r), impact * 0.25 + Vector3(0, 0, 0.0075),
				DamageTextures.cracks(u.crack_seed, shattered), Color(1, 1, 1, 0.95), true)
		q.name = "Cracks"
		if shattered:
			# Wyrwana szybka odsłania tarczę; przestrzelina w tarczy (ciemny otwór).
			var hole: MeshInstance3D = _quad(root, Vector2(0.5 * r, 0.5 * r), impact + Vector3(0, 0, 0.0055),
					DamageTextures.hole_albedo(u.crack_seed), Color(1, 1, 1, 1), false)
			hole.name = "FaceHole"
	if u.obscured > 0.0:
		var film: MeshInstance3D = _disc(root, r, Vector3(0, 0, 0.008), Color(0.12, 0.08, 0.03, clampf(u.obscured, 0.0, 1.0) * 0.85))
		film.name = "Film"


func _quad(parent: Node3D, size: Vector2, pos: Vector3, tex: Texture2D, col: Color, unshaded: bool) -> MeshInstance3D:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var qm: QuadMesh = QuadMesh.new()
	qm.size = size
	mi.mesh = qm
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.albedo_texture = tex
	m.albedo_color = col
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	if unshaded:
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mi.material_override = m
	mi.position = pos
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(mi)
	return mi


func _disc(parent: Node3D, r: float, pos: Vector3, col: Color) -> MeshInstance3D:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var cyl: CylinderMesh = CylinderMesh.new()
	cyl.top_radius = r
	cyl.bottom_radius = r
	cyl.height = 0.001
	cyl.radial_segments = 24
	mi.mesh = cyl
	mi.rotation = Vector3(PI * 0.5, 0.0, 0.0)
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.albedo_color = col
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.roughness = 0.2
	mi.material_override = m
	mi.position = pos
	parent.add_child(mi)
	return mi
