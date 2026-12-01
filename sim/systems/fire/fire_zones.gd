## Ogień w strefach samolotu (docs/SYSTEMS.md §10, S7). Strefy to pola
## `zone` elementów instalacji (gondole, skrzydła, komora bombowa, kabiny).
##
## Na strefę: palny materiał (wycieki płynów z sieci w tej strefie, opary
## zbiorników, wyposażenie kabin), źródła zapłonu (gorące części silnika,
## łuk ze zwarcia, pocisk zapalający, ogień w sąsiedniej strefie), tlen
## z przestrzelonej instalacji, przepływ powietrza (prędkość lotu: rozwiewa
## mgiełkę, zdmuchuje słaby płomień), gaśnice CO2.
## Ogień grzeje strefę: przepala kable (OPEN) i przewody (nowe wycieki, które
## karmią ogień), a zbiornik z dużą ilością par nad paliwem wybucha.
## Deterministyczne (bez losowania): host i klienci liczą to samo.
class_name FireZones
extends RefCounted

## Krok strefy [Hz] (ogień jest wolny, liczenie tanie).
const RATE_HZ: float = 10.0
## Udział płynu w palnej mgiełce (paliwo pali się najłatwiej).
const FLAMMABILITY: Dictionary = {&"fuel": 1.0, &"alcohol": 0.8, &"hydraulic": 0.6, &"oil": 0.35}
## Mgiełka potrzebna do zapłonu [L] i zużycie przez pełny ogień [L/s].
const IGNITE_MIN_L: float = 0.05
const BURN_L_S: float = 0.08
## Ile „energii zapłonu” trzeba zebrać (źródło 1,0 przez tyle sekund).
const IGNITION_S: float = 1.5
## Rozwiewanie mgiełki: stała czasowa przy 60 m/s na zewnątrz [s]; w kabinie.
const DISPERSE_OUT_S: float = 3.0
const DISPERSE_IN_S: float = 30.0
## Narastanie i wygasanie ognia [1/s].
const GROW_PER_S: float = 0.15
const DECAY_PER_S: float = 0.25
## Prędkość [m/s TAS], od której pęd powietrza zdmuchuje słaby ogień na zewnątrz.
const BLOWOUT_MS: float = 105.0
## Dawka ciepła (intensywność × s), po której ogień przepala kolejny element.
const BURN_THROUGH_DOSE: float = 25.0
## Zbiornik wybucha od zapłonu, gdy pary zajmują ponad tyle objętości.
const VAPOR_EXPLODE_ULLAGE: float = 0.5
## Gaśnica: spadek intensywności na kg CO2 i czas bez ponownego zapłonu [s].
const CO2_KNOCKDOWN_PER_KG: float = 0.6
const CO2_INERT_S: float = 20.0
## Strumień CO2 dusi płomień: przez tyle sekund po porcji ogień nie rośnie,
## tylko przygasa (połowa zwykłego wygasania) — gaśnica ręczna wygrywa
## z płonącą strefą, dopóki strumień trwa; przerwany za wcześnie ogień wraca.
const CO2_SMOTHER_S: float = 0.5
## Stałe butle CO2 silników (HIST-TODO: czy B-17F miał tę instalację).
const ENGINE_CO2_BOTTLES: int = 2
const ENGINE_CO2_KG: float = 2.0
const _CO2_KEYS: Array[StringName] = [&"fire/co2_1", &"fire/co2_2", &"fire/co2_3", &"fire/co2_4"]
const _NACELLES: Array[StringName] = [&"nacelle_1", &"nacelle_2", &"nacelle_3", &"nacelle_4"]
## Lampki pożaru gondoli (czujnik termiczny, panel mechanika): "fire_warn/<n>".
const _WARN_KEYS: Array[StringName] = [&"fire_warn/1", &"fire_warn/2", &"fire_warn/3", &"fire_warn/4"]
## Próg intensywności, od którego czujnik w gondoli zapala lampkę.
const WARN_INTENSITY: float = 0.05

