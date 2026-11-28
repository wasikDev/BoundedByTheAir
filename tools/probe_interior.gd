## Narzędzie deweloperskie: przegląd geometrii wnętrza pod kątem błędów
## (części poza poszyciem, duże płaskie płyty w kabinie, zdublowane siatki).
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -a -s "-screen 0 640x360x24" \
##     godot --path . -s res://tools/probe_interior.gd
## Wynik: reports/interior_probe.txt (jedna linia na podejrzaną siatkę).
extends SceneTree

const OUT: String = "res://reports/interior_probe.txt"
## Zakres wnętrza (z w układzie samolotu): od nosa do końca ogona.
const Z_MIN: float = -7.6
const Z_MAX: float = 15.6

var _scene: Node
var _frame: int = 0


func _initialize() -> void:
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)


func _path(n: Node, ac: Node) -> String:
	var parts: PackedStringArray = []
	var c: Node = n
	while c != null and c != ac:
		parts.insert(0, String(c.name))
		c = c.get_parent()
	return "/".join(parts)


func _process(_dt: float) -> bool:
	_frame += 1
	if _frame < 30:
		return false
	var ac: AircraftNode = _scene.get("aircraft") as AircraftNode
	var interior: InteriorData = ac.aircraft_data.interior
	var inv: Transform3D = ac.global_transform.affine_inverse()
	var lines: PackedStringArray = []
	# Tryb "-- x y z": siatki, których obrys zawiera punkt (najmniejsze pierwsze).
	var args: PackedStringArray = OS.get_cmdline_user_args()
	var at: Vector3 = Vector3.INF
	if args.size() >= 3:
		at = Vector3(args[0].to_float(), args[1].to_float(), args[2].to_float())
	var seen: Dictionary = {}
	var stack: Array[Node] = [ac]
	var count: int = 0
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		for ch: Node in n.get_children():
			stack.append(ch)
		if not n is GeometryInstance3D:
			continue
		var gi: GeometryInstance3D = n
		if not gi.is_visible_in_tree():
			continue
		var bb: AABB = inv * gi.global_transform * gi.get_aabb()
		var c: Vector3 = bb.get_center()
		if c.z < Z_MIN or c.z > Z_MAX or absf(c.x) > 2.2:
			continue
		count += 1
		var p: String = _path(gi, ac)
		if at != Vector3.INF:
			if bb.grow(0.02).has_point(at):
				lines.append("%08.3f  c=(%.2f,%.2f,%.2f) s=(%.2f,%.2f,%.2f)  %s" % [bb.get_volume(), c.x, c.y, c.z, bb.size.x, bb.size.y, bb.size.z, p])
			continue
		var s: Vector3 = bb.size
		var tags: PackedStringArray = []
		# Poza poszyciem: środek bryły dalej od osi niż ściana na tej wysokości.
		var hw: float = interior.skin_half_width(c.z, c.y)
		if hw > 0.0 and absf(c.x) > hw + 0.12 and s.length() < 3.0:
			tags.append("POZA(x %.2f > %.2f)" % [absf(c.x), hw])
		# Duża cienka płyta (blacha) poziomo/pionowo w kabinie.
		var dims: Array = [s.x, s.y, s.z]
		dims.sort()
		if dims[0] < 0.03 and dims[1] > 0.6 and dims[2] > 0.9 and absf(c.x) < 0.9:
			tags.append("PLYTA")
		# Duplikat: ta sama siatka w (prawie) tym samym miejscu.
		if gi is MeshInstance3D and (gi as MeshInstance3D).mesh != null:
			var key: String = "%d|%s" % [(gi as MeshInstance3D).mesh.get_rid().get_id(), str((c * 100.0).round())]
			if seen.has(key):
				tags.append("DUPLIKAT(" + String(seen[key]) + ")")
			else:
				seen[key] = p
		if not tags.is_empty():
			lines.append("%s  c=(%.2f,%.2f,%.2f) s=(%.2f,%.2f,%.2f)  %s" % [", ".join(tags), c.x, c.y, c.z, s.x, s.y, s.z, p])
	lines.sort()
	var f: FileAccess = FileAccess.open(OUT, FileAccess.WRITE)
	f.store_string("siatek we wnętrzu: %d, podejrzanych: %d\n" % [count, lines.size()])
	f.store_string("\n".join(lines) + "\n")
	f.close()
	print("probe: ", count, " siatek, ", lines.size(), " podejrzanych")
	return true
