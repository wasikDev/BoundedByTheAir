## Dźwięk: biblioteka z manifestu, magistrale, silniki (warstwy obrotów,
## obciążenie, rozruch, turbo), strzały, wybuchy z opóźnieniem dźwięku,
## pętle pożarów/wycieków, trafienia.
extends GdUnitTestSuite

const DT: float = 1.0 / 60.0

var _origin: WorldOrigin
var _aircraft: AircraftNode


func before_test() -> void:
	_origin = auto_free(WorldOrigin.new())
	add_child(_origin)
	_aircraft = AircraftNode.new()
	_aircraft.aircraft_data = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	_aircraft.start_altitude_m = 7600.0
	_aircraft.sim_frozen = true
	_origin.add_child(_aircraft)


func _run(seconds: float) -> void:
	for i: int in int(seconds / DT):
		_aircraft.audio._process(DT)


func test_manifest_sounds_load() -> void:
	assert_int(AudioManifest.SOUNDS.size()).is_greater(100)
	for id: StringName in AudioManifest.SOUNDS:
		var s: AudioStream = AudioBank.stream(id)
		assert_object(s).override_failure_message("brak %s" % id).is_not_null()
		assert_float(s.get_length()).is_greater(0.005)
		if bool(AudioManifest.SOUNDS[id]["loop"]):
			if s is AudioStreamOggVorbis:
				assert_bool((s as AudioStreamOggVorbis).loop).is_true()
			else:
				assert_int((s as AudioStreamWAV).loop_mode).is_not_equal(AudioStreamWAV.LOOP_DISABLED)
	# Warstwy silnika: rosnące obroty, każda w dwóch wersjach obciążenia.
	var layers: Array = AudioBank.engine_layers()
	assert_int(layers.size()).is_greater_equal(5)
	for i: int in layers.size() - 1:
		assert_float(float(layers[i + 1][0])).is_greater(float(layers[i][0]))
	assert_int(AudioBank.randomizer("m2_int").streams_count).is_equal(5)


func test_buses_and_listener_inside() -> void:
	assert_object(_aircraft.audio).is_not_null()
	for b: StringName in [AudioBuses.EXTERIOR, AudioBuses.INTERIOR, AudioBuses.CABIN, &"Engine1", &"Engine4"]:
		assert_int(AudioServer.get_bus_index(b)).is_greater_equal(0)
	var e1: int = AudioServer.get_bus_index(&"Engine1")
	_aircraft.view_local = Vector3(0.0, 0.5, -4.5)
	_run(DT)
	assert_bool(_aircraft.audio.inside).is_true()
	assert_str(String(AudioServer.get_bus_send(e1))).is_equal("Interior")
	_aircraft.view_local = Vector3(NAN, NAN, NAN)
	_run(DT)
	assert_str(String(AudioServer.get_bus_send(e1))).is_equal("Exterior")


func test_engine_layers_follow_rpm_and_load() -> void:
	var e: Powerplant = _aircraft.fm.engines[0]
	var ea: EngineAudio = _aircraft.audio.engines[0]
	e.running = true
	e.rpm = 2350.0
	e.map_inhg = 40.0
	_run(1.0)
	var active: Array[AudioStreamPlayer3D] = ea.active_layers()
	assert_int(active.size()).is_equal(2)
	for p: AudioStreamPlayer3D in active:
		var id: String = (p.stream as AudioStreamOggVorbis).resource_path.get_file()
		assert_str(id).contains("_load")
		var rpm_ref: float = float(AudioManifest.SOUNDS[StringName(id.get_basename())]["rpm"])
		assert_float(p.pitch_scale).is_equal_approx(2350.0 / rpm_ref, 0.001)
	# Mały gaz: warstwy bez obciążenia.
	e.map_inhg = 14.0
	_run(1.5)
	for p: AudioStreamPlayer3D in ea.active_layers():
		assert_str((p.stream as AudioStreamOggVorbis).resource_path).contains("_coast")


