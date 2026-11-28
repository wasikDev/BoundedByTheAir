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
