## Narzędzie deweloperskie: siatki wnętrza (nos i kabina, z -6..-3), które
## wystają poza poszycie R101 (przekrój FuselageModel._skin_section_at):
##   godot --headless --path . -s res://tools/probe_r101_hull.gd
## Wypisuje „OUT <ile m> <ścieżka> <punkt>” (szyby i karabiny wystają celowo).
extends SceneTree
var _scene: Node
var _f: int = 0
func _initialize() -> void:
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)
func _process(_dt: float) -> bool:
	_f += 1
	if _f < 5:
		return false
	var a: AircraftNode = _scene.get("aircraft")
	var fus: FuselageModel = a.fuselage
	var secs: Dictionary = {}
	var res: Array = []
	for n: Node in a.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		if mi == fus.skin or not mi.is_visible_in_tree() or mi.mesh == null or String(mi.name).begins_with("Prop") or a.get_path_to(mi).get_concatenated_names().contains("Exterior"):
			continue
		var xf: Transform3D = a.global_transform.affine_inverse() * mi.global_transform
		var bb: AABB = xf * mi.get_aabb()
		if bb.end.z < -6.0 or bb.position.z > -3.0 or bb.size.length() > 6.0:
			continue
		var worst: float = 0.0
		var wp: Vector3
		var faces: PackedVector3Array = mi.mesh.get_faces()
		var step: int = maxi(1, faces.size() / 3000)
		for i: int in range(0, faces.size(), step):
			var p: Vector3 = xf * faces[i]
			if p.z < -5.94 or p.z > -3.0:
				continue
			var zk: float = snappedf(p.z, 0.05)
			if not secs.has(zk):
				secs[zk] = fus._skin_section_at(zk)
			var sec: Dictionary = secs[zk]
			var r: PackedFloat32Array = sec["r"]
			var d: Vector2 = Vector2(p.x, p.y - float(sec["yc"]))
			var k: int = int(floorf((d.angle() + PI) / TAU * r.size())) % r.size()
			var o: float = d.length() - r[k]
			if o > worst:
				worst = o
				wp = p
		if worst > 0.005:
			res.append([worst, String(a.get_path_to(mi)), wp])
	res.sort_custom(func(x: Array, y: Array) -> bool: return x[0] > y[0])
	for r: Array in res.slice(0, 50):
		print("OUT %.3f %s %s" % [r[0], r[1], r[2]])
	return true
