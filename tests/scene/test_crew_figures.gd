## Postacie załogi R79 (CrewFigures): figura na każdym stanowisku z paczki,
## strzelcy stopami na podłodze, kula obraca figurę, a stanowisko zajęte
## przez gracza chowa swoją figurę.
extends GdUnitTestSuite

var _origin: WorldOrigin
var _aircraft: AircraftNode
var _crew: CrewMember


func before_test() -> void:
	_origin = auto_free(WorldOrigin.new())
	add_child(_origin)
	_aircraft = AircraftNode.new()
	_aircraft.aircraft_data = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	_origin.add_child(_aircraft)
	_aircraft.sim_frozen = true
	_crew = CrewMember.new()
	_crew.aircraft = _aircraft
	_crew.position = Vector3(0.0, 0.4, 6.0)
	_aircraft.hull.add_child(_crew)


func test_figure_on_every_crew_station() -> void:
	var f: CrewFigures = _aircraft.crew_figures
	assert_object(f).is_not_null()
	assert_int(f.figures.size()).is_equal(CrewFigures.FIGURES.size())


func test_waist_gunners_stand_on_floor() -> void:
	for i: int in 3:
		await get_tree().physics_frame
	for st: StringName in [&"waist_left", &"waist_right"]:
		var fig: Node3D = _aircraft.crew_figures.figures[st]
		# Podłoga burt R75: y = -0.5.
		assert_float(fig.position.y).is_equal_approx(-0.5, 0.02)
		assert_float(fig.basis.get_scale().y).is_between(CrewFigures.MIN_FIT_SCALE - 0.001, 1.0)


func test_ball_figure_turns_with_ball() -> void:
	var fig: Node3D = _aircraft.crew_figures.figures[&"ball_turret"]
	var t: PoweredTurret = _aircraft.fuselage.find_child("BallTurret", true, false) as PoweredTurret
	var p0: Vector3 = fig.global_position
	t.aim_direction(Vector3(0.0, -1.0, -0.2))
	t.snap()
	assert_float(fig.global_position.distance_to(p0)).is_greater(0.05)


