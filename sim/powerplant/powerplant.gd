## Zespół napędowy: silnik tłokowy z turbosprężarką, śmigło o stałej
## prędkości obrotowej, temperatury, olej i awarie. Czysta symulacja
## (bez sceny), krok 120 Hz wołany z FlightModel.
##
## Wał: (I_silnika + I_śmigła * i^2) * dω/dt = Q_silnika + Q_rozrusznika
## - Q_śmigła * i, gdzie i = przełożenie (obroty śmigła / silnika).
## Regulator zmienia kąt łopat z ograniczoną prędkością, żeby utrzymać
## obroty z dźwigni. Bez oleju łopaty schodzą na mały skok (rozbiegnięcie).
class_name Powerplant
extends RefCounted

enum Failure { NONE, ENGINE, TURBO, TURBO_RUNAWAY, GOVERNOR }

const RPM_TO_RAD: float = TAU / 60.0
const MIN_PROP_RPS: float = 0.5
## Stała czasowa siłownika regulatora turbo przy ciepłym oleju [s].
const REGULATOR_TAU_S: float = 0.3
## Poniżej tego ciśnienia oleju łożyska i regulator śmigła nie mają smarowania [kPa].
const OIL_PRESSURE_MIN_KPA: float = 35.0

var install: EngineInstallData
var engine: EngineData
var prop: PropellerData

# --- stan ---
var running: bool = false
var rpm: float = 0.0
var blade_angle_deg: float = 20.0
var turbo_pressure_ratio: float = 1.0
var cht_c: float = 15.0
var oil_temp_c: float = 15.0
var oil_l: float = 0.0
## 1 = sprawny, 0 = zniszczony. Spada przy przegrzaniu i nadmiernych obrotach.
var engine_health: float = 1.0
var turbo_health: float = 1.0
var turbo_fire: bool = false
var failures: Dictionary = {}
## Dopływ paliwa (system paliwowy od M2b); bez paliwa silnik gaśnie.
var fuel_available: bool = true
## Jaka część potrzebnego paliwa dochodzi do gaźnika 0..1 (instalacja
## paliwowa): niedobór zubaża mieszankę, silnik traci moc i przerywa.
var fuel_supply: float = 1.0
## Wyciek oleju [l/s] (uszkodzenia, M4).
var oil_leak_l_s: float = 0.0
## Koło zamachowe rozrusznika inercyjnego 0..1 (obroty silnika rozrusznika
## z instalacji elektrycznej). Ujemne = bez instalacji: rozrusznik kręci,
## dopóki wciśnięty `starter` (model uproszczony z M2).
var starter_flywheel: float = -1.0
## Pompa chorągiewkowania ma prąd i pracuje (instalacja elektryczna).
var feather_pump_ok: bool = true
## Rozrusznik sprzęgnięty z wałem (z instalacją: przełącznik mesh albo sekwencja).
var starter_mesh: bool = false
## Ciśnienie oleju w magistrali silnika [kPa nadciśnienia] z instalacji
## olejowej; ujemne = bez instalacji (model uproszczony: rezerwa i obroty).
var oil_pressure_kpa: float = -1.0
## Regulator turbo B-17F jest olejowy: szybkość jego siłownika (1 = ciepły
## olej, mniej = ociężały na zimnym oleju) i czy ma ciśnienie oleju.
var turbo_reg_response: float = 1.0
var turbo_reg_pressure_ok: bool = true
## Klapki chłodnicy międzystopniowej (intercooler) 0 = zamknięte, 1 = otwarte.
var intercooler_shutter: float = 1.0
## Faktyczne położenie osłon silnika 0..1 z siłowników hydraulicznych
## (S5); ujemne = jak dźwignia (bez instalacji).
var cowl_position: float = -1.0
## Klapka chłodnicy oleju 0..1 (termostat albo ręcznie); ujemne = automat.
var oil_cooler_shutter: float = -1.0

# --- wyjścia ostatniego kroku ---
var map_inhg: float = 0.0
var bhp: float = 0.0
var turbo_rpm: float = 0.0
## Zawór upustowy turbiny: 0 = otwarty (spaliny omijają turbinę), 1 = zamknięty.
var wastegate: float = 0.0
## Temperatura powietrza za sprężarką i chłodnicą międzystopniową, przed gaźnikiem [°C].
var carb_air_c: float = 15.0
var fuel_flow_kg_h: float = 0.0
var thrust_n: float = 0.0
var prop_torque_nm: float = 0.0
## Prędkość strumienia zaśmigłowego za tarczą (przyrost względem lotu) [m/s].
var slipstream_ms: float = 0.0
## Moment pędu śmigła wzdłuż osi obrotu [kg m^2/s] (efekt żyroskopowy).
var angular_momentum: float = 0.0
## Punkt przyłożenia ciągu przesunięty przez P-factor (układ samolotu).
var thrust_point: Vector3 = Vector3.ZERO