class Zone:
	var id: StringName = &""
	var position: Vector3 = Vector3.ZERO
	var interior: bool = false
	## Palna mgiełka / kałuża [L równoważnika paliwa].
	var fuel_l: float = 0.0
	## Wyposażenie kabiny (obicia, smar, amunicja) [L równoważnika], pali się raz.
	var furnishings_l: float = 0.0
	var ignition: float = 0.0
	var intensity: float = 0.0
	var oxygen_l_s: float = 0.0
	var heat_dose: float = 0.0
	var inert_s: float = 0.0
	var smother_s: float = 0.0
	var reported: float = 0.0
	var neighbors: Array[int] = []
	## Elementy w strefie do przepalenia (kolejno) i zbiorniki.
	var burnable: Array[SystemElement] = []
	var burnable_nets: Array[FluidNetwork] = []
	var tanks: Array[FluidNode] = []
	var leak_nodes: Array[FluidNode] = []
	var leak_fluids: PackedStringArray = PackedStringArray()
	var dc_elements: Array[SystemElement] = []
	var arcing: Dictionary = {}

var zones: Array[Zone] = []
var _index: Dictionary = {}
var systems: AircraftSystems
## Wejścia z modelu lotu: prędkość względem powietrza [m/s] i gorące strefy
## (np. "nacelle_2" -> 1,0 przy pracującym silniku).
var airspeed_ms: float = 0.0
var zone_heat: Dictionary = {}
var engine_co2_left: int = ENGINE_CO2_BOTTLES
## Wyłącznik modelu ognia (testy innych instalacji, tryb bez ognia).
var enabled: bool = true
var _co2_latch: Dictionary = {}
var _accum: float = 0.0


func _init(p_systems: AircraftSystems) -> void:
	systems = p_systems
	for net: FluidNetwork in systems.fluids:
		var fname: StringName = net.fluid_name()
		for nd: FluidNode in net.nodes:
			var z: Zone = _zone(nd.zone, nd.position)
			if z == null:
				continue
			z.leak_nodes.append(nd)
			z.leak_fluids.append(String(fname))
			if fname == &"fuel" and nd.d.kind == FluidNodeData.Kind.TANK:
				z.tanks.append(nd)
			elif nd.d.kind != FluidNodeData.Kind.TANK and fname != &"":
				z.burnable.append(nd)
				z.burnable_nets.append(net)
	for net: DcNetwork in systems.dc:
		for arr: Array in [net.buses, net.links, net.loads, net.sources]:
			for el: SystemElement in arr:
				var z: Zone = _zone(el.zone, el.position)
				if z == null:
					continue
				z.dc_elements.append(el)
				if not (el is DcBus):
					z.burnable.append(el)
					z.burnable_nets.append(null)
	for z: Zone in zones:
		z.interior = _is_interior(z.id)
		z.furnishings_l = 1.5 if z.interior else 0.0
	# Sąsiedztwo: strefy, których środki leżą bliżej niż 4,5 m.
	for i: int in zones.size():
		for j: int in zones.size():
			if i != j and zones[i].position.distance_to(zones[j].position) < 4.5:
				zones[i].neighbors.append(j)


static func _is_interior(id: StringName) -> bool:
	return String(id) in ["cockpit", "nose", "radio_room", "waist", "tail", "bomb_bay", "ball_turret", "top_turret"]


func _zone(id: StringName, pos: Vector3) -> Zone:
	if id == &"":
		return null
	if _index.has(id):
		var z0: Zone = zones[int(_index[id])]
		return z0
	var z: Zone = Zone.new()
	z.id = id
	z.position = pos
	_index[id] = zones.size()
	zones.append(z)
	return z


func zone(id: StringName) -> Zone:
	return zones[int(_index[id])] if _index.has(id) else null


func intensity(id: StringName) -> float:
	var z: Zone = zone(id)
	return z.intensity if z != null else 0.0


## Pocisk zapalający w strefie: natychmiastowe źródło zapłonu; zbiornik
## z dużą przestrzenią par nad paliwem wybucha.
func ignite(id: StringName, strength: float = 1.0) -> void:
	var z: Zone = zone(id)
	if z == null:
		return
	for t: FluidNode in z.tanks:
		var ullage: float = 1.0 - t.fill()
		if ullage > VAPOR_EXPLODE_ULLAGE and t.fluid_l > 1.0:
			_explode(z, t)
	z.ignition += strength * IGNITION_S
	if z.interior and z.intensity <= 0.0 and z.furnishings_l > 0.0:
		z.fuel_l += 0.2 * strength