func test_engine_start_sequence_sounds() -> void:
	var e: Powerplant = _aircraft.fm.engines[1]
	var ea: EngineAudio = _aircraft.audio.engines[1]
	e.running = false
	e.rpm = 0.0
	e.starter_flywheel = 0.8
	_run(0.5)
	assert_bool(ea.starter_player().playing).is_true()
	assert_float(ea.starter_player().pitch_scale).is_greater(0.8)
	# Sprzęgnięcie: wał kręcony rozrusznikiem, bez warstw spalania.
	e.starter_flywheel = 0.3
	e.starter_mesh = true
	e.rpm = 140.0
	_run(0.5)
	assert_bool(ea.crank_player().playing).is_true()
	assert_int(ea.active_layers().size()).is_equal(0)
	# Zapłon: silnik łapie, warstwy wracają, obracanie cichnie.
	e.running = true
	e.starter_mesh = false
	e.rpm = 700.0
	e.map_inhg = 20.0
	_run(1.0)
	assert_int(ea.active_layers().size()).is_greater(0)
	assert_bool(ea.crank_player().playing).is_false()


func test_turbo_whine_follows_turbo_rpm() -> void:
	var e: Powerplant = _aircraft.fm.engines[2]
	var ea: EngineAudio = _aircraft.audio.engines[2]
	e.turbo_rpm = 18000.0
	e.wastegate = 1.0
	_run(0.2)
	assert_bool(ea.turbo_player().playing).is_true()
	assert_float(ea.turbo_player().pitch_scale).is_equal_approx(0.9, 0.001)
	e.turbo_rpm = 0.0
	_run(0.2)
	assert_bool(ea.turbo_player().playing).is_false()


func test_gun_shot_plays_and_variant_follows_listener() -> void:
	var w: CrewWeapon = _aircraft.guns[0]
	var g: GunFx = w.gun_fx[0]
	var p: AudioStreamPlayer3D = _aircraft.audio.combat.gun_player(0)
	_aircraft.view_local = Vector3(0.0, 0.5, 4.0)
	_run(DT)
	g.fire_round()
	assert_bool(p.playing).is_true()
	assert_str(String(p.bus)).is_equal("Cabin")
	_aircraft.view_local = Vector3(NAN, NAN, NAN)
	_run(DT)
	assert_str(String(p.bus)).is_equal("Exterior")


func test_explosion_heard_after_sound_travel_time() -> void:
	var wa: WorldAudio = _aircraft.audio.world
	assert_object(wa).is_not_null()
	var fw: FxWorld = FxWorld.of(_aircraft)
	var c: float = ISA.speed_of_sound(_aircraft.fm.state.altitude())
	fw.explosion.emit(_aircraft.global_position + Vector3(0.0, 0.0, 300.0), &"flak", 1.0)
	assert_int(wa.pending_count()).is_equal(1)
	var t: float = 0.0
	while wa.pending_count() > 0 and t < 5.0:
		wa._process(DT)
		t += DT
	assert_float(t).is_equal_approx(300.0 / c, 0.05)


func test_close_flak_fragments_arrive_before_bang() -> void:
	var wa: WorldAudio = _aircraft.audio.world
	_aircraft.view_local = Vector3(0.0, 0.5, 2.0)
	FxWorld.of(_aircraft).explosion.emit(_aircraft.global_position + Vector3(25.0, 0.0, 0.0), &"flak", 1.0)
	# Huk, wstrząs poszycia i odłamki (czasem luźny przedmiot); odłamki pierwsze.
	assert_int(wa.pending_count()).is_between(3, 4)
	var first: Array = wa._pending[0]
	for p: Array in wa._pending:
		if float(p[0]) < float(first[0]):
			first = p
	assert_str(String(first[2])).is_equal("spall")
	var kinds: Array = wa._pending.map(func(p: Array) -> String: return String(p[2]).get_slice(":", 0) + ":" + String(p[2]).get_slice(":", 1))
	assert_array(kinds).contains(["hull_shock:hull_shock", "ext:near"])


func test_fire_and_leak_loops_follow_effects() -> void:
	var fx: AircraftFx = _aircraft.fx
	fx.set_effect(&"engine_2_turbo", AircraftFx.Kind.FIRE, 1.0)
	fx.on_leak(&"oxy_radio", &"oxygen", 2.0, Vector3.ZERO, &"oxygen_radio" if fx.has_anchor(&"oxygen_radio") else &"engine_1_cowl")
	for i: int in 120:
		fx._process(DT)
		_aircraft.audio._process(DT)
	assert_int(_aircraft.audio.combat.active_loops()).is_equal(2)
	fx.clear_manual()
	fx.on_leak_stopped(&"oxy_radio")
	for i: int in 400:
		fx._process(DT)
		_aircraft.audio._process(DT)
	assert_int(_aircraft.audio.combat.active_loops()).is_equal(0)


