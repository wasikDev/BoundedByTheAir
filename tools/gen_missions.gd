## Generuje misje do data/missions/ (MissionData .tres):
##   godot --headless --path . -s res://tools/gen_missions.gd
## Mapa fikcyjna, płaska, w milach (wschód, północ) od środka świata; baza
## na pasie sceny testowej (x 1000 m). Wiatr zachodni rosnący z wysokością
## (typowy nad Europą): tam z wiatrem, z powrotem pod wiatr.
extends SceneTree

const K := WaypointData.Kind
const F := MapFeatureData.Kind


func _initialize() -> void:
	var m: MissionData = MissionData.new()
	m.title = "Misja 1: zakłady łożysk w Kessen"
	m.briefing = "\n".join(PackedStringArray([
		"Cel: zakłady łożysk tocznych w Kessen. Bombardowanie z 25 000 ft, kurs bombowy od IP.",
		"Zbiórka nad radiolatarnią BUNCHER 7 do 12 000 ft, potem wznoszenie w szyku.",
		"Flak: pas wybrzeża, zagłębie Halbach (silny), Kessen, Dornau. Myśliwce z Erlen i Vossberg.",
		"Prognoza: wiatr zachodni, na 25 000 ft ok. 70 mph. Powrót pod wiatr.",
		"Minimum paliwa po wylądowaniu: 150 gal.",
	]))
	var base: Vector2 = NavMath.world_to_map(1000.0, -900.0)
	m.waypoints = [
		WaypointData.make(&"base", K.BASE, "Baza (stacja 121)", base, 0.0, true),
		WaypointData.make(&"assembly", K.ASSEMBLY, "Zbiórka BUNCHER 7", Vector2(14.0, -18.0), 12000.0, true, 45.0),
		WaypointData.make(&"coast_out", K.ROUTE, "Wyjście nad morze", Vector2(96.0, 28.0), 21000.0, false),
		WaypointData.make(&"landfall", K.ROUTE, "Wejście nad ląd", Vector2(172.0, 62.0), 25000.0, false),
		WaypointData.make(&"turn_n", K.ROUTE, "Zwrot północny", Vector2(290.0, 88.0), 25000.0, false),
		WaypointData.make(&"ip", K.IP, "IP", Vector2(372.0, 62.0), 25000.0, true),
		WaypointData.make(&"target", K.TARGET, "Cel: Kessen", Vector2(400.0, 35.0), 25000.0, true),
		WaypointData.make(&"rally", K.RALLY, "Punkt zborny", Vector2(416.0, 4.0), 25000.0, true),
		WaypointData.make(&"turn_s", K.ROUTE, "Zwrot południowy", Vector2(330.0, -18.0), 24000.0, false),
		WaypointData.make(&"coast_back", K.ROUTE, "Wybrzeże wroga", Vector2(178.0, -64.0), 20000.0, false),
		WaypointData.make(&"home_coast", K.ROUTE, "Własne wybrzeże", Vector2(95.0, -30.0), 12000.0, false),
		WaypointData.make(&"home", K.HOME, "Baza", base, 0.0, true),
	]
	m.features = [
		MapFeatureData.make(F.FLAK, "Flak wybrzeża", Vector2(176.0, 30.0), 13.0, 0.5),
		MapFeatureData.make(F.FLAK, "Flak wybrzeża", Vector2(172.0, -30.0), 14.0, 0.5),
		MapFeatureData.make(F.FLAK, "Zagłębie Halbach", Vector2(282.0, 22.0), 36.0, 1.0),
		MapFeatureData.make(F.FLAK, "Dornau", Vector2(332.0, -58.0), 18.0, 0.7),
		MapFeatureData.make(F.FLAK, "Kessen", Vector2(400.0, 35.0), 14.0, 1.0),
		MapFeatureData.make(F.FLAK, "Lindorf", Vector2(345.0, 104.0), 12.0, 0.6),
		MapFeatureData.make(F.FIGHTERS, "Erlen (myśliwce)", Vector2(238.0, 72.0), 0.0, 1.0),
		MapFeatureData.make(F.FIGHTERS, "Vossberg (myśliwce)", Vector2(262.0, -40.0), 0.0, 1.0),
		MapFeatureData.make(F.TOWN, "Kessen", Vector2(400.0, 35.0), 0.0, 1.5),
		MapFeatureData.make(F.TOWN, "Halbach", Vector2(282.0, 22.0), 0.0, 1.5),
		MapFeatureData.make(F.TOWN, "Dornau", Vector2(332.0, -58.0), 0.0, 1.0),
		MapFeatureData.make(F.TOWN, "Lindorf", Vector2(345.0, 104.0), 0.0, 1.0),
		MapFeatureData.make(F.TOWN, "Marsk", Vector2(205.0, 10.0), 0.0, 0.7),
		MapFeatureData.make(F.TOWN, "Hollen", Vector2(440.0, -70.0), 0.0, 0.8),
		MapFeatureData.make(F.TOWN, "Ashby", Vector2(40.0, 30.0), 0.0, 0.8),
		MapFeatureData.make(F.TOWN, "Wenmouth", Vector2(78.0, -60.0), 0.0, 0.7),
		MapFeatureData.make(F.BEACON, "BUNCHER 7", Vector2(14.0, -18.0), 0.0, 1.0),
		MapFeatureData.make(F.BEACON, "SPLASHER 4", Vector2(88.0, -8.0), 0.0, 1.0),
		MapFeatureData.make(F.AIRFIELD, "Stacja 121", base, 0.0, 1.0),
	]
	m.wind_alt_ft = PackedFloat32Array([0.0, 10000.0, 20000.0, 25000.0, 30000.0])
	m.wind_from_deg = PackedFloat32Array([240.0, 255.0, 265.0, 270.0, 275.0])
	m.wind_mph = PackedFloat32Array([15.0, 35.0, 55.0, 70.0, 80.0])
	# Wiatr prawdziwy: na wysokości silniejszy i bardziej z północnego zachodu
	# niż w prognozie. Na paliwo w obie strony wpływa mało (tam i z powrotem
	# się znosi), ale znos jest dużo większy: bez pomiaru dryfomierzem
	# samolot zjeżdża z trasy (etap N3).
	m.true_wind_from_deg = PackedFloat32Array([240.0, 265.0, 295.0, 305.0, 310.0])
	m.true_wind_mph = PackedFloat32Array([25.0, 50.0, 80.0, 100.0, 110.0])
	m.cruise_ias_mph = 155.0
	m.reserve_gal = 150.0
	m.takeoff_h = 7.5
	m.target_time_min = 155.0
	m.fuel_chart = FuelChart.new()
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://data/missions"))
	var err: int = ResourceSaver.save(m, "res://data/missions/m01_kessen.tres")
	print("m01_kessen.tres: ", error_string(err))
	var plan: FlightPlan = FlightPlan.new(m)
	plan.set_fuel_on_board(1700.0)
	for l: FlightPlan.Leg in plan.legs:
		print("%-22s -> %-22s TC %03.0f  %5.0f mi  %5.0f ft TAS %3.0f W %03.0f/%2.0f WCA %+3.0f TH %03.0f GS %3.0f  %s  %4.0f gal  zostaje %4.0f  flak %.0f %s" % [
			plan.label(l.from), plan.label(l.to), l.course, l.distance_mi, l.alt_ft, l.tas_mph, l.wind_from, l.wind_mph, l.wca, l.heading, l.gs_mph,
			NavMath.hm(l.minutes), l.fuel_gal, l.fuel_left_gal, l.flak_mi, ", ".join(l.notes)])
	for a: float in m.wind_alt_ft:
		var tw: Vector2 = m.true_wind_at(a)
		plan.add_measured_wind(a, tw.x, tw.y)
	print("z prawdziwym wiatrem: ", NavMath.hm(plan.total_min), " ląduje z ", plan.landing_fuel_gal, " ", plan.verdict_text())
	plan.measured_winds.clear()
	plan.recompute()
	print("razem ", NavMath.hm(plan.total_min), " ", plan.total_fuel_gal, " gal, ląduje z ", plan.landing_fuel_gal, " flak ", plan.flak_mi, " ", plan.verdict_text())
	quit()