## Gaśnica (ręczna w kabinie albo butla silnika) w strefie: `kg` CO2.
## Gaśnica ręczna podaje CO2 porcjami (kilka razy na sekundę); mgiełkę
## dusi proporcjonalnie do dawki (2 kg = jak butla silnika: zostaje 30%).
## `event` false: efekt rysuje sam wylot gaśnicy (PlayerEquipment).
func extinguish(id: StringName, kg: float, event: bool = true) -> void:
	var z: Zone = zone(id)
	if z == null or kg <= 0.0:
		return
	z.intensity = maxf(z.intensity - kg * CO2_KNOCKDOWN_PER_KG, 0.0)
	z.fuel_l *= pow(0.3, kg / ENGINE_CO2_KG)
	z.ignition = 0.0
	z.inert_s = CO2_INERT_S
	z.smother_s = CO2_SMOTHER_S
	if event:
		systems.events.append({"type": &"extinguisher", "zone": z.id, "position": z.position, "kg": kg})


func _explode(z: Zone, t: FluidNode) -> void:
	t.add_fault(SystemFault.make(SystemFault.Kind.LEAK, t.fault_value(SystemFault.Kind.LEAK, 0.0) + 3000.0, 0.2))
	z.intensity = 1.0
	z.fuel_l += 5.0
	systems.events.append({"type": &"tank_explosion", "element": t.id, "zone": z.id, "position": t.position,
		"vapor_l": t.d.volume_l - t.fluid_l})


func step(dt: float) -> void:
	if not enabled:
		return
	_accum += dt
	if _accum + 1e-9 < 1.0 / RATE_HZ:
		return
	var sdt: float = _accum
	_accum = 0.0
	_engine_co2()
	var flow: float = clampf(airspeed_ms / 60.0, 0.05, 4.0)
	for zi: int in zones.size():
		var z: Zone = zones[zi]
		# Mgiełka z wycieków w strefie; tlen z przestrzelonej instalacji.
		z.oxygen_l_s = 0.0
		for k: int in z.leak_nodes.size():
			var nd: FluidNode = z.leak_nodes[k]
			if nd.leak_l_s <= 0.0:
				continue
			var fl: StringName = StringName(z.leak_fluids[k])
			if fl == &"oxygen":
				z.oxygen_l_s += nd.leak_l_s
			else:
				z.fuel_l += nd.leak_l_s * float(FLAMMABILITY.get(fl, 0.0)) * sdt
		var tau: float = DISPERSE_IN_S if z.interior else DISPERSE_OUT_S / flow
		z.fuel_l -= z.fuel_l * clampf(sdt / tau, 0.0, 1.0)
		# Źródła zapłonu.
		var source: float = float(zone_heat.get(z.id, 0.0)) + _arcs(z)
		for nj: int in z.neighbors:
			source += 0.3 * zones[nj].intensity
		z.inert_s = maxf(z.inert_s - sdt, 0.0)
		var smothered: bool = z.smother_s > 0.0
		z.smother_s = maxf(z.smother_s - sdt, 0.0)
		if z.intensity <= 0.0:
			if z.inert_s > 0.0:
				z.ignition = 0.0
			elif z.fuel_l >= IGNITE_MIN_L or (z.interior and z.furnishings_l > 0.0 and z.ignition > 0.0):
				z.ignition += source * sdt
				if z.ignition >= IGNITION_S:
					z.intensity = 0.1
					z.ignition = 0.0
			else:
				z.ignition = maxf(z.ignition - sdt, 0.0) if source <= 0.0 else z.ignition
		else:
			_burn(z, sdt, smothered)
		if absf(z.intensity - z.reported) >= 0.1 or (z.intensity == 0.0) != (z.reported == 0.0):
			z.reported = z.intensity
			systems.events.append({"type": &"fire_zone_changed", "zone": z.id, "intensity": z.intensity,
				"position": z.position})
	for n: int in 4:
		systems.values[_WARN_KEYS[n]] = 1.0 if intensity(_NACELLES[n]) >= WARN_INTENSITY else 0.0
	systems.values[&"fire/co2_left"] = float(engine_co2_left)


