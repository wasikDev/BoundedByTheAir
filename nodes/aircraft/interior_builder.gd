## Buduje kolizje wnętrza (w HullSpace) i grafikę wnętrza (pod samolotem)
## z tych samych prostopadłościanów InteriorData.
class_name InteriorBuilder
extends RefCounted

const COLORS: Dictionary = {
	InteriorData.BoxKind.STRUCTURE: Color(0.42, 0.45, 0.40),
	InteriorData.BoxKind.CATWALK: Color(0.55, 0.42, 0.25),
	InteriorData.BoxKind.HANDHOLD: Color(0.85, 0.78, 0.55),
	InteriorData.BoxKind.SEAT: Color(0.35, 0.22, 0.15),
	InteriorData.BoxKind.GLASS: Color(0.7, 0.85, 1.0, 0.12),
}


static func has_collision(kind: int) -> bool:
	return kind == InteriorData.BoxKind.STRUCTURE or kind == InteriorData.BoxKind.CATWALK


static func build_collision(data: InteriorData, hull: HullSpace) -> void:
	var body: StaticBody3D = StaticBody3D.new()
	body.name = "InteriorCollision"
	for i: int in data.box_centers.size():
		if not has_collision(data.box_kinds[i]):
			continue
		var cs: CollisionShape3D = CollisionShape3D.new()
		var box: BoxShape3D = BoxShape3D.new()
		box.size = data.box_sizes[i]
		cs.shape = box
		cs.position = data.box_centers[i]
		cs.name = data.box_names[i]
		body.add_child(cs)
	hull.add_child(body)


static func build_visual(data: InteriorData, parent: Node3D) -> void:
	var root: Node3D = Node3D.new()
	root.name = "Interior"
	parent.add_child(root)
	var materials: Dictionary = {}
	for kind: int in COLORS:
		var m: StandardMaterial3D = StandardMaterial3D.new()
		m.albedo_color = COLORS[kind]
		m.roughness = 0.8
		m.metallic = 0.3 if kind == InteriorData.BoxKind.STRUCTURE else 0.0
		if kind == InteriorData.BoxKind.GLASS:
			m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
			m.metallic = 0.0
			m.roughness = 0.05
		materials[kind] = m
	for i: int in data.box_centers.size():
		var mi: MeshInstance3D = MeshInstance3D.new()
		var mesh: BoxMesh = BoxMesh.new()
		mesh.size = data.box_sizes[i]
		mi.mesh = mesh
		mi.material_override = materials[data.box_kinds[i]]
		mi.position = data.box_centers[i]
		mi.name = data.box_names[i]
		root.add_child(mi)
	# Oświetlenie wnętrza: kadłub zasłania słońce poza oknami.
	for z: float in [-7.0, -0.5, 4.0, 8.5]:
		var light: OmniLight3D = OmniLight3D.new()
		light.position = Vector3(0.0, 0.7, z)
		light.omni_range = 5.0
		light.light_energy = 0.6
		light.light_color = Color(1.0, 0.92, 0.8)
		root.add_child(light)


## Najbliższy uchwyt w odległości `reach` od punktu (układ kadłuba).
static func near_handhold(data: InteriorData, point: Vector3, reach: float) -> bool:
	for i: int in data.box_centers.size():
		if data.box_kinds[i] != InteriorData.BoxKind.HANDHOLD:
			continue
		var half: Vector3 = data.box_sizes[i] * 0.5
		var c: Vector3 = data.box_centers[i]
		var closest: Vector3 = point.clamp(c - half, c + half)
		if closest.distance_to(point) <= reach:
			return true
	return false
