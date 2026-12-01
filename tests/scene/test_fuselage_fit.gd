## Części dokładane do kadłuba z modelu (płyty pokładu pilotów, rama i klapa
## włazu radia) leżą na wysokościach z siatek modelu, a nie ze stałych
## poprzedniej wersji kadłuba (R75 -> R87: pokład +0.11 m, dach radia +0.25 m).
extends GdUnitTestSuite

var _fm: FuselageModel


func before_test() -> void:
	if not FuselageModel.available():
		return
	_fm = auto_free(FuselageModel.new())
	add_child(_fm)
	_fm.build()


func _boxes(nm: String) -> Array[MeshInstance3D]:
	var out: Array[MeshInstance3D] = []
	for n: Node in _fm.get_children():
		if n is MeshInstance3D and String(n.name).begins_with(nm):
			out.append(n)
	return out


func _model_aabb(nm: String) -> AABB:
	var mi: MeshInstance3D = _fm.model.find_child(nm, true, false) as MeshInstance3D
	return _fm.global_transform.affine_inverse() * mi.global_transform * mi.get_aabb()


func test_flight_deck_plates_at_model_deck_height() -> void:
	if _fm == null:
		return
	var deck_top: float = _model_aabb("R41_Raised_Flight_Deck").end.y
	_fm.cut_flight_deck(AircraftNode.R75_TUNNEL_HOLE)
	var plates: Array[MeshInstance3D] = _boxes("FlightDeckPlate")
	assert_int(plates.size()).is_greater(0)
	for p: MeshInstance3D in plates:
		var top: float = p.position.y + 0.5 * (p.mesh as BoxMesh).size.y
		assert_float(top).is_equal_approx(deck_top, 0.005)
	# Drabinka sięga od tunelu do pokładu.
	var rail: MeshInstance3D = _boxes("LadderRail")[0]
	var rail_top: float = rail.position.y + 0.5 * (rail.mesh as BoxMesh).size.y
	assert_float(rail_top).is_equal_approx(deck_top, 0.005)


func test_radio_hatch_frame_sits_in_roof() -> void:
	if _fm == null:
		return
	var hatch: Vector3 = AircraftNode.R75_RADIO_HATCH
	var zc: float = 0.5 * (hatch.y + hatch.z)
	# Najniższy wierzchołek wręg radia (dach opada do tyłu).
	var roof_low: float = INF
	for n: Node in _fm.model.find_children("R36_Radio_Ring*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n
		roof_low = minf(roof_low, (_fm.global_transform.affine_inverse() * mi.global_transform * mi.get_aabb()).end.y)
	_fm.open_roof_hatch(hatch, Vector3(0.0, 1.4, zc))
	for f: MeshInstance3D in _boxes("RoofHatchFrame"):
		var top: float = f.position.y + 0.5 * (f.mesh as BoxMesh).size.y
		# Rama przechodzi przez poszycie: góra nad dachem, nie wisi pod nim.
		assert_float(top).is_greater(roof_low - 0.02)


## Gródź nosa za nawigatorem: zamyka przekrój poszycia (bez prześwitu na
## boki i nad tablicę), zostawia otwór tunelu jak w kolizji i nie wystaje
## poza poszycie.
func test_nose_bulkhead_closes_section_and_keeps_tunnel_open() -> void:
	if _fm == null or _fm.skin == null:
		return
	var bh: MeshInstance3D = _fm.add_nose_bulkhead()
	assert_object(bh).is_not_null()
	var xf: Transform3D = _fm.global_transform.affine_inverse() * bh.global_transform
	var faces: PackedVector3Array = bh.mesh.get_faces()
	for i: int in faces.size():
		faces[i] = xf * faces[i]
	var hits: Callable = func(x: float, y: float) -> bool:
		var o: Vector3 = Vector3(x, y, FuselageModel.NOSE_BULKHEAD_Z - 0.3)
		for t: int in range(0, faces.size(), 3):
			if Geometry3D.ray_intersects_triangle(o, Vector3.BACK, faces[t], faces[t + 1], faces[t + 2]) != null:
				return true
		return false
	# Zakryte: boki przy poszyciu, środek nad otworem, pod tablicą.
	for p: Vector2 in [Vector2(-0.8, 0.3), Vector2(0.8, 0.3), Vector2(0.0, 0.5), Vector2(0.0, 1.1),
			Vector2(-0.6, -0.5), Vector2(0.6, -0.5)]:
		assert_bool(hits.call(p.x, p.y)).override_failure_message("prześwit w (%.2f, %.2f)" % [p.x, p.y]).is_true()
	# Otwór tunelu: od podłogi nosa do góry otworu w kolizji.
	var o: Vector3 = FuselageModel.NOSE_BULKHEAD_OPENING
	for p: Vector2 in [Vector2(0.0, -0.9), Vector2(-o.x + 0.05, -0.6), Vector2(o.x - 0.05, -0.6), Vector2(0.0, o.y - 0.03)]:
		assert_bool(hits.call(p.x, p.y)).override_failure_message("zasłonięty tunel w (%.2f, %.2f)" % [p.x, p.y]).is_false()
	# W obrysie poszycia.
	for v: Vector3 in faces:
		assert_float(v.distance_to(_fm._clamp_into_skin(v, 0.0))).is_less(0.01)
