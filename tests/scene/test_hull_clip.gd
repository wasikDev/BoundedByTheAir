## Przycinanie modelu zewnętrznego do obrysu kadłuba (HullClip): część
## płyty wewnątrz walca kadłuba znika, część na zewnątrz zostaje.
extends GdUnitTestSuite


func test_plate_clipped_to_hull() -> void:
	var root: Node3D = auto_free(Node3D.new())
	add_child(root)
	# Kadłub: walec r = 1 m wzdłuż Z (od -5 do 5).
	var hull: MeshInstance3D = MeshInstance3D.new()
	var cyl: CylinderMesh = CylinderMesh.new()
	cyl.top_radius = 1.0
	cyl.bottom_radius = 1.0
	cyl.height = 10.0
	cyl.radial_segments = 32
	hull.mesh = cyl
	hull.rotation.x = PI * 0.5
	root.add_child(hull)
	# Statecznik: pionowa płyta od y = 0 do y = 3 przy x = 0.
	var fin: MeshInstance3D = MeshInstance3D.new()
	var plane: PlaneMesh = PlaneMesh.new()
	plane.size = Vector2(2.0, 3.0)
	plane.orientation = PlaneMesh.FACE_X
	plane.subdivide_width = 3
	var am: ArrayMesh = ArrayMesh.new()
	am.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, plane.get_mesh_arrays())
	fin.mesh = am
	fin.position = Vector3(0.0, 1.5, 0.0)
	var ext: Node3D = Node3D.new()
	root.add_child(ext)
	ext.add_child(fin)
	var prof: Dictionary = HullClip.profile(hull, root)
	assert_int(HullClip.clip(ext, root, prof)).is_equal(1)
	var low: float = INF
	var high: float = -INF
	for v: Vector3 in fin.mesh.get_faces():
		low = minf(low, v.y + 1.5)
		high = maxf(high, v.y + 1.5)
	assert_float(low).is_greater(0.98)
	assert_float(high).is_equal_approx(3.0, 0.01)
	# Nic w środku: siatka bez zmian.
	assert_int(HullClip.clip(ext, root, prof)).is_equal(0)
