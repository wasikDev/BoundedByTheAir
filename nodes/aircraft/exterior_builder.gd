## Grafika zewnętrzna. Jeśli dane mają `exterior_model`, wstawia model
## glTF i zwraca węzły śmigieł. Bez modelu (albo z `debug_panels`) rysuje
## kadłub jako prostopadłościan i każdy panel aerodynamiczny jako płaską
## bryłę w swoim położeniu, więc widać dokładnie to, co liczy FDM.
class_name ExteriorBuilder
extends RefCounted

const FUSELAGE_CLEAR_HALF_WIDTH: float = 1.25


## Zwraca węzły śmigieł (kolejność jak `engines`), puste bez modelu.
static func build(data: AircraftData, parent: Node3D, debug_panels: bool = false) -> Array[Node3D]:
	var root: Node3D = Node3D.new()
	root.name = "Exterior"
	parent.add_child(root)
	var props: Array[Node3D] = []
	if data.exterior_model != null:
		var model: Node3D = data.exterior_model.instantiate() as Node3D
		model.name = "Model"
		root.add_child(model)
		for path: String in data.propeller_nodes:
			var p: Node3D = model.get_node_or_null(NodePath(path)) as Node3D
			if p == null:
				push_error("ExteriorBuilder: brak węzła śmigła '%s' w modelu" % path)
				continue
			props.append(p)
		EngineDetail.build(model)  # silniki R-1820 i otwierane osłony (Model/EngineDetail)
		if not debug_panels:
			return props
	_build_panels(data, root, data.exterior_model == null)
	return props


static func _build_panels(data: AircraftData, root: Node3D, with_fuselage: bool) -> void:
	var skin: StandardMaterial3D = StandardMaterial3D.new()
	skin.albedo_color = Color(0.62, 0.64, 0.6)
	skin.metallic = 0.7
	skin.roughness = 0.45
	if with_fuselage and data.interior != null:
		var fus: MeshInstance3D = MeshInstance3D.new()
		var fm: BoxMesh = BoxMesh.new()
		fm.size = data.interior.exterior_size
		fus.mesh = fm
		fus.position = data.interior.exterior_center
		fus.material_override = skin
		fus.name = "Fuselage"
		root.add_child(fus)
	var control_mat: StandardMaterial3D = skin.duplicate()
	control_mat.albedo_color = Color(0.5, 0.52, 0.48)
	for s: SurfaceData in data.surfaces:
		if s.kind != SurfaceData.Kind.LIFTING:
			continue
		var n: Vector3 = s.normal.normalized()
		var chord_dir: Vector3 = (Vector3.FORWARD - n * Vector3.FORWARD.dot(n)).normalized()
		var span_dir: Vector3 = chord_dir.cross(n).normalized()
		var center: Vector3 = s.position + chord_dir * (-0.25 * s.chord_m + 0.5 * s.chord_m) * -1.0
		var span: float = s.span_m
		# Nie rysuj skrzydła wewnątrz kadłuba (kabina byłaby przecięta).
		var inner_x: float = absf(s.position.x) - 0.5 * s.span_m * absf(span_dir.x)
		if absf(span_dir.x) > 0.9 and inner_x < FUSELAGE_CLEAR_HALF_WIDTH:
			var cut: float = FUSELAGE_CLEAR_HALF_WIDTH - inner_x
			span -= cut
			center += span_dir * signf(s.position.x * span_dir.x) * 0.5 * cut
		var mi: MeshInstance3D = MeshInstance3D.new()
		var box: BoxMesh = BoxMesh.new()
		box.size = Vector3(span, maxf(0.12 * s.chord_m, 0.1), s.chord_m)
		mi.mesh = box
		mi.basis = Basis(span_dir, n, -chord_dir).rotated(span_dir, deg_to_rad(s.incidence_deg))
		mi.position = center
		mi.material_override = control_mat if s.control != SurfaceData.ControlSurface.NONE else skin
		mi.name = String(s.name)
		root.add_child(mi)
	var nacelle_mat: StandardMaterial3D = skin.duplicate()
	nacelle_mat.albedo_color = Color(0.3, 0.3, 0.3)
	for t: EngineInstallData in data.engines:
		var nac: MeshInstance3D = MeshInstance3D.new()
		var cyl: CylinderMesh = CylinderMesh.new()
		cyl.top_radius = 0.7
		cyl.bottom_radius = 0.6
		cyl.height = 3.0
		nac.mesh = cyl
		nac.rotation = Vector3(deg_to_rad(90.0), 0.0, 0.0)
		nac.position = t.position + Vector3(0.0, 0.0, 1.0)
		nac.material_override = nacelle_mat
		nac.name = String(t.name)
		root.add_child(nac)