func test_hit_event_plays_at_hit_point() -> void:
	var fx: AircraftFx = _aircraft.fx
	fx.on_hit(Vector3(1.0, 0.3, 3.0), Vector3.RIGHT, 0.8)
	_assert_one_hit_at(Vector3(1.0, 0.3, 3.0))


func test_hit_kind_follows_severity_and_wing_hits_are_muffled_inside() -> void:
	var c: CombatAudio = _aircraft.audio.combat
	_aircraft.view_local = Vector3(0.0, 0.5, 4.0)
	_run(DT)
	c._play_hit(Vector3(0.9, 0.2, 2.0), 0.05)
	var h: AudioStreamPlayer3D = c._hits[(c._hit_next + c._hits.size() - 1) % c._hits.size()]
	assert_object(h.stream).is_same(c._streams["hit_light"])
	assert_str(String(h.bus)).is_equal("Cabin")
	var first: int = c._hit_next
	c._play_hit(Vector3(8.0, 0.3, 0.0), 0.9)
	var w: AudioStreamPlayer3D = c._hits[first]
	assert_object(w.stream).is_same(c._streams["hit_heavy"])
	assert_str(String(w.bus)).is_equal("Interior")


func test_cabin_breathing_horn_and_system_motors() -> void:
	var cab: CabinAudio = _aircraft.audio.cabin
	_aircraft.view_local = Vector3(0.0, 0.5, -4.5)
	# 7600 m: maska tlenowa.
	_run(0.1)
	assert_bool(cab.breath_playing()).is_true()
	# Podwozie schowane, gaz cofnięty: klakson.
	_aircraft.fm.gear.extension = 0.0
	_aircraft.fm.controls.set_all_throttles(0.05)
	_run(0.1)
	assert_bool(cab.horn_playing()).is_true()
	_aircraft.fm.controls.set_all_throttles(0.7)
	_run(0.1)
	assert_bool(cab.horn_playing()).is_false()
	# Pompy paliwa, hydrauliki i chorągiewkowania, przetwornice z instalacji.
	assert_int(cab.motor_count()).is_greater_equal(4)


func test_flare_and_chaff_sound() -> void:
	var fx: AircraftFx = _aircraft.fx
	var before: int = _playing_in(_aircraft.audio.combat)
	fx.sound_event.emit(&"flare", Vector3(0.0, 1.0, -3.0), 1.0)
	fx.sound_event.emit(&"chaff", Vector3(0.0, -1.0, 3.0), 1.0)
	assert_int(_playing_in(_aircraft.audio.combat)).is_equal(before + 2)


func _playing_in(n: Node) -> int:
	var k: int = 0
	for p: Node in n.get_children():
		var ap: AudioStreamPlayer3D = p as AudioStreamPlayer3D
		if ap != null and ap.playing:
			k += 1
	return k


func _assert_one_hit_at(pos: Vector3) -> void:
	# Trafienie plus ewentualne uszkodzenie blachy (rozdarcie, nity) w tym samym punkcie.
	var playing: int = 0
	for p: Node in _aircraft.audio.combat.get_children():
		var ap: AudioStreamPlayer3D = p as AudioStreamPlayer3D
		if ap != null and ap.playing:
			playing += 1
			assert_vector(ap.position).is_equal(pos)
	assert_int(playing).is_between(1, 2)


func test_gpt_pack_loaded_and_preferred() -> void:
	# Pętle WAV z paczki: zapętlone (smpl albo ustawione w kodzie).
	for id: StringName in [&"ext_cabin_engines", &"ext_cabin_airflow", &"ext_hull_vibration", &"ext_intercom_hiss", &"ext_turret_top_loop"]:
		var w: AudioStreamWAV = AudioBank.stream(id) as AudioStreamWAV
		assert_object(w).override_failure_message("brak %s" % id).is_not_null()
		assert_int(w.loop_mode).is_not_equal(AudioStreamWAV.LOOP_DISABLED)
	assert_int(AudioBank.variant_ids("ext_switch").size()).is_equal(4)
	assert_str(AudioBank.pick("switch", "switch")).is_equal("ext_switch")
	assert_str(AudioBank.pick("nie_ma", "switch")).is_equal("switch")
	# Pojedynczy dźwięk jako "warianty" (zapas dla brakujących w paczce).
	assert_int(AudioBank.variant_ids("door_stop").size()).is_equal(1)