var _inertia: float
var _k_power: float
var _enrich_loss: float


func _init(p_install: EngineInstallData) -> void:
	install = p_install
	engine = p_install.engine
	prop = p_install.propeller
	_inertia = engine.engine_inertia_kgm2 + prop.inertia_kgm2 * prop.gear_ratio * prop.gear_ratio
	_k_power = engine.power_constant()
	_enrich_loss = engine.enrichment_loss_per_inhg()
	oil_l = engine.oil_capacity_l
	blade_angle_deg = prop.blade_angle_min_deg
	thrust_point = p_install.position


## Ustawia silnik pracujący w stanie ustalonym (start symulacji w powietrzu).
func set_running(p_rpm: float, temperature_c: float = 180.0) -> void:
	running = true
	rpm = p_rpm
	cht_c = temperature_c
	oil_temp_c = 0.4 * temperature_c


func set_stopped(ambient_c: float) -> void:
	running = false
	rpm = 0.0
	cht_c = ambient_c
	oil_temp_c = ambient_c
	blade_angle_deg = prop.blade_angle_min_deg


func inject_failure(kind: Failure) -> void:
	failures[kind] = true
	if kind == Failure.ENGINE:
		running = false
		engine_health = 0.0
	elif kind == Failure.TURBO:
		turbo_health = 0.0


func has_failure(kind: Failure) -> bool:
	return failures.has(kind)


## Obroty regulatora z dźwigni.
func governor_rpm(c: EngineControls) -> float:
	return lerpf(prop.governor_rpm_min, prop.governor_rpm_max, c.prop_lever)


## MAP docelowe regulatora turbo przy pełnej przepustnicy dla pokrętła.
func boost_target_map(boost: float) -> float:
	var no_turbo: float = 29.92 * (1.0 + engine.supercharger_gain)
	return no_turbo + (engine.takeoff_map_inhg - no_turbo) * boost / engine.boost_takeoff_setting


## Krok. v_air_hub: prędkość piasty względem powietrza w układzie samolotu.
func step(dt: float, c: EngineControls, rho: float, p_amb_pa: float, t_amb_c: float, v_air_hub: Vector3) -> void:
	c.clamp_all()
	var axis: Vector3 = install.direction.normalized()
	# Prędkość napływu wzdłuż osi śmigła (lot do przodu = dodatnia).
	var v_axial: float = maxf(v_air_hub.dot(axis), 0.0)
	var p_amb_inhg: float = p_amb_pa / Units.INHG_TO_PA
	var sigma: float = rho / ISA.RHO0
	_step_turbo(dt, c, p_amb_inhg, t_amb_c)
	_step_combustion(c, p_amb_inhg)
	var q_engine: float = 0.0
	var omega: float = rpm * RPM_TO_RAD
	if running:
		q_engine = bhp * Units.HP_TO_W / maxf(omega, 1.0)
	else:
		# Silnik nie pracuje: tarcie i sprężanie hamują wał.
		var friction_hp: float = engine.friction_bhp * pow(rpm / engine.takeoff_rpm, 2.0) * 1.3
		q_engine = -(friction_hp * Units.HP_TO_W / maxf(omega, 20.0) + 60.0 * clampf(rpm / 50.0, 0.0, 1.0))
	if rpm < engine.starter_max_rpm and engine_health > 0.0:
		if starter_flywheel < 0.0:
			if c.starter:
				q_engine += engine.starter_torque_nm * (1.0 - rpm / engine.starter_max_rpm)
		elif c.mesh or starter_mesh:
			q_engine += engine.starter_torque_nm * clampf(starter_flywheel, 0.0, 1.0) * (1.0 - rpm / engine.starter_max_rpm)
	_step_propeller_aero(rho, v_axial)
	var q_load: float = prop_torque_nm * prop.gear_ratio
	omega = maxf(omega + (q_engine - q_load) / _inertia * dt, 0.0)
	rpm = omega / RPM_TO_RAD
	_step_governor(dt, c)
	_step_thermal(dt, c, sigma, t_amb_c, v_axial)
	_step_damage(dt)
	_step_ignition(c)
	var omega_prop: float = rpm * RPM_TO_RAD * prop.gear_ratio
	angular_momentum = prop.inertia_kgm2 * omega_prop * prop.rotation
	# Strumień zaśmigłowy: teoria strumieniowa, przyrost prędkości w śladzie.
	var area: float = prop.disc_area()
	if thrust_n > 0.0:
		slipstream_ms = sqrt(v_axial * v_axial + 2.0 * thrust_n / (rho * area)) - v_axial
	else:
		slipstream_ms = 0.0
	# P-factor: łopata schodząca ma większy kąt natarcia.
	var r: float = 0.5 * prop.diameter_m
	var a_up: float = atan2(-v_air_hub.y, maxf(v_axial, 1.0))
	var a_side: float = atan2(v_air_hub.x, maxf(v_axial, 1.0))
	thrust_point = install.position + Vector3(prop.rotation * prop.p_factor * r * a_up, prop.rotation * prop.p_factor * r * a_side, 0.0)


