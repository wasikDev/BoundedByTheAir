## Dane jednego typu samolotu. Kod gry nie zna słowa "B-17":
## inny samolot to inny katalog w `data/aircraft/`.
##
## M0 zawiera tylko wielkości ogólne. Kolejne etapy dodają odnośniki do
## SurfaceData, EngineData, TankData itd. (patrz docs/ARCHITECTURE.md).
class_name AircraftData
extends SimData

@export var id: StringName = &""
@export var display_name: String = ""
@export_group("Masy [kg]")
@export var empty_mass_kg: float = 0.0
@export var max_takeoff_mass_kg: float = 0.0
@export_group("Geometria [m]")
@export var wingspan_m: float = 0.0
@export var length_m: float = 0.0
@export var wing_area_m2: float = 0.0
@export_group("Załoga")
@export var crew_stations: int = 0
@export_group("Model lotu")
## Masa pustego płatowca (empty_mass_kg) ma środek ciężkości i główne
## momenty bezwładności wokół niego [kg m^2]: X = pochylenie, Y = odchylenie,
## Z = przechylenie (osie Godota). Resztę dodaje MassModel (paliwo, ładunek,
## załoga).
@export var empty_cg: Vector3 = Vector3.ZERO
@export var empty_inertia_kgm2: Vector3 = Vector3.ZERO
@export var tanks: Array[TankData] = []
@export var payload: Array[PointMassData] = []
@export var gear: Array[GearData] = []
## Czas wysuwania/chowania podwozia i klap [s].
@export var gear_cycle_time_s: float = 20.0
@export var flap_cycle_time_s: float = 15.0
## Ile pełnego wychylenia steru daje trymer na końcu zakresu.
@export var trim_authority: float = 0.35
@export var surfaces: Array[SurfaceData] = []
@export var engines: Array[EngineInstallData] = []
@export var interior: InteriorData
@export var cockpit: CockpitData
## Instalacje pokładowe (docs/SYSTEMS.md). Puste = model uproszczony
## (wskaźniki liczone wprost w FlightInstruments).
@export var systems: SystemsData
## Płatowiec do uszkodzeń: poszycie, dźwigary, linki sterów, klapy
## (docs/AIRFRAME.md). Pusty = sterowanie sztywne, bez uszkodzeń.
@export var airframe: AirframeData
## Awionika: Pitot/statyka, żyroskopy, mechanizmy tarcz (docs/AIRFRAME.md).
@export var avionics: AvionicsData
@export_group("Grafika")
## Model zewnętrzny (glTF). Pusty = bryły zastępcze z danych FDM.
@export var exterior_model: PackedScene
## Ścieżki węzłów śmigieł w modelu, w kolejności `engines`. Śmigło
## obraca się wokół swojej lokalnej osi Z.
@export var propeller_nodes: PackedStringArray = []
## Punkty zaczepienia efektów (id -> pozycja w układzie samolotu), nadpisują
## domyślne z FxAnchors; puste węzły `FX_<id>` w modelu mają pierwszeństwo.
@export var fx_anchors: Dictionary[StringName, Vector3] = {}


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	var label: String = _label()
	if id == &"":
		errors.append("%s: brak 'id'" % label)
	if display_name.strip_edges().is_empty():
		errors.append("%s: brak 'display_name'" % label)
	_require_positive(errors, label, "empty_mass_kg", empty_mass_kg)
	_require_positive(errors, label, "max_takeoff_mass_kg", max_takeoff_mass_kg)
	_require_positive(errors, label, "wingspan_m", wingspan_m)
	_require_positive(errors, label, "length_m", length_m)
	_require_positive(errors, label, "wing_area_m2", wing_area_m2)
	if max_takeoff_mass_kg <= empty_mass_kg:
		errors.append("%s: max_takeoff_mass_kg musi być większa niż empty_mass_kg" % label)
	if crew_stations <= 0:
		errors.append("%s: crew_stations musi być > 0" % label)
	if has_flight_model():
		if empty_inertia_kgm2.x <= 0.0 or empty_inertia_kgm2.y <= 0.0 or empty_inertia_kgm2.z <= 0.0:
			errors.append("%s: empty_inertia_kgm2 musi mieć dodatnie składowe" % label)
		for t: TankData in tanks:
			if t == null:
				errors.append("%s: pusty wpis w tanks" % label)
				continue
			errors.append_array(t.validate())
			if t.feeds_engine >= engines.size() or t.transfer_to >= tanks.size():
				errors.append("%s/%s: feeds_engine/transfer_to poza zakresem" % [label, t.name])
		for g: GearData in gear:
			if g == null:
				errors.append("%s: pusty wpis w gear" % label)
				continue
			errors.append_array(g.validate())
		for pm: PointMassData in payload:
			if pm == null:
				errors.append("%s: pusty wpis w payload" % label)
				continue
			errors.append_array(pm.validate())
		for surface: SurfaceData in surfaces:
			if surface == null:
				errors.append("%s: pusty wpis w surfaces" % label)
				continue
			errors.append_array(surface.validate())
			if surface.airfoil != null:
				errors.append_array(surface.airfoil.validate())
		for e: EngineInstallData in engines:
			if e == null:
				errors.append("%s: pusty wpis w engines" % label)
				continue
			errors.append_array(e.validate())
	if interior != null:
		errors.append_array(interior.validate())
	if cockpit != null:
		errors.append_array(cockpit.validate())
	if systems != null:
		errors.append_array(systems.validate())
	if airframe != null:
		errors.append_array(airframe.validate())
	if avionics != null:
		errors.append_array(avionics.validate())
	if cockpit != null:
		var known: Dictionary = systems.control_ids() if systems != null else {}
		for b: String in cockpit.system_bindings():
			if not known.has(StringName(b)):
				errors.append("%s: kokpit: nieznane binding '%s'" % [label, b])
	if not propeller_nodes.is_empty() and propeller_nodes.size() != engines.size():
		errors.append("%s: propeller_nodes musi mieć tyle wpisów co engines" % label)
	return errors


## Czy dane zawierają kompletny model lotu (powierzchnie aerodynamiczne).
func has_flight_model() -> bool:
	return not surfaces.is_empty()


## Średnia cięciwa aerodynamiczna (przybliżenie: S / b).
func mean_chord_m() -> float:
	return wing_area_m2 / wingspan_m


func aspect_ratio() -> float:
	return wingspan_m * wingspan_m / wing_area_m2
