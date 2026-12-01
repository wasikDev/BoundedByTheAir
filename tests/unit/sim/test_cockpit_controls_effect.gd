## Audyt kokpitu: każdy przełącznik, przycisk, dźwignia i pokrętło z danych
## kokpitu (cockpit.tres) zmienia coś w symulacji. Dla każdego elementu dwa
## identyczne przebiegi (z przestawionym elementem i bez), potem porównanie
## wskazań przyrządów, wartości instalacji i stanu silników/płatowca.
## Tabela wyników trafia na wyjście testu (raport audytu).
extends GdUnitTestSuite

const TESTBOX: String = "res://data/aircraft/testbox/aircraft.tres"
const DT: float = 1.0 / 120.0
const KIND_NAMES: PackedStringArray = ["dźwignia", "przełącznik", "przycisk", "pokrętło", "kołyska"]


func _make() -> FlightModel:
	var data: AircraftData = load(TESTBOX) as AircraftData
	return FlightModel.new(data, Atmosphere.new(7))


## Scenariusz, w którym działanie elementu da się zobaczyć (na ziemi przy
## pracujących silnikach, w locie, przy wyłączonych silnikach...).
func _scenario(binding: String) -> String:
	if binding == "vac/select":
		return "vac"
	if binding == "fuel/gauge_select":
		return "tanks"
	if binding.begins_with("starter/"):
		return "cold"
	if binding.begins_with("fuel/xfer_from_"):
		return "xfer_from"
	if binding in ["fuel/xfer_to_2", "fuel/xfer_to_3"]:
		return "xfer_to_inner"
	if binding.begins_with("fuel/xfer_to_") or binding == "fuel/transfer_pump":
		return "xfer_to"
	if binding.begins_with("fuel/tokyo_"):
		return "tokyo"
	if binding.begins_with("deice/group_"):
		return "deice"
	if binding in ["elevator_trim", "gear_down"] or binding.begins_with("feather/") \
			or binding.begins_with("turbo/") or binding.begins_with("boost/") or binding == "deice/on":
		return "air"
	if binding in ["parking_brake", "tailwheel_lock"]:
		return "taxi"
	return "ground"


func _setup(sc: String) -> FlightModel:
	var fm: FlightModel = _make()
	match sc:
		"air", "deice":
			fm.reset_level(4000.0, 75.0)
			if sc == "deice":
				fm.systems.controls.set_value(&"deice/on", 1.0)
			for e: EngineControls in fm.controls.engines:
				e.throttle = 0.75
				e.prop_lever = 0.85
				e.boost = 6.0
		"cold":
			fm.reset_on_ground(0.0, false)
			for e: EngineControls in fm.controls.engines:
				e.ignition = true
				e.throttle = 0.1
		"taxi":
			fm.reset_on_ground(0.0, true)
			fm.controls.parking_brake = false
			# Asymetryczny ciąg: samolot toczy się i skręca.
			fm.controls.engines[0].throttle = 0.55
			fm.controls.engines[1].throttle = 0.55
		_:
			fm.reset_on_ground(0.0, true)
			for e: EngineControls in fm.controls.engines:
				e.throttle = 0.25
			if sc == "vac":
				# Silnik 2 (pompa podciśnienia wybrana domyślnie) stoi.
				fm.controls.engines[1].ignition = false
			elif sc.begins_with("xfer_"):
				# Przelew: pompa włączona i otwarte zawory „do” (albo „z”) innych
				# zbiorników; przestawiany zawór otwiera drogę jednemu zbiornikowi.
				var other: String = "to" if sc == "xfer_from" else "from"
				var open: Array = [1, 2, 3, 4]
				if sc == "xfer_to":
					open = [2, 3]
				elif sc == "xfer_to_inner":
					open = [1, 4]
				for n: int in open:
					fm.systems.controls.set_value(StringName("fuel/xfer_%s_%d" % [other, n]), 1.0)
				fm.systems.controls.set_value(&"fuel/transfer_pump", 1.0)
			elif sc == "tokyo":
				for side: String in ["L", "R"]:
					var tk: FluidNode = fm.systems.element(StringName("fuel/tokyo_" + side)) as FluidNode
					tk.fluid_l = tk.d.volume_l * 0.5
				for n: int in [1, 4]:
					var mt: FluidNode = fm.systems.element(StringName("fuel/main_%d" % n)) as FluidNode
					mt.fluid_l = mt.d.volume_l * 0.5
			elif sc == "tanks":
				# Zbiorniki z różną ilością paliwa (przełącznik paliwomierza).
				for n: int in 4:
					var t: FluidNode = fm.systems.element(StringName("fuel/main_%d" % (n + 1))) as FluidNode
					t.fluid_l *= 1.0 - 0.2 * n
	return fm


