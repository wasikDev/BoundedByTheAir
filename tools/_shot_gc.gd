extends SceneTree
var s: Node
var n: int = 0
func _initialize() -> void:
	s = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(s)
func _process(_d: float) -> bool:
	n += 1
	if n == 5:
		for c: Node in s.find_children("*", "Control", true, false):
			(c as Control).visible = false
		var p: PlayerCrewController = s.get("player")
		p.set_process(false)
		var a: AircraftNode = s.get("aircraft")
		a.sim_frozen = true
		a.visible = false
		var af: FieldAirfield = (s.get("airfields") as Array)[0]
		var wo: WorldOrigin = s.get("world_origin")
		wo.shift_to(wo.to_world(af.position))
	if n >= 10:
		var af2: FieldAirfield = (s.get("airfields") as Array)[0]
		var b: Transform3D = af2.global_transform
		var cam: Camera3D = (s.get("player") as PlayerCrewController).camera
		var shots: Array = [[b * Vector3(-14.0, 7.0, 22.0), b * Vector3(10.0, 0.5, 40.0)], [b * Vector3(-4.0, 2.2, 52.0), b * Vector3(10.0, 0.8, 36.0)]]
		var k: int = 0 if n < 16 else 1
		var e: Vector3 = shots[k][0]
		cam.global_transform = Transform3D(Basis.looking_at(shots[k][1] - e, Vector3.UP), e)
		cam.fov = 55.0
	if n == 15:
		root.get_viewport().get_texture().get_image().save_png("res://reports/screens/fighters/17_ground_crew_row.png")
	if n == 21:
		root.get_viewport().get_texture().get_image().save_png("res://reports/screens/fighters/18_ground_crew_close.png")
	return n > 21