func _step_turbo(dt: float, c: EngineControls, p_amb_inhg: float, t_amb_c: float) -> void:
	var sc: float = 1.0 + engine.supercharger_gain * pow(rpm / engine.takeoff_rpm, 2.0)
	var pr_max: float = 1.0
	var desired: float = 1.0
	if turbo_health > 0.0 and running:
		desired = maxf(boost_target_map(c.boost) / (sc * p_amb_inhg), 1.0)
		# Turbina napędzana spalinami: przy małej mocy nie da pełnego sprężu.
		# Przepływ spalin ~ MAP * RPM (względem mocy nominalnej). Poniżej
		# ~10% przepływu (bieg jałowy) turbina nie daje sprężu.
		var exhaust: float = clampf(map_inhg * rpm / (engine.rated_map_inhg * engine.rated_rpm), 0.0, 1.3)
		var limit: float = engine.turbo_pressure_ratio_at_max * engine.turbo_physical_limit
		pr_max = 1.0 + (limit - 1.0) * maxf(exhaust - 0.1, 0.0) / 0.9
	# Regulator (B-17F: olejowy) ustawia zawór upustowy tak, żeby spręż był
	# równy zadanemu z dźwigni. Siłownik ma bezwładność: na zimnym oleju
	# (turbo_reg_response < 1) nie nadąża, więc gwałtowne otwarcie
	# przepustnicy (więcej spalin) daje chwilowe przekroczenie doładowania.
	var wg_ideal: float = 1.0
	if pr_max > 1.0:
		wg_ideal = clampf((desired - 1.0) / (pr_max - 1.0), 0.0, 1.0)
	if has_failure(Failure.TURBO_RUNAWAY):
		wastegate = 1.0
	elif not turbo_reg_pressure_ok:
		# Bez ciśnienia oleju sprężyna otwiera zawór upustowy: brak doładowania.
		wastegate = move_toward(wastegate, 0.0, dt / 3.0)
	else:
		var tau_reg: float = REGULATOR_TAU_S / maxf(turbo_reg_response, 0.02)
		wastegate += (wg_ideal - wastegate) * clampf(dt / tau_reg, 0.0, 1.0)
	var target_pr: float = 1.0 + (pr_max - 1.0) * wastegate
	if not running or turbo_health <= 0.0:
		target_pr = 1.0
	turbo_pressure_ratio += (target_pr - turbo_pressure_ratio) * clampf(dt / engine.turbo_time_constant_s, 0.0, 1.0)
	turbo_rpm = engine.turbo_max_rpm * sqrt(maxf(turbo_pressure_ratio - 1.0, 0.0) / (engine.turbo_pressure_ratio_at_max - 1.0))
	# Temperatura za sprężarką (adiabatycznie, sprawność ok. 70%) i po
	# chłodnicy międzystopniowej; klapki zamknięte = cieplej (ochrona przed
	# oblodzeniem gaźnika), otwarte = chłodniej (mniej detonacji).
	var t_k: float = t_amb_c + 273.15
	var t_out: float = t_amb_c + t_k * (pow(turbo_pressure_ratio, 0.2857) - 1.0) / 0.7
	var eff: float = 0.55 + 0.25 * clampf(intercooler_shutter, 0.0, 1.0)
	carb_air_c = t_out - eff * (t_out - t_amb_c)