func _snapshot(fm: FlightModel, inst: FlightInstruments) -> Dictionary:
	var s: Dictionary = {}
	for k: Variant in inst.values:
		s["i:" + str(k)] = float(inst.values[k])
	if fm.systems != null:
		for k: Variant in fm.systems.values:
			s["s:" + str(k)] = float(fm.systems.values[k])
	for i: int in fm.engines.size():
		var e: Powerplant = fm.engines[i]
		for f: String in ["rpm", "blade_angle_deg", "cht_c", "oil_temp_c", "map_inhg", "bhp", "turbo_rpm",
				"carb_air_c", "fuel_flow_kg_h", "cowl_position", "intercooler_shutter", "oil_l", "starter_flywheel"]:
			s["e%d:%s" % [i, f]] = float(e.get(f))
	if fm.systems != null:
		for nd: FluidNode in fm.systems.fluid(&"fuel").nodes:
			if nd.d.kind == FluidNodeData.Kind.TANK:
				s["t:" + String(nd.d.id)] = nd.fluid_l
	s["gear"] = fm.gear.extension
	s["flaps"] = fm.flap_position
	var p: Vector3 = Vector3(fm.state.position.x, fm.state.position.y, fm.state.position.z)
	s["pos_x"] = p.x
	s["pos_z"] = p.z
	s["alt"] = p.y
	var b: Basis = fm.state.basis()
	s["pitch"] = asin(clampf(-b.z.y, -1.0, 1.0))
	s["yaw"] = atan2(-b.z.x, -b.z.z)
	for i: int in fm.dilution_l.size():
		s["dil%d" % i] = fm.dilution_l[i]
	if fm.systems != null:
		for net: DcNetwork in fm.systems.dc:
			for ld: DcLoad in net.loads:
				s["l:" + String(ld.d.id)] = ld.current
			for src: DcSource in net.sources:
				s["src:" + String(src.d.id)] = src.current
		for k: Variant in fm.systems.controls._values:
			s["c:" + str(k)] = float(fm.systems.controls._values[k])
	return s


## Nowe położenie elementu (z drugiego końca zakresu względem obecnego).
func _flipped(c: CockpitControlData, cur: float) -> float:
	match c.kind:
		CockpitControlData.Kind.BUTTON:
			return 1.0
		CockpitControlData.Kind.TOGGLE:
			return 0.0 if cur >= 0.5 else 1.0
	var mid: float = 0.5 * (c.min_value + c.max_value)
	return c.min_value if cur > mid else c.max_value


func _run(c: CockpitControlData, flip: bool, seconds: float) -> Dictionary:
	var fm: FlightModel = _setup(_scenario(c.binding))
	var inst: FlightInstruments = FlightInstruments.new()
	for i: int in int(1.0 / DT):
		fm.step(DT)
		inst.step(DT, fm)
	var cur: float = fm.controls.get_value(c.binding)
	if is_nan(cur):
		cur = c.min_value
	var target: float = _flipped(c, cur)
	# Największe ciśnienie w gumach odladzaczy w czasie przebiegu (rozdzielacz
	# pompuje grupy po kolei, więc chwila końcowa nie wystarcza).
	var boots_max: Dictionary = {}
	for i: int in int(seconds / DT):
		if flip:
			# Przycisk trzymany cały czas (rozrusznik, pompa ręczna).
			fm.controls.set_value(c.binding, target)
		fm.step(DT)
		inst.step(DT, fm)
		if fm.systems != null and fm.systems.fluid(&"vac") != null:
			for nd: FluidNode in fm.systems.fluid(&"vac").nodes:
				if String(nd.d.id).begins_with("boots_"):
					boots_max[String(nd.d.id)] = maxf(float(boots_max.get(String(nd.d.id), 0.0)), nd.pressure_kpa)
	var snap: Dictionary = _snapshot(fm, inst)
	for k: String in boots_max:
		snap["vmax:" + k] = boots_max[k]
	snap["_known"] = not is_nan(fm.controls.get_value(c.binding))
	return snap