func test_seated_player_hides_own_station_figure() -> void:
	var f: CrewFigures = _aircraft.crew_figures
	f.observer = _crew
	var interior: InteriorData = _aircraft.aircraft_data.interior
	_crew.position = interior.station_positions[interior.station_index(&"copilot")]
	assert_bool(_crew.try_sit(0.3)).is_true()
	assert_str(_crew.station_name()).is_equal("copilot")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool((f.figures[&"copilot"] as Node3D).visible).is_false()
	assert_bool((f.figures[&"pilot"] as Node3D).visible).is_true()
	_crew.stand_up()
	_crew.position = Vector3(0.0, 0.4, 6.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool((f.figures[&"copilot"] as Node3D).visible).is_true()


## Figury mają szkielet, a kość głowy obraca się w stronę błysku flaku.
func test_head_turns_toward_flak() -> void:
	var f: CrewFigures = _aircraft.crew_figures
	var life: CrewFigures.Life = f._life[&"radio"]
	assert_object(life.skeleton).is_not_null()
	assert_int(life.skeleton.find_bone("Head")).is_greater_equal(0)
	var d0: Vector3 = life.face_dir()
	f._on_blast(_aircraft.fuselage.global_transform * Vector3(80.0, 10.0, 2.0), 1.0, true)
	for i: int in 90:
		await get_tree().process_frame
	assert_float(life.face_dir().angle_to(d0)).is_greater(0.2)


## Tułów przechyla się przy bocznym przeciążeniu (zakręt bez ślizgu: nie,
## ślizg/turbulencja: tak). Nawigator siedzi: przechyla się kość Spine,
## a nogi (Body) zostają.
func test_body_leans_with_side_g() -> void:
	var s: RigidState = _aircraft.fm.state
	s.orientation = Quaternion.IDENTITY
	s.angular_velocity = Vector3.ZERO
	s.angular_accel = Vector3.ZERO
	s.accel_body = Vector3(-4.0, 0.0, 0.0)
	var life: CrewFigures.Life = _aircraft.crew_figures._life[&"navigator"]
	for i: int in 60:
		await get_tree().process_frame
	assert_float(life.torso_up().angle_to(Vector3.UP)).is_greater(0.05)
	assert_float(life.body.basis.y.angle_to(Vector3.UP)).is_less(0.001)


## Strzelec AI (jest gracz) porusza karabinem, a figura idzie za lufą.
func test_ai_gunner_scans_and_figure_follows_gun() -> void:
	var f: CrewFigures = _aircraft.crew_figures
	f.observer = _crew
	var g: FlexibleGun = _aircraft.find_child("WaistGunR", true, false) as FlexibleGun
	var fig: Node3D = f.figures[&"waist_right"]
	var y0: float = g.yaw
	var b0: Basis = fig.basis
	for i: int in 240:
		await get_tree().process_frame
	assert_float(absf(g.yaw - y0)).is_greater(0.02)
	assert_float(fig.basis.z.angle_to(b0.z)).is_greater(0.02)


## Burtowi pochylają się do nisko zawieszonego karabinu: oko bliżej
## celownika, głowa pod stropem, stopy na podłodze, dłonie przy uchwytach.
func test_waist_gunners_crouch_to_sight() -> void:
	for i: int in 3:
		await get_tree().physics_frame
	await get_tree().process_frame
	await get_tree().process_frame
	var f: CrewFigures = _aircraft.crew_figures
	for st: StringName in [&"waist_left", &"waist_right"]:
		var fig: Node3D = f.figures[st]
		var life: CrewFigures.Life = f._life[st]
		var g: FlexibleGun = life.weapon as FlexibleGun
		var eye: Vector3 = fig.transform * (fig.get_meta(&"eye") as Vector3)
		# Oko zeszło w stronę celownika (najwyżej MAX_CROUCH_DROP), a figura
		# ma skalę 1:1 (pochylona mieści się pod stropem burt R75).
		var eye_rest: Vector3 = fig.get_meta(&"eye_rest")
		assert_float(eye.y).is_between(g.sight_eye_point().y - 0.05, fig.position.y + eye_rest.y - CrewFigures.MAX_CROUCH_DROP + 0.02)
		assert_float(fig.basis.get_scale().y).is_equal_approx(1.0, 0.001)
		var sk: Skeleton3D = life.skeleton
		sk.force_update_all_bone_transforms()
		var to_fig: Transform3D = life.body.transform * life._skeleton_in_body()
		for side: String in [".L", ".R"]:
			var foot: Vector3 = to_fig * sk.get_bone_global_pose(sk.find_bone("Foot" + side)).origin
			var rest: Vector3 = to_fig * sk.get_bone_global_rest(sk.find_bone("Foot" + side)).origin
			assert_float(foot.y).is_equal_approx(rest.y, 0.03)
		# Dłonie przy uchwytach (w promieniu 15 cm od środka uchwytów).
		var d: Vector3 = g.barrel_direction().normalized()
		var grip: Vector3 = g.sight_eye_point() + d * CrewFigures.Life.GRIP_AHEAD + Vector3.DOWN * CrewFigures.Life.GRIP_DOWN
		for side: String in [".L", ".R"]:
			var h: Vector3 = fig.transform * (to_fig * sk.get_bone_global_pose(sk.find_bone("Hand" + side)).origin)
			assert_float(h.distance_to(grip)).is_less(0.2)


## Zabity (trafienie) członek załogi: jego postać osuwa się do przodu,
## pozostali siedzą prosto.
func test_killed_crew_member_slumps() -> void:
	var s: RigidState = _aircraft.fm.state
	s.orientation = Quaternion.IDENTITY
	s.angular_velocity = Vector3.ZERO
	s.angular_accel = Vector3.ZERO
	s.accel_body = Vector3.ZERO
	_aircraft.fm.oxygen.member(&"navigator").take_wound(1.0, 0.0)
	var dead: CrewFigures.Life = _aircraft.crew_figures._life[&"navigator"]
	var alive: CrewFigures.Life = _aircraft.crew_figures._life[&"radio"]
	for i: int in 60:
		await get_tree().process_frame
	assert_float(dead.slump).is_equal(CrewFigures.SLUMP_DEAD)
	assert_float(dead.torso_up().angle_to(Vector3.UP)).is_greater(0.4)
	assert_float(alive.slump).is_equal(0.0)
	assert_float(alive.torso_up().angle_to(Vector3.UP)).is_less(0.15)


## Strzelec AI ogona bierze myśliwiec za ogonem na cel: lufa w jego stronę
## i ogień seriami; zabity strzelec przestaje strzelać.
func test_ai_tail_gunner_fires_at_fighter_behind() -> void:
	var f: CrewFigures = _aircraft.crew_figures
	f.observer = _crew
	var behind: Vector3 = _aircraft.global_transform * Vector3(15.0, 30.0, 420.0)
	var fighter: FighterNode = FighterNode.spawn(_origin, _aircraft, behind, Vector3.ZERO, 5, FighterData.fw190a6())
	fighter.set_physics_process(false)
	var tail: CrewWeapon = null
	for w: Node in _aircraft.find_children("*", "CrewWeapon", true, false):
		if (w as CrewWeapon).station == &"tail":
			tail = w as CrewWeapon
	assert_object(tail).is_not_null()
	var fired: bool = false
	for i: int in 180:
		await get_tree().process_frame
		fired = fired or tail.trigger
	assert_bool(fired).is_true()
	var parent: Node3D = tail.get_parent() as Node3D
	var to_f: Vector3 = (fighter.global_position - parent.global_transform * tail.position).normalized()
	var barrel_w: Vector3 = (parent.global_transform.basis * tail.barrel_direction()).normalized()
	assert_float(barrel_w.angle_to(to_f)).is_less(0.1)
	_aircraft.fm.oxygen.member(&"tail").take_wound(1.0, 0.0)
	for i: int in 5:
		await get_tree().process_frame
	assert_bool(tail.trigger).is_false()


## Karabin nosa bez postaci: strzela bombardier (AI) do myśliwca z przodu.
func test_bombardier_fires_nose_gun_at_fighter_ahead() -> void:
	var f: CrewFigures = _aircraft.crew_figures
	f.observer = _crew
	var ahead: Vector3 = _aircraft.global_transform * Vector3(5.0, 5.0, -450.0)
	var fighter: FighterNode = FighterNode.spawn(_origin, _aircraft, ahead, Vector3.ZERO, 6, FighterData.fw190a6())
	fighter.set_physics_process(false)
	var nose: CrewWeapon = null
	for w: Node in _aircraft.find_children("*", "CrewWeapon", true, false):
		if (w as CrewWeapon).station == &"nose_gun":
			nose = w as CrewWeapon
	assert_object(nose).is_not_null()
	var fired: bool = false
	for i: int in 180:
		await get_tree().process_frame
		fired = fired or nose.trigger
	assert_bool(fired).is_true()
	_aircraft.fm.oxygen.member(&"bombardier").take_wound(1.0, 0.0)
	for i: int in 5:
		await get_tree().process_frame
	assert_bool(nose.trigger).is_false()