func _step_combustion(c: EngineControls, p_amb_inhg: float) -> void:
	var sc: float = 1.0 + engine.supercharger_gain * pow(rpm / engine.takeoff_rpm, 2.0)
	var flow: float = engine.throttle_min_flow + (1.0 - engine.throttle_min_flow) * pow(c.throttle, 1.5)
	if running:
		map_inhg = p_amb_inhg * turbo_pressure_ratio * sc * flow
	else:
		map_inhg = p_amb_inhg
	if not running:
		bhp = 0.0
		fuel_flow_kg_h = 0.0
		return
	var enrich: float = 1.0 - _enrich_loss * maxf(map_inhg - engine.enrichment_map_inhg, 0.0)
	var mix: float = 1.0 if c.mixture == EngineControls.Mixture.AUTO_RICH else 0.98
	# Uszkodzony silnik (detonacja, przegrzanie) traci moc poniżej 70% sprawności.
	var health: float = minf(1.0, 0.4 + 0.6 * engine_health / 0.7)
	var friction: float = engine.friction_bhp * pow(rpm / engine.takeoff_rpm, 2.0)
	# Gęstość ładunku: MAP już uwzględnia ciśnienie; temperatura ładunku: HIST-TODO.
	# Niedobór paliwa: zubożona mieszanka, moc spada szybciej niż dopływ.
	var starve: float = clampf(fuel_supply, 0.0, 1.0)
	starve = starve * starve * (3.0 - 2.0 * starve)
	bhp = maxf(_k_power * (map_inhg - engine.pumping_map_inhg) * rpm * enrich * mix * health * starve - friction, -friction)
	# Paliwo idzie na moc wskazaną (wał + tarcie); powyżej MAP wzbogacenia
	# gaźnik dolewa paliwa do chłodzenia.
	var isfc: float = engine.isfc_rich if c.mixture == EngineControls.Mixture.AUTO_RICH else engine.isfc_lean
	var rich_extra: float = engine.enrichment_fuel_extra * clampf((map_inhg - engine.enrichment_map_inhg)
			/ maxf(engine.takeoff_map_inhg - engine.enrichment_map_inhg, 1.0), 0.0, 1.0)
	fuel_flow_kg_h = maxf((bhp + friction) * isfc * (1.0 + rich_extra) * Units.LB_TO_KG * starve, engine.idle_fuel_kg_h)


func _step_propeller_aero(rho: float, v_axial: float) -> void:
	var n: float = rpm / 60.0 * prop.gear_ratio
	var d: float = prop.diameter_m
	if n < MIN_PROP_RPS:
		# Śmigło stoi: opór łopat i moment od wiatru (rozkręcanie przez wiatr).
		var pitch: float = deg_to_rad(blade_angle_deg)
		var q: float = 0.5 * rho * v_axial * v_axial
		var blade_area: float = prop.blade_area_m2 * prop.blade_count
		thrust_n = -q * blade_area * (0.03 + 1.1 * pow(cos(pitch), 2.0))
		prop_torque_nm = -q * blade_area * 0.75 * 0.5 * d * 0.6 * sin(2.0 * pitch) * 0.5
		return
	var j: float = v_axial / (n * d)
	var ct: float = Table2D.lookup(prop.blade_angles_deg, prop.j_values, prop.ct_table, blade_angle_deg, j)
	var cp: float = Table2D.lookup(prop.blade_angles_deg, prop.j_values, prop.cp_table, blade_angle_deg, j)
	thrust_n = ct * rho * n * n * pow(d, 4.0)
	var power: float = cp * rho * n * n * n * pow(d, 5.0)
	prop_torque_nm = power / (TAU * n)


func _step_governor(dt: float, c: EngineControls) -> void:
	var has_oil: bool = oil_l > 0.0 and not has_failure(Failure.GOVERNOR)
	if c.feather:
		# Pompa chorągiewkowania (elektryczna) bierze olej z rezerwy w zbiorniku.
		if oil_l > 0.0 and feather_pump_ok:
			blade_angle_deg = move_toward(blade_angle_deg, prop.feather_angle_deg, prop.feather_rate_deg_s * dt)
		return
	if blade_angle_deg > prop.blade_angle_max_deg:
		# Odchorągiewkowanie pompą do zakresu regulatora.
		if oil_l > 0.0 and feather_pump_ok:
			blade_angle_deg = move_toward(blade_angle_deg, prop.blade_angle_max_deg, prop.feather_rate_deg_s * dt)
		return
	if not has_oil or _oil_pressure_lost():
		# Bez ciśnienia oleju moment odśrodkowy łopat zmniejsza skok.
		blade_angle_deg = move_toward(blade_angle_deg, prop.blade_angle_min_deg, 2.0 * dt)
		return
	var err: float = rpm - governor_rpm(c)
	var rate: float = clampf(err * 0.05, -1.0, 1.0) * prop.governor_rate_deg_s
	blade_angle_deg = clampf(blade_angle_deg + rate * dt, prop.blade_angle_min_deg, prop.blade_angle_max_deg)