## Czego się spodziewać po elemencie: klucze migawki, z których co najmniej
## jeden musi się zmienić (pierwszy skutek, który widzi załoga albo instalacja).
func _expected(binding: String) -> PackedStringArray:
	var p: PackedStringArray = binding.split("/")
	var n: int = int(p[1]) if p.size() > 1 and p[1].is_valid_int() else -1
	var last: String = p[p.size() - 1]
	var tail_n: int = int(last.right(1)) - 1 if last.right(1).is_valid_int() else -1
	match p[0]:
		"throttle", "ignition", "starter", "prop_lever":
			return ["e%d:rpm" % n, "e%d:blade_angle_deg" % n]
		"boost":
			return ["e%d:turbo_rpm" % n, "e%d:map_inhg" % n]
		"mixture":
			return ["e%d:fuel_flow_kg_h" % n]
		"cowl_flaps":
			return ["e%d:cowl_position" % n]
		"feather":
			return ["e%d:blade_angle_deg" % n]
	match binding:
		"gear_down": return ["gear"]
		"flaps": return ["flaps"]
		"parking_brake": return ["pos_z"]
		"tailwheel_lock": return ["yaw"]
		"elevator_trim": return ["pitch"]
		"hyd/pump", "hyd/hand_pump": return ["i:hyd_psi"]
		"vac/select": return ["i:suction_inhg"]
		"deice/on": return ["i:deicer_psi"]
		"fuel/gauge_select": return ["i:fuel_qty_gal"]
		"elec/panel_lights": return ["l:instrument_lights"]
	if binding.begins_with("deice/group_"):
		return ["vmax:boots_" + binding.trim_prefix("deice/group_")]
	if binding.begins_with("fire/co2_"):
		return ["s:fire/co2_left"]
	if binding == "fuel/transfer_pump":
		return ["l:fuel_transfer_pump", "t:main_2"]
	if binding.begins_with("fuel/xfer_") or binding.begins_with("fuel/tokyo_"):
		return ["t:" + ("tokyo_" + last.right(1) if last.begins_with("tokyo") else "main_%d" % (tail_n + 1))]
	if binding == "elec/apu":
		return ["src:apu"]
	if binding.begins_with("fuel/booster_"):
		return ["l:booster_%d" % (tail_n + 1)]
	if binding.begins_with("fuel/shutoff_"):
		return ["i:fuel_psi/%d" % tail_n]
	if binding.begins_with("elec/gen_") or binding.begins_with("elec/battery_"):
		return ["src:" + last]
	if binding.begins_with("elec/"):
		return ["l:" + last]
	if binding.begins_with("suit/"):
		return ["l:suit_" + last]
	if binding == "radio/command":
		return ["l:command_radio"]
	# Pulpit radiowy pilotów (PilotRadio): sygnał radiokompasu, tarcze
	# odbiorników i poziomy w słuchawkach pilotów.
	if binding.begins_with("radio/cmd_tune_"):
		return ["i:cmd_tune_" + last.right(1)]
	if binding.begins_with("radio/adf_") or binding.begins_with("radio/cmd_"):
		return ["i:adf_signal", "i:pilot_rx_tone", "i:pilot_rx_voice", "i:pilot_rx_noise", "i:pilot_rx_tone_hz"]
	if binding.begins_with("oil/dilute_"):
		return ["dil%d" % tail_n]
	if binding.begins_with("turbo/intercooler_"):
		return ["e%d:intercooler_shutter" % tail_n]
	return []


func _diff(a: Dictionary, b: Dictionary, binding: String) -> PackedStringArray:
	var out: PackedStringArray = []
	for k: String in a:
		if k.begins_with("_") or not b.has(k):
			continue
		# Samo położenie przełącznika to nie skutek.
		if k == "c:" + binding:
			continue
		var x: float = a[k]
		var y: float = b[k]
		if is_nan(x) and is_nan(y):
			continue
		var tol: float = 1e-3 * maxf(1.0, maxf(absf(x), absf(y)))
		if absf(x - y) > tol or is_nan(x) != is_nan(y):
			out.append("%s %.2f→%.2f" % [k, x, y])
	return out


func test_every_cockpit_control_changes_the_simulation() -> void:
	var cd: CockpitData = (load(TESTBOX) as AircraftData).cockpit
	assert_object(cd).is_not_null()
	var dead: PackedStringArray = []
	var lines: PackedStringArray = ["| element | rodzaj | wiązanie | skutek (przykład) |", "|---|---|---|---|"]
	var bases: Dictionary = {}
	for c: CockpitControlData in cd.controls:
		# Rozrusznik inercyjny: rozpędzanie koła ok. 10-15 s, potem sprzęgnięcie.
		var secs: float = {"ground": 15.0, "cold": 25.0, "deice": 40.0}.get(_scenario(c.binding), 10.0)
		# Przebieg bez zmiany jest ten sam dla całego scenariusza.
		var sc: String = _scenario(c.binding)
		if not bases.has(sc):
			bases[sc] = _run(c, false, secs)
		var base: Dictionary = bases[sc]
		var moved: Dictionary = _run(c, true, secs)
		var d: PackedStringArray = _diff(base, moved, c.binding)
		var want: PackedStringArray = _expected(c.binding)
		var hit: PackedStringArray = []
		for x: String in d:
			for w: String in want:
				if x.begins_with(w + " "):
					hit.append(x)
		var ex: String = ", ".join(hit.slice(0, 2)) if not hit.is_empty() else "**BRAK** (" + ", ".join(want) + ")"
		if not bool(moved["_known"]):
			ex = "**nieznane wiązanie** " + ex
		lines.append("| %s | %s | `%s` | %s |" % [c.title, KIND_NAMES[c.kind], c.binding, ex])
		if hit.is_empty() or not bool(moved["_known"]):
			dead.append(c.binding)
	print("\n".join(lines))
	assert_array(dead).override_failure_message("elementy bez skutku: " + ", ".join(dead)).is_empty()
