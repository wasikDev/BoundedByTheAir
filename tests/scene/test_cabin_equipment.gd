## Gaśnice CO2 i butle A-4 do wzięcia (CabinEquipment, PlayerEquipment):
## osobne węzły poza łączonymi detalami, zdjęcie z uchwytu i odłożenie,
## gaszenie strefy ognia, oddech z butli na wysokości.
extends GdUnitTestSuite

var _origin: WorldOrigin
var _aircraft: AircraftNode
var _crew: CrewMember
var _eq: PlayerEquipment


func before_test() -> void:
	_origin = auto_free(WorldOrigin.new())
	add_child(_origin)
	_aircraft = AircraftNode.new()
	_aircraft.aircraft_data = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	_origin.add_child(_aircraft)
	_aircraft.sim_frozen = true
	_crew = CrewMember.new()
	_crew.aircraft = _aircraft
	_crew.position = Vector3(0.0, 0.4, 3.0)
	_aircraft.hull.add_child(_crew)
	_eq = auto_free(PlayerEquipment.new())
	add_child(_eq)
	var cam: Camera3D = auto_free(Camera3D.new())
	add_child(cam)
	var ui: CanvasLayer = auto_free(CanvasLayer.new())
	add_child(ui)
	_eq.setup(_aircraft, _crew, cam, ui)


func _count(kind: CabinEquipment.Kind) -> int:
	var n: int = 0
	for it: CabinEquipment.Item in _aircraft.equipment.items:
		if it.kind == kind:
			n += 1
	return n


## Indeks uchwytu z przedmiotem danego rodzaju najbliższego punktowi.
func _mount_near(kind: CabinEquipment.Kind, p: Vector3) -> int:
	var best: int = -1
	for i: int in _aircraft.equipment.mounts.size():
		var m: CabinEquipment.Mount = _aircraft.equipment.mounts[i]
		if m.kind == kind and m.item >= 0 and (best < 0 or m.center.distance_to(p) < _aircraft.equipment.mounts[best].center.distance_to(p)):
			best = i
	return best


## Celuje w środek uchwytu z odległości 0,6 m i wciska F.
func _take(mount_i: int) -> bool:
	var c: Vector3 = _aircraft.equipment.mounts[mount_i].center
	var eye: Vector3 = c + Vector3(0.0, 0.0, 0.6) if c.x == 0.0 else c - Vector3(signf(c.x) * 0.6, 0.0, 0.0)
	_eq.hover(eye, (c - eye).normalized())
	return _eq.interact()


func test_items_are_separate_nodes_on_mounts() -> void:
	var e: CabinEquipment = _aircraft.equipment
	assert_object(e).is_not_null()
	assert_int(_count(CabinEquipment.Kind.EXTINGUISHER)).is_equal(5)
	assert_int(_count(CabinEquipment.Kind.OXYGEN)).is_equal(4)
	for it: CabinEquipment.Item in e.items:
		# Nie połączone przez StaticBatcher: każdy przedmiot ma własną siatkę.
		assert_object(it.mesh.get_parent()).is_same(e)
		assert_int(it.mount).is_greater_equal(0)


func test_take_and_put_back_extinguisher() -> void:
	var mi: int = _mount_near(CabinEquipment.Kind.EXTINGUISHER, Vector3(0.65, 0.55, 2.35))
	assert_bool(_take(mi)).is_true()
	assert_int(_eq.extinguisher).is_greater_equal(0)
	assert_int(_aircraft.equipment.mounts[mi].item).is_equal(-1)
	# Wolny uchwyt da się wskazać i odłożyć gaśnicę z powrotem.
	assert_bool(_take(mi)).is_true()
	assert_int(_eq.extinguisher).is_equal(-1)
	assert_int(_aircraft.equipment.mounts[mi].item).is_greater_equal(0)


