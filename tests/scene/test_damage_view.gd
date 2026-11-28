## Grafika uszkodzeń: trafienie z symulacji trafia na prawdziwą siatkę
## modelu (shader wycina otwór), od środka decal ze światłem, szyba pęka,
## tarcze kokpitu dostają pęknięte szybki.
extends GdUnitTestSuite

var _origin: WorldOrigin
var _aircraft: AircraftNode


func before_test() -> void:
	_origin = auto_free(WorldOrigin.new())
	add_child(_origin)
	_aircraft = AircraftNode.new()
	_aircraft.aircraft_data = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	_aircraft.sim_frozen = true
	_origin.add_child(_aircraft)


func _hole_counts() -> int:
	var total: int = 0
	var meshes: Array[Node] = _aircraft.get_node("Visual/Exterior/Model").find_children("*", "MeshInstance3D", true, false)
	if _aircraft.fuselage != null:
		meshes.append(_aircraft.fuselage.skin)
	for n: Node in meshes:
		var mi: MeshInstance3D = n as MeshInstance3D
		for s: int in mi.mesh.get_surface_count():
			var m: ShaderMaterial = mi.get_surface_override_material(s) as ShaderMaterial
			if m != null and m.get_shader_parameter("hole_count") != null:
				total += int(m.get_shader_parameter("hole_count"))
	return total


func test_fuselage_hit_cuts_model_and_lights_interior() -> void:
	assert_object(_aircraft.damage_view).is_not_null()
	var af: AirframeDamage = _aircraft.fm.airframe
	af.apply_hit(HitEvent.mg131(Vector3(4.0, 0.2, 5.5), Vector3.LEFT, 3))
	_aircraft.damage_view.flush()
	assert_int(_hole_counts()).is_greater_equal(1)
	var interior: Node = _aircraft.get_node("Visual/Interior")
	assert_int(interior.find_children("HoleDecal", "Decal", true, false).size()).is_greater_equal(1)
	assert_int(interior.find_children("LightBeam", "MeshInstance3D", true, false).size()).is_greater_equal(1)


func test_windshield_hit_shows_cracks() -> void:
	var af: AirframeDamage = _aircraft.fm.airframe
	af.apply_hit(HitEvent.mg17(Vector3(-0.45, 1.555, -5.515), Vector3(0.0, -0.3, 1.0), 4))
	_aircraft.damage_view.flush()
	var visual: Node = _aircraft.get_node("Visual")
	assert_int(visual.find_children("GlassCrack", "MeshInstance3D", true, false).size()).is_greater_equal(1)


func test_damaged_dial_gets_cracked_glass_overlay() -> void:
	var av: Avionics = _aircraft.fm.avionics
	av.unit(&"altimeter").glass = InstrumentUnit.Glass.SHATTERED
	var view: CockpitDamageView = _aircraft.cockpit.get_node("CockpitDamage") as CockpitDamageView
	view.refresh()
	assert_object(view.get_node_or_null("Dmg_altimeter/Cracks")).is_not_null()
	assert_object(view.get_node_or_null("Dmg_altimeter/FaceHole")).is_not_null()
	assert_object(view.get_node_or_null("Dmg_ias")).is_null()


## Pod długim ostrzałem: otwory dokładane po kilka na klatkę, przestrzelin
## od środka nie przybywa bez końca (wydajność, PR #53).
func test_heavy_fire_is_budgeted_and_capped() -> void:
	var af: AirframeDamage = _aircraft.fm.airframe
	for i: int in 40:
		af.apply_hit(HitEvent.mg151_he(Vector3(4.0, 0.2 + 0.01 * i, 2.0 + 0.2 * i), Vector3.LEFT, 100 + i))
	var view: DamageView = _aircraft.damage_view
	assert_int(view.pending_holes()).is_greater(DamageView.HOLES_PER_FRAME)
	var before: int = view.pending_holes()
	await await_idle_frame()
	assert_int(view.pending_holes()).is_less(before)
	view.flush()
	var interior: Node = _aircraft.get_node("Visual/Interior")
	var decals: int = 0
	for d: Node in interior.find_children("*", "Decal", true, false):
		if not d.is_queued_for_deletion():
			decals += 1
	assert_int(decals).is_less_equal(DamageView.MAX_INTERIOR_DECALS)
