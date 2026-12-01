## Rejestruje akcje wejścia w InputMap (klawiatura, mysz, gamepad).
## Trzymane w kodzie zamiast w project.godot, żeby mapowanie było czytelne
## w review; ustawienia gracza (M8) nadpiszą je z pliku.
class_name InputSetup
extends RefCounted

const KEYS: Dictionary = {
	# Chodzenie
	&"move_forward": [KEY_W], &"move_back": [KEY_S],
	&"move_left": [KEY_A], &"move_right": [KEY_D],
	&"crew_grab": [KEY_SHIFT], &"interact": [KEY_F],
	# Pilot (gdy siedzi): drążek, pedały, gaz
	&"pitch_down": [KEY_W, KEY_UP], &"pitch_up": [KEY_S, KEY_DOWN],
	&"roll_left": [KEY_A, KEY_LEFT], &"roll_right": [KEY_D, KEY_RIGHT],
	&"yaw_left": [KEY_Q], &"yaw_right": [KEY_E],
	&"throttle_up": [KEY_PAGEUP, KEY_EQUAL], &"throttle_down": [KEY_PAGEDOWN, KEY_MINUS],
	&"autopilot_toggle": [KEY_Z],
	&"trim_nose_up": [KEY_END], &"trim_nose_down": [KEY_HOME],
	&"brakes": [KEY_B], &"parking_brake": [KEY_P], &"tailwheel_lock": [KEY_L],
	&"gear_toggle": [KEY_G], &"flaps_down": [KEY_BRACKETRIGHT], &"flaps_up": [KEY_BRACKETLEFT],
	# Widoki i debug
	&"view_exterior": [KEY_F2], &"zoom_view": [KEY_C], &"free_look": [KEY_ALT], &"debug_overlay": [KEY_F3],
	&"debug_turn_left": [KEY_1], &"debug_turn_right": [KEY_2],
	&"debug_pushover": [KEY_3], &"debug_level": [KEY_4], &"debug_runway": [KEY_5],
	&"debug_fighters": [KEY_6], &"debug_airfield": [KEY_7],
	&"debug_turbulence": [KEY_T], &"debug_cabin_fire": [KEY_8], &"debug_flak": [KEY_9], &"release_mouse": [KEY_ESCAPE], &"help_toggle": [KEY_H],
}


static func ensure_actions() -> void:
	for action: StringName in KEYS:
		if not InputMap.has_action(action):
			InputMap.add_action(action, 0.2)
		for key: int in KEYS[action]:
			var ev: InputEventKey = InputEventKey.new()
			ev.physical_keycode = key as Key
			if not InputMap.action_has_event(action, ev):
				InputMap.action_add_event(action, ev)
	# Swobodne rozglądanie także spod kółka myszy (trzymany środkowy przycisk).
	var mmb: InputEventMouseButton = InputEventMouseButton.new()
	mmb.button_index = MOUSE_BUTTON_MIDDLE
	if not InputMap.action_has_event(&"free_look", mmb):
		InputMap.action_add_event(&"free_look", mmb)
	_add_axis(&"pitch_down", JOY_AXIS_LEFT_Y, 1.0)
	_add_axis(&"pitch_up", JOY_AXIS_LEFT_Y, -1.0)
	_add_axis(&"roll_left", JOY_AXIS_LEFT_X, -1.0)
	_add_axis(&"roll_right", JOY_AXIS_LEFT_X, 1.0)
	_add_axis(&"yaw_left", JOY_AXIS_TRIGGER_LEFT, 1.0)
	_add_axis(&"yaw_right", JOY_AXIS_TRIGGER_RIGHT, 1.0)


static func _add_axis(action: StringName, axis: JoyAxis, value: float) -> void:
	var ev: InputEventJoypadMotion = InputEventJoypadMotion.new()
	ev.axis = axis
	ev.axis_value = value
	if not InputMap.action_has_event(action, ev):
		InputMap.action_add_event(action, ev)
