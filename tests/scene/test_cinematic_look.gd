## Wygląd filmowy: ustawienia (zapis/odczyt), podmiana środowiska i powrót
## do oryginału, brud na materiałach samolotu i jego zdjęcie, szron przy
## mrozie na wysokości, kamera przesunięta tylko lekko (bez skoków).
extends GdUnitTestSuite

const DT: float = 1.0 / 60.0

var _scene: Node3D
var _origin: WorldOrigin
var _aircraft: AircraftNode
var _cam: Camera3D
var _we: WorldEnvironment
var _env: Environment
var _look: CinematicLook


func before_test() -> void:
	VisualSettings.current().reset_defaults()
	_scene = auto_free(Node3D.new())
	add_child(_scene)
	_env = Environment.new()
	_we = WorldEnvironment.new()
	_we.environment = _env
	_scene.add_child(_we)
	var sun: DirectionalLight3D = DirectionalLight3D.new()
	_scene.add_child(sun)
	_origin = WorldOrigin.new()
	_scene.add_child(_origin)
	_aircraft = AircraftNode.new()
	_aircraft.aircraft_data = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	_aircraft.start_altitude_m = 7600.0
	_aircraft.sim_frozen = true
	_origin.add_child(_aircraft)
	_cam = Camera3D.new()
	_scene.add_child(_cam)
	_look = CinematicLook.attach(_scene, _aircraft, _cam, null)


func after_test() -> void:
	VisualSettings.current().reset_defaults()


func test_settings_roundtrip() -> void:
	var path: String = "user://test_grafika.cfg"
	var s: VisualSettings = VisualSettings.new()
	s.vignette = 0.2
	s.newsreel = 0.7
	s.ambient_occlusion = false
	s.save_file(path)
	var r: VisualSettings = VisualSettings.new()
	r.load_file(path)
	assert_float(r.vignette).is_equal_approx(0.2, 0.001)
	assert_float(r.newsreel).is_equal_approx(0.7, 0.001)
	assert_bool(r.ambient_occlusion).is_false()
	DirAccess.remove_absolute(ProjectSettings.globalize_path(path))


func test_environment_swap_and_restore() -> void:
	assert_object(_we.environment).is_not_same(_env)
	assert_int(_we.environment.tonemap_mode).is_equal(Environment.TONE_MAPPER_AGX)
	assert_bool(_we.environment.fog_enabled).is_true()
	assert_object(_cam.attributes).is_not_null()
	VisualSettings.current().set_value("cinematic", false)
	assert_object(_we.environment).is_same(_env)
	assert_object(_cam.attributes).is_null()
	VisualSettings.current().set_value("cinematic", true)
	assert_object(_we.environment).is_not_same(_env)


func test_grime_added_and_removed() -> void:
	var n: int = _look._grimed.size()
	assert_int(n).is_greater(0)
	for m: Material in _look._grimed:
		assert_object(m.next_pass).is_not_null()
	var some: Material = _look._grimed[0]
	VisualSettings.current().set_value("grime", 0.0)
	assert_int(_look._grimed.size()).is_equal(0)
	assert_object(some.next_pass).is_null()


func test_frost_at_altitude_and_small_camera_offset() -> void:
	_cam.global_transform = Transform3D(Basis.IDENTITY, Vector3(0.0, 1.0, 0.0))
	for i: int in 30:
		_cam.global_transform = Transform3D(Basis.IDENTITY, Vector3(0.0, 1.0, 0.0))
		_look._process(DT)
	var frost: float = float(_look._post_mat.get_shader_parameter(&"frost"))
	assert_float(frost).is_greater(0.3)
	# Kamera po efektach: najwyżej kilka cm i ułamek stopnia od ustawienia kontrolera.
	assert_float(_cam.global_position.distance_to(Vector3(0.0, 1.0, 0.0))).is_less(0.07)
	assert_float(_cam.global_basis.get_euler().length()).is_less(0.02)


## Lot ustalony z pracującymi silnikami: kamera stoi w miejscu (bez drgań
## od silników), także przy kilku klatkach na sekundę.
func test_no_constant_shake_in_steady_flight() -> void:
	for dt: float in [DT, 1.0 / 12.0, 0.25]:
		var first: Transform3D = Transform3D()
		for i: int in 40:
			_cam.global_transform = Transform3D(Basis.IDENTITY, Vector3(0.0, 1.0, 0.0))
			_look._process(dt)
			if i == 20:
				first = _cam.global_transform
		var last: Transform3D = _cam.global_transform
		assert_float(last.origin.distance_to(first.origin)).is_less(1e-4)
		assert_float((last.basis.get_euler() - first.basis.get_euler()).length()).is_less(1e-5)


## Wstrząs od wybuchu przy niskim fps wygasa (sprężyna nie rozkołysuje się
## od dużego kroku czasu).
func test_blast_kick_settles_at_low_fps() -> void:
	_look._kick_v = Vector3(0.6, 0.6, 0.6)
	for i: int in 20:
		_cam.global_transform = Transform3D(Basis.IDENTITY, Vector3(0.0, 1.0, 0.0))
		_look._process(0.3)
	assert_float(_look._kick.length()).is_less(1e-3)
	assert_float(_look._kick_v.length()).is_less(1e-2)