func test_cabin_beds_from_gpt_pack_inside_only() -> void:
	_aircraft.view_local = Vector3(0.0, 0.5, -4.5)
	for e: Powerplant in _aircraft.fm.engines:
		e.running = true
		e.rpm = 2100.0
	_run(0.2)
	var engine_bed: AudioStreamPlayer = _aircraft.audio._engine_bed
	assert_bool(engine_bed.playing).is_true()
	assert_float(engine_bed.pitch_scale).is_equal_approx(1.0, 0.01)
	_aircraft.view_local = Vector3(NAN, NAN, NAN)
	_run(0.2)
	assert_bool(engine_bed.playing).is_false()


func test_turret_motor_start_loop_stop() -> void:
	var c: CombatAudio = _aircraft.audio.combat
	assert_int(c._turrets.size()).is_equal(2)
	_aircraft.view_local = Vector3(0.0, 0.5, 0.0)
	var t: Array = c._turrets[0]
	var tur: PoweredTurret = t[0] as PoweredTurret
	tur.drive = 1.0
	for i: int in 30:
		tur.yaw += 0.6 * DT
		_aircraft.audio._process(DT)
	assert_bool(c.turret_running(0)).is_true()
	if String(t[5]) != "":
		assert_bool(bool(t[6])).is_true()
	for i: int in 30:
		_aircraft.audio._process(DT)
	assert_bool(c.turret_running(0)).is_false()
	if String(t[5]) != "":
		assert_str((t[4] as AudioStreamPlayer3D).stream.resource_path).contains("stop")


func test_flak_pack_pair_follows_listener() -> void:
	var wa: WorldAudio = _aircraft.audio.world
	var fw: FxWorld = FxWorld.of(_aircraft)
	_aircraft.view_local = Vector3(0.0, 0.5, 2.0)
	fw.explosion.emit(_aircraft.global_position + Vector3(0.0, 0.0, 40.0), &"flak", 1.0)
	fw.explosion.emit(_aircraft.global_position + Vector3(0.0, 0.0, 600.0), &"flak", 1.0)
	var ext: Array = wa._pending.filter(func(p: Array) -> bool: return String(p[2]).begins_with("ext:"))
	assert_int(ext.size()).is_equal(2)
	for i: int in 300:
		wa._process(DT)
	var cab: int = 0
	for pl: AudioStreamPlayer3D in wa._pool:
		if pl.playing and pl.stream.resource_path.contains("kabina_"):
			cab += 1
			assert_str(String(pl.bus)).is_equal("Cabin")
	assert_int(cab).is_equal(2)


func test_heavy_hull_hit_opens_breach_with_airflow() -> void:
	_aircraft.view_local = Vector3(0.0, 0.5, 4.0)
	_aircraft.fm.airspeed_true = 120.0
	_run(DT)
	_aircraft.audio.combat._play_hit(Vector3(0.6, 0.4, 3.0), 0.9)
	_aircraft.audio.combat._play_hit(Vector3(0.7, 0.3, 3.2), 0.9)
	assert_int(_aircraft.audio.breach_count()).is_equal(1)
	_run(2.0)
	var flow: AudioStreamPlayer3D = _aircraft.audio._breaches[0][0]
	assert_bool(flow.playing).is_true()


func test_sick_engine_states_crossfade() -> void:
	var e: Powerplant = _aircraft.fm.engines[0]
	var ea: EngineAudio = _aircraft.audio.engines[0]
	e.running = true
	e.rpm = 1900.0
	e.fuel_supply = 1.0
	e.engine_health = 0.55
	_run(1.0)
	assert_float(ea.sick_weight("rough")).is_greater(0.9)
	e.engine_health = 0.05
	_run(1.0)
	assert_float(ea.sick_weight("dying")).is_greater(0.9)
	assert_float(ea.sick_weight("rough")).is_less(0.05)
	e.engine_health = 1.0
	_run(1.0)
	assert_float(ea.sick_weight("dying")).is_less(0.05)