## Olej poniżej rezerwy chorągiewkowania nie dochodzi do silnika ani regulatora.
func _oil_pressure_lost() -> bool:
	if oil_pressure_kpa >= 0.0:
		return oil_pressure_kpa < OIL_PRESSURE_MIN_KPA or rpm < 300.0
	return oil_l <= engine.feather_oil_reserve_l or rpm < 300.0


func _step_thermal(dt: float, c: EngineControls, sigma: float, t_amb_c: float, v_axial: float) -> void:
	var mixheat: float = 0.85 if c.mixture == EngineControls.Mixture.AUTO_RICH else 1.0
	var v_eff: float = v_axial + 0.5 * slipstream_ms + 5.0
	var cooling: float = engine.cool_base + engine.cool_flow * sigma * v_eff * (0.55 + 0.45 * (cowl_position if cowl_position >= 0.0 else c.cowl_flaps))
	var target: float = t_amb_c + engine.heat_coeff * maxf(bhp, 0.0) * mixheat / cooling
	if c.mixture == EngineControls.Mixture.AUTO_LEAN and map_inhg > 35.0:
		target += 4.0 * (map_inhg - 35.0)  # detonacja przy ubogiej mieszance i dużej mocy
	if carb_air_c > 38.0 and map_inhg > 40.0:
		target += 2.0 * (carb_air_c - 38.0) * (map_inhg - 40.0) / 6.0  # gorący ładunek: detonacja
	cht_c += (target - cht_c) * clampf(dt / engine.cht_time_constant_s, 0.0, 1.0)
	# Chłodnica oleju: klapka ręczna albo termostat (domyka się poniżej ok. 70 °C).
	var shutter: float = oil_cooler_shutter
	if shutter < 0.0:
		shutter = clampf((oil_temp_c - 60.0) / 20.0, 0.1, 1.0)
	var oil_target: float = t_amb_c + (0.6 - 0.25 * shutter) * (cht_c - t_amb_c)
	oil_temp_c += (oil_target - oil_temp_c) * clampf(dt / engine.oil_time_constant_s, 0.0, 1.0)
	oil_l = maxf(oil_l - oil_leak_l_s * dt, 0.0)


func _step_damage(dt: float) -> void:
	if running:
		if cht_c > engine.cht_max_c:
			engine_health -= (cht_c - engine.cht_max_c) / 40.0 * dt / 60.0
		if oil_temp_c > engine.oil_max_c + 15.0:
			engine_health -= dt / 300.0
		if _oil_pressure_lost() and rpm > 300.0:
			engine_health -= dt / 60.0  # zatarcie bez oleju w ok. minutę
	if rpm > engine.overspeed_rpm:
		engine_health -= (rpm / engine.overspeed_rpm - 1.0) * 10.0 * dt / 60.0
	if rpm > engine.overspeed_rpm * 1.25:
		failures[Failure.ENGINE] = true  # urwane śmigło/rozerwany silnik: HIST-TODO
	if turbo_rpm > engine.turbo_max_rpm and turbo_health > 0.0:
		turbo_health -= (turbo_rpm / engine.turbo_max_rpm - 1.0) * 20.0 * dt / 60.0
		if turbo_health <= 0.0:
			turbo_health = 0.0
			failures[Failure.TURBO] = true
			# Rozerwanie turbiny przy dużym nadmiarze obrotów: pożar turbo.
			if turbo_rpm > engine.turbo_max_rpm * 1.08:
				turbo_fire = true
	if engine_health <= 0.0:
		engine_health = 0.0
		failures[Failure.ENGINE] = true


func _step_ignition(c: EngineControls) -> void:
	var can_fire: bool = c.ignition and c.mixture != EngineControls.Mixture.CUTOFF and fuel_available \
		and not has_failure(Failure.ENGINE)
	if running:
		if not can_fire or rpm < engine.stall_rpm:
			running = false
	elif can_fire and rpm > 0.5 * engine.starter_max_rpm and c.throttle < 0.4:
		running = true
