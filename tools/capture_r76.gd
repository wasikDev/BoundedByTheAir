## Narzędzie deweloperskie: zrzuty skrzydeł, gondoli i usterzenia R76 z zewnątrz
## (tools/import_r76_exterior.py) do reports/screens/r76_*.png, też z wychylonymi
## sterami i klapami:
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1600x900x24" \
##     godot --path . --resolution 1600x900 -s res://tools/capture_r76.gd
extends SceneTree

var _scene: Node
var _frame: int = 0


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://reports/screens"))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)


## Wychylenia [deg]: lotki, klapy, ster wysokości, ster kierunku (+ jak w FDM).
func _deflect(a: AircraftNode, ail: float, flap: float, elev: float, rud: float) -> void:
	for i: int in a.fm.panels.size():
		var s: SurfaceData = a.fm.panels[i].data
		match s.control:
			SurfaceData.ControlSurface.AILERON_LEFT:
				a.fm.panel_deflection[i] = ail
			SurfaceData.ControlSurface.AILERON_RIGHT:
				a.fm.panel_deflection[i] = -ail
			SurfaceData.ControlSurface.FLAP:
				a.fm.panel_deflection[i] = flap
			SurfaceData.ControlSurface.ELEVATOR:
				a.fm.panel_deflection[i] = elev
			SurfaceData.ControlSurface.RUDDER:
				a.fm.panel_deflection[i] = rud


func _process(_dt: float) -> bool:
	_frame += 1
	var p: PlayerCrewController = _scene.get("player")
	if _frame == 30:
		for c: Node in _scene.find_children("*", "Control", true, false):
			(c as Control).visible = false
		p.exterior_view = true
		p.aircraft.set_interior_visible(false)
		p.set_process(false)
		p.aircraft.sim_frozen = true
		_deflect(p.aircraft, 0.0, 0.0, 0.0, 0.0)
	# [klatka, nazwa, pozycja kamery względem samolotu, punkt docelowy, fov]
	var shots: Array = [
			[60, "r76_side", Vector3(-30.0, 4.0, 4.0), Vector3(0, 0.5, 4.0), 50.0],
			[70, "r76_front", Vector3(4.0, 2.5, -26.0), Vector3(0, 0.5, 2.0), 62.0],
			[80, "r76_top", Vector3(0.0, 38.0, 4.5), Vector3(0, 0, 4.5), 50.0],
			[90, "r76_rear_quarter", Vector3(-18.0, 7.0, 26.0), Vector3(0, 0.5, 4.0), 50.0],
			[100, "r76_nacelles_close", Vector3(-9.0, 1.2, -8.5), Vector3(-5.0, 0.2, -2.0), 45.0],
			[110, "r76_nacelle_under", Vector3(-4.5, -3.2, -6.0), Vector3(-4.0, -0.4, -1.0), 50.0],
			[115, "r76_aileron_close", Vector3(-15.0, 4.0, 8.0), Vector3(-12.0, 0.6, 3.0), 45.0],
			[120, "r76_tail_close", Vector3(-7.0, 3.0, 20.0), Vector3(0, 1.5, 12.5), 50.0],
			[124, "r80_tail_side", Vector3(-5.5, 1.0, 14.6), Vector3(0, 0.7, 14.6), 45.0],
			[127, "r80_tail_rear_low", Vector3(2.5, -1.2, 19.0), Vector3(0, 0.4, 15.0), 45.0],
			[140, "r76_controls_deflected", Vector3(-14.0, 6.0, 20.0), Vector3(-3.0, 0.5, 6.0), 55.0],
			[145, "r80_rudder_deflected", Vector3(0.0, 3.5, 20.5), Vector3(0, 1.0, 14.5), 45.0],
			[150, "r76_flaps_down_under", Vector3(-10.0, -4.0, 14.0), Vector3(-6.0, 0.3, 3.0), 50.0],
			[165, "r80_gunner_view", Vector3(0.0, 0.5, 14.77), Vector3(0, 0.45, 17.0), 75.0],
			[170, "r80_compartment_inside", Vector3(0.0, 0.35, 13.2), Vector3(0, 0.3, 15.5), 80.0]]
	if _frame == 155:
		_deflect(p.aircraft, 0.0, 0.0, 0.0, 0.0)
		p.exterior_view = false
		p.aircraft.set_interior_visible(true)
	if _frame == 130:
		# Lotki: lewa w dół; klapy 40°; ster wysokości w górę; ster kierunku w prawo.
		_deflect(p.aircraft, 16.0, 40.0, -20.0, -25.0)
	for s: Array in shots:
		var plane: Transform3D = p.aircraft.get_global_transform_interpolated()
		if _frame >= int(s[0]) - 3 and _frame <= int(s[0]):
			var eye: Vector3 = plane * (s[2] as Vector3)
			var target: Vector3 = plane * (s[3] as Vector3)
			var up: Vector3 = plane.basis.y if absf((target - eye).normalized().dot(plane.basis.y)) < 0.95 else -plane.basis.z
			p.camera.global_transform = Transform3D(Basis.looking_at(target - eye, up), eye)
			p.camera.fov = float(s[4])
		if _frame == int(s[0]):
			root.get_viewport().get_texture().get_image().save_png("res://reports/screens/%s.png" % s[1])
	return _frame > 172