func _burn(z: Zone, sdt: float, smothered: bool = false) -> void:
	var o2: float = clampf(z.oxygen_l_s / 5.0, 0.0, 1.0)
	var need: float = BURN_L_S * z.intensity * sdt
	var fed: bool = false
	if z.fuel_l > need:
		z.fuel_l -= need
		fed = true
	elif z.furnishings_l > 0.0:
		z.furnishings_l = maxf(z.furnishings_l - need * 0.5, 0.0)
		fed = true
	if smothered:
		z.intensity = maxf(z.intensity - 0.5 * DECAY_PER_S * sdt, 0.0)
	elif fed:
		z.intensity = minf(z.intensity + GROW_PER_S * (1.0 + 2.0 * o2) * sdt, 1.0)
	else:
		z.intensity = maxf(z.intensity - DECAY_PER_S * sdt, 0.0)
	# Pęd powietrza zdmuchuje słaby ogień na zewnątrz (nurkowanie).
	if not z.interior and airspeed_ms > BLOWOUT_MS and z.intensity < 0.7:
		z.intensity = maxf(z.intensity - (airspeed_ms - BLOWOUT_MS) / 30.0 * sdt, 0.0)
		z.fuel_l *= 0.7
	if z.intensity <= 0.0:
		return
	z.heat_dose += z.intensity * sdt
	# Przepalenia: kolejny element strefy co BURN_THROUGH_DOSE.
	while z.heat_dose >= BURN_THROUGH_DOSE:
		z.heat_dose -= BURN_THROUGH_DOSE
		_burn_through(z)


func _burn_through(z: Zone) -> void:
	# Najpierw zbiornik z oparami (wybuch), potem kable i przewody po kolei.
	for t: FluidNode in z.tanks:
		if not t.has_fault(SystemFault.Kind.LEAK):
			if 1.0 - t.fill() > VAPOR_EXPLODE_ULLAGE and t.fluid_l > 1.0:
				_explode(z, t)
			else:
				t.add_fault(SystemFault.make(SystemFault.Kind.LEAK, 150.0, 0.1))
				systems.events.append({"type": &"fire_burn_through", "element": t.id, "zone": z.id, "position": t.position})
			return
	for i: int in z.burnable.size():
		var el: SystemElement = z.burnable[i]
		var net: FluidNetwork = z.burnable_nets[i]
		if net != null:
			if el.has_fault(SystemFault.Kind.LEAK):
				continue
			el.add_fault(SystemFault.make(SystemFault.Kind.LEAK, 40.0, 0.5))
		else:
			if el.has_fault(SystemFault.Kind.OPEN):
				continue
			el.add_fault(SystemFault.make(SystemFault.Kind.OPEN))
		systems.events.append({"type": &"fire_burn_through", "element": el.id, "zone": z.id, "position": el.position})
		return


## Łuk elektryczny: zwarcie w elemencie pod napięciem (źródło zapłonu,
## zdarzenia `arc_started` / `arc_stopped` dla efektów).
func _arcs(z: Zone) -> float:
	var out: float = 0.0
	for el: SystemElement in z.dc_elements:
		if el.faults.is_empty():
			if z.arcing.has(el.id):
				z.arcing.erase(el.id)
				systems.events.append({"type": &"arc_stopped", "element": el.id, "zone": z.id, "position": el.position})
			continue
		var live: bool = false
		if el.has_fault(SystemFault.Kind.SHORT):
			if el is DcBus:
				live = (el as DcBus).voltage > 10.0
			elif el is DcLoad:
				live = (el as DcLoad).voltage > 10.0
			elif el is DcLink:
				live = absf((el as DcLink).current) > 1.0 or (el as DcLink).closed
		if live:
			out += 1.0
			if not z.arcing.has(el.id):
				z.arcing[el.id] = true
				systems.events.append({"type": &"arc_started", "element": el.id, "zone": z.id, "position": el.position})
		elif z.arcing.has(el.id):
			z.arcing.erase(el.id)
			systems.events.append({"type": &"arc_stopped", "element": el.id, "zone": z.id, "position": el.position})
	return out


## Stała instalacja CO2 silników: przycisk "fire/co2_<n>" wyzwala butlę
## w gondoli silnika n (zbocze narastające; butli jest ENGINE_CO2_BOTTLES).
func _engine_co2() -> void:
	for n: int in 4:
		var key: StringName = _CO2_KEYS[n]
		var on: bool = systems.controls.is_on(key, false)
		var was: bool = bool(_co2_latch.get(key, false))
		_co2_latch[key] = on
		if on and not was and engine_co2_left > 0:
			engine_co2_left -= 1
			extinguish(_NACELLES[n], ENGINE_CO2_KG)