func test_pack_gun_shots_by_perspective_and_burst_tail() -> void:
	var c: CombatAudio = _aircraft.audio.combat
	var w: CrewWeapon = _aircraft.guns[0]
	var g: GunFx = w.gun_fx[0]
	var p: AudioStreamPlayer3D = c.gun_player(0)
	assert_int(AudioBank.variant_ids("ext_m2_cab_near").size()).is_equal(12)
	_aircraft.view_local = Vector3(0.0, 0.5, 4.0)
	_run(DT)
	assert_object(p.stream).is_same(c._streams[String(c._guns[0][7])])
	assert_str(String(c._guns[0][7])).starts_with("m2_int")
	_aircraft.view_local = Vector3(NAN, NAN, NAN)
	_run(DT)
	assert_object(p.stream).is_same(c._streams["m2_ext"])
	# Seria i puszczenie spustu: ogon ostatniego strzału.
	g.trigger = true
	w.trigger = true
	_run(0.3)
	var tail: AudioStreamPlayer3D = c._guns[0][5]
	assert_bool(tail.playing).is_false()
	g.trigger = false
	w.trigger = false
	_run(DT * 2)
	assert_bool(tail.playing).is_true()


func test_new_m2_pack_and_charging_handle() -> void:
	var c: CombatAudio = _aircraft.audio.combat
	assert_str(AudioManifest.SOUNDS[&"ext_m2_cab_near_0"]["path"]).contains("/m2/")
	assert_int(AudioBank.variant_ids("ext_brass_m2").size()).is_greater(1)
	assert_bool(c._streams.has("charge")).is_true()
	# Przeładowanie raz na broń: nikt nie siedzi przy broni -> nic.
	c._update_charge()
	assert_bool(c.charged(_aircraft.guns[0])).is_false()


func test_fighter_gunfire_delayed_by_distance() -> void:
	var wa: WorldAudio = _aircraft.audio.world
	wa.gunfire(_aircraft.global_position + Vector3(0.0, 0.0, 150.0), &"mg151")
	wa.gunfire(_aircraft.global_position + Vector3(0.0, 0.0, 600.0), &"mg131")
	assert_int(wa.pending_count()).is_equal(2)
	var kinds: Array = wa._pending.map(func(p: Array) -> String: return String(p[2]))
	assert_array(kinds).contains_exactly(["mg151_near", "mg131_far"])
	# MG 17 (Fw 190 A-6): zastępczo 13 mm, wyżej.
	wa.gunfire(_aircraft.global_position + Vector3(0.0, 0.0, 100.0), &"mg17")
	var last: Array = wa._pending[wa._pending.size() - 1]
	assert_str(String(last[2])).is_equal("mg131_near")
	assert_float(float(last[5])).is_equal(1.3)


class FakeFlight:
	extends RefCounted
	var velocity: Vector3 = Vector3.ZERO


class FakeFighter:
	extends Node3D
	var flight: FakeFlight = FakeFlight.new()
	var pilot: int = 1


func test_enemy_gunfx_hooked_by_round_type() -> void:
	var wa: WorldAudio = _aircraft.audio.world
	var g: GunFx = GunFx.new()
	g.round_type = RoundBallistics.mg151_20()
	g.position = _aircraft.position + Vector3(0.0, 0.0, 200.0)
	_origin.add_child(g)
	g.shot.emit(g.global_position, Vector3.ZERO, false)
	assert_int(wa.pending_count()).is_equal(1)
	assert_str(String(wa._pending[0][2])).is_equal("mg151_near")
	g.queue_free()


func test_fighter_passing_close_plays_flyby() -> void:
	var wa: WorldAudio = _aircraft.audio.world
	var f: FakeFighter = FakeFighter.new()
	# 700 m przed, leci na nas 200 m/s, minie o 40 m: zbliżenie za 3,5 s.
	f.position = _aircraft.position + Vector3(40.0, 0.0, -700.0)
	f.flight.velocity = Vector3(0.0, 0.0, 200.0) + _aircraft.fm.state.velocity
	_origin.add_child(f)
	wa._process(DT)
	assert_int(wa.flybys_played).is_equal(1)
	assert_bool((f.get_node("FlybyAudio") as AudioStreamPlayer3D).playing).is_true()
	f.queue_free()