func test_extinguisher_puts_out_radio_fire() -> void:
	var fire: FireZones = _aircraft.fm.systems.fire
	var z: FireZones.Zone = fire.zone(&"radio_room")
	z.intensity = 0.9
	z.fuel_l = 3.0
	var mi: int = _mount_near(CabinEquipment.Kind.EXTINGUISHER, z.position)
	assert_bool(_take(mi)).is_true()
	var it: CabinEquipment.Item = _aircraft.equipment.items[_eq.extinguisher]
	# Stoi 1,5 m przed ogniem i celuje w niego.
	var eye: Vector3 = z.position + Vector3(0.0, 0.3, -1.5)
	_eq.update_view(Transform3D(Basis.looking_at(z.position - eye), eye), false)
	_eq.spraying = true
	var t: float = 0.0
	while z.intensity > 0.0 and t < 15.0:
		_eq.physics(1.0 / 60.0)
		fire.step(1.0 / 60.0)
		t += 1.0 / 60.0
	print("radio fire out after %.1f s, CO2 left %.2f kg" % [t, it.co2_kg])
	assert_float(z.intensity).is_equal(0.0)
	assert_float(t).is_less(8.0)
	assert_float(it.co2_kg).is_between(0.1, CabinEquipment.CO2_KG)
	assert_float(z.inert_s).is_greater(0.0)
	assert_str(String(_eq.aimed_zone(eye, (z.position - eye).normalized()))).is_equal("radio_room")


func test_empty_extinguisher_stops() -> void:
	var mi: int = _mount_near(CabinEquipment.Kind.EXTINGUISHER, Vector3(0.0, 0.0, 9.6))
	assert_bool(_take(mi)).is_true()
	var it: CabinEquipment.Item = _aircraft.equipment.items[_eq.extinguisher]
	_eq.spraying = true
	for i: int in int(CabinEquipment.CO2_KG / PlayerEquipment.CO2_RATE_KG_S * 60.0) + 60:
		_eq.physics(1.0 / 60.0)
	assert_float(it.co2_kg).is_equal(0.0)
	assert_bool(_eq.spraying).is_false()


## 25 000 ft: bez butli gracz traci przytomność w kilka minut, z butlą A-4
## oddycha, a butla się opróżnia.
func _hold_altitude(seconds: float) -> void:
	var env: SystemEnv = _aircraft.fm.systems.env
	for i: int in int(seconds * 10.0):
		env.ambient_kpa = 37.6
		env.ambient_c = -35.0
		_eq.physics(0.1)


func test_walking_at_altitude_without_bottle_passes_out() -> void:
	_hold_altitude(300.0)
	assert_bool(_eq.conscious()).is_false()


func test_portable_bottle_keeps_player_conscious() -> void:
	var mi: int = _mount_near(CabinEquipment.Kind.OXYGEN, Vector3(-1.0, 0.8, 3.7))
	assert_bool(_take(mi)).is_true()
	var it: CabinEquipment.Item = _aircraft.equipment.items[_eq.bottle]
	assert_bool(it.mesh.visible).is_false()
	_hold_altitude(300.0)
	print("A-4 after 5 min at 25 000 ft standing: %.1f L, SpO2 %.2f" % [it.o2_l, _eq.me.spo2])
	assert_bool(_eq.conscious()).is_true()
	assert_bool(_eq.me.on_portable).is_true()
	assert_float(it.o2_l).is_less(CrewOxygen.PORTABLE_L - 1.0)
	assert_float(_eq.me.spo2).is_greater(CrewOxygen.SPO2_IMPAIRED)


## Strumień przerwany za wcześnie: płonąca strefa z paliwem znowu rośnie.
func test_fire_regrows_when_spray_stops_early() -> void:
	var fire: FireZones = _aircraft.fm.systems.fire
	var z: FireZones.Zone = fire.zone(&"radio_room")
	z.intensity = 0.9
	z.fuel_l = 3.0
	assert_bool(_take(_mount_near(CabinEquipment.Kind.EXTINGUISHER, z.position))).is_true()
	var eye: Vector3 = z.position + Vector3(0.0, 0.3, -1.5)
	_eq.update_view(Transform3D(Basis.looking_at(z.position - eye), eye), false)
	_eq.spraying = true
	for i: int in 60:
		_eq.physics(1.0 / 60.0)
		fire.step(1.0 / 60.0)
	var after_spray: float = z.intensity
	assert_float(after_spray).is_less(0.9)
	_eq.spraying = false
	for i: int in 180:
		_eq.physics(1.0 / 60.0)
		fire.step(1.0 / 60.0)
	assert_float(z.intensity).is_greater(after_spray)
