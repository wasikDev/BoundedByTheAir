## Dane myśliwca do modelu L1 (punkt masowy + obwiednia osiągów,
## docs/ARCHITECTURE.md „LOD symulacji”): masa, skrzydło, opór, moc
## w funkcji wysokości, ograniczenia przeciążenia i prędkości przechylania.
## Uzbrojenie: lista luf w układzie samolotu (-Z = do przodu, +Y = w górę).
class_name FighterData
extends RefCounted

var name: String = ""
## Typ (FighterModel.SPECS): &"bf109g6", &"fw190a6".
var type_id: StringName = &"bf109g6"
var mass_kg: float = 3000.0
var wing_area_m2: float = 16.0
var span_m: float = 10.0
## Opór zerowy i współczynnik Oswalda.
var cd0: float = 0.028
var oswald_e: float = 0.8
var cl_max: float = 1.4
## Nachylenie krzywej siły nośnej [1/rad] (kąt natarcia do wyglądu modelu).
var cl_alpha: float = 4.8
## Moc na wale [W] do wysokości krytycznej, sprawność śmigła.
var power_w: float = 1.0e6
var critical_alt_m: float = 6000.0
var prop_eta: float = 0.8
## Ciąg statyczny (ogranicza T = P/V przy małej prędkości) [N].
var static_thrust_n: float = 14000.0
var g_limit: float = 6.0
## Przeciążenie ujemne dopuszczalne (pchnięcie drążka) [g].
var g_limit_neg: float = 2.0
var roll_rate_deg_s: float = 110.0
## Prędkość graniczna w nurkowaniu (IAS) [m/s].
var vne_ias_ms: float = 210.0
## Uzbrojenie: [nazwa, pozycja wylotu (układ samolotu), typ amunicji, zapas].
var guns: Array = []
## Strefy trafień (układ lotu): [id, środek, półwymiary (Vector3) albo
## promień (float), wytrzymałość [J], pancerz (bool)]. FighterDamage.
var zones: Array = []
## Punkty efektów (układ lotu): engine, exhaust, oil, coolant, tank.
var fx_points: Dictionary = {}
## Silnik chłodzony cieczą (chłodnice, glikol) czy powietrzem (gwiazdowy).
var liquid_cooled: bool = true


func aspect_ratio() -> float:
	return span_m * span_m / wing_area_m2


## Moc dostępna na wysokości: stała do wysokości krytycznej sprężarki,
## wyżej spada z gęstością powietrza.
func power_at(alt_m: float) -> float:
	if alt_m <= critical_alt_m:
		return power_w
	return power_w * ISA.density(alt_m) / ISA.density(critical_alt_m)


## Messerschmitt Bf 109 G-6 (DB 605 A-1). Masa startowa ~3 150 kg,
## S = 16,05 m², rozpiętość 9,92 m. Moc ~1 310 KM (970 kW) na 5,8 km
## w trybie ciągłym bojowym, 1 475 KM startowa (HIST-TODO: krzywa mocy).
## Vmax ok. 630 km/h na 6,6 km; wznoszenie ~17 m/s; pułap 11,5 km.
## Uzbrojenie: MG 151/20 w osi śmigła (150 naboi), 2 × MG 131 nad
## silnikiem (2 × 300 naboi).
static func bf109g6() -> FighterData:
	var d: FighterData = FighterData.new()
	d.name = "Bf 109 G-6"
	d.mass_kg = 3150.0
	d.wing_area_m2 = 16.05
	d.span_m = 9.92
	d.cd0 = 0.0265
	d.oswald_e = 0.78
	d.cl_max = 1.45
	d.power_w = 1.03e6
	d.critical_alt_m = 6600.0
	d.prop_eta = 0.82
	d.static_thrust_n = 15000.0
	d.g_limit = 6.5
	d.roll_rate_deg_s = 100.0
	d.vne_ias_ms = 208.0
	# Wyloty w układzie modelu lotu (FighterModel.FLIGHT_FRAME): MG 151/20
	# w kołpaku śmigła, MG 131 pod osłonami nad silnikiem.
	d.guns = [
		["mg151", Vector3(0.0, 0.12, -3.6), &"mg151_20", 150],
		["mg131_l", Vector3(-0.16, 0.6, -2.0), &"mg131", 300],
		["mg131_r", Vector3(0.16, 0.6, -2.0), &"mg131", 300],
	]
	d.zones = [
		[&"engine", Vector3(0.0, 0.24, -1.47), Vector3(0.33, 0.4, 0.9), 9000.0, false],
		[&"oil_cooler", Vector3(0.0, -0.31, -1.67), 0.22, 600.0, false],
		[&"radiator_l", Vector3(-1.45, -0.19, 0.54), Vector3(0.32, 0.09, 0.32), 900.0, false],
		[&"radiator_r", Vector3(1.45, -0.19, 0.54), Vector3(0.32, 0.09, 0.32), 900.0, false],
		[&"armor", Vector3(0.0, 0.69, 1.52), Vector3(0.3, 0.33, 0.006), 999999.0, true],
		[&"pilot", Vector3(0.0, 0.6, 1.1), 0.32, 2500.0, false],
		[&"fuel_tank", Vector3(0.0, 0.1, 1.66), Vector3(0.36, 0.3, 0.36), 3500.0, false],
		[&"wing_l", Vector3(-2.7, 0.01, 0.6), Vector3(2.2, 0.12, 0.95), 45000.0, false],
		[&"wing_r", Vector3(2.7, 0.01, 0.6), Vector3(2.2, 0.12, 0.95), 45000.0, false],
		[&"fuselage", Vector3(0.0, 0.22, 3.1), Vector3(0.38, 0.4, 1.3), 40000.0, false],
		[&"tail", Vector3(0.0, 0.59, 4.6), Vector3(1.5, 0.65, 0.6), 22000.0, false],
	]
	d.fx_points = {
		&"engine": Vector3(0.0, 0.24, -1.47), &"exhaust": Vector3(-0.57, 0.25, -1.57),
		&"oil": Vector3(0.0, -0.35, -1.5), &"coolant": Vector3(-1.45, -0.25, 0.75),
		&"tank": Vector3(0.0, 0.0, 1.8),
	}
	return d


## Focke-Wulf Fw 190 A-6 (BMW 801 D-2, gwiazdowy, chłodzony powietrzem).
## Masa startowa ~4 000 kg, S = 18,3 m², rozpiętość 10,5 m. Moc ~1 700 KM
## startowa, ~1 440 KM na 5,7 km (HIST-TODO: krzywa mocy). Vmax ok. 560 km/h
## przy ziemi, ~650 km/h na 6,3 km. Bardzo szybkie przechylanie (~160°/s).
## Uzbrojenie A-6: 2 × MG 17 (7,92 mm) nad silnikiem, 2 × MG 151/20
## w nasadach skrzydeł, 2 × MG 151/20 zewnętrzne (lżejsze niż w A-8).
## Pancerz: pierścień przed chłodnicą oleju i płyta za pilotem.
## Położenia w układzie lotu z modelu glTF (oś 13°, CG (0; 1,7; 1,6)).
static func fw190a6() -> FighterData:
	var d: FighterData = FighterData.new()
	d.name = "Fw 190 A-6"
	d.type_id = &"fw190a6"
	d.mass_kg = 4000.0
	d.wing_area_m2 = 18.3
	d.span_m = 10.5
	d.cd0 = 0.0245
	d.oswald_e = 0.8
	d.cl_max = 1.5
	d.power_w = 1.12e6
	d.critical_alt_m = 5800.0
	d.prop_eta = 0.82
	d.static_thrust_n = 17500.0
	d.g_limit = 7.0
	d.roll_rate_deg_s = 160.0
	d.vne_ias_ms = 215.0
	d.liquid_cooled = false
	d.guns = [
		["mg17_l", Vector3(-0.12, 0.83, -1.63), &"mg17", 900],
		["mg17_r", Vector3(0.12, 0.83, -1.63), &"mg17", 900],
		["mg151_root_l", Vector3(-0.8, -0.27, -0.71), &"mg151_20", 250],
		["mg151_root_r", Vector3(0.8, -0.27, -0.71), &"mg151_20", 250],
		["mg151_outer_l", Vector3(-2.3, -0.09, -0.6), &"mg151_20", 125],
		["mg151_outer_r", Vector3(2.3, -0.09, -0.6), &"mg151_20", 125],
	]
	d.zones = [
		[&"engine", Vector3(0.0, 0.41, -1.02), Vector3(0.62, 0.62, 0.6), 14000.0, false],
		# Pierścień chłodnicy oleju z przodu osłony (pancerz 6 mm, HIST-TODO).
		[&"oil_cooler", Vector3(0.0, 0.23, -1.8), Vector3(0.66, 0.66, 0.08), 900.0, false],
		[&"armor", Vector3(0.0, 0.98, 2.24), Vector3(0.3, 0.36, 0.006), 999999.0, true],
		[&"pilot", Vector3(0.0, 0.88, 1.8), 0.32, 2500.0, false],
		[&"fuel_tank", Vector3(0.0, 0.15, 2.0), Vector3(0.38, 0.32, 0.6), 4500.0, false],
		[&"wing_l", Vector3(-2.9, -0.06, 0.42), Vector3(2.3, 0.13, 1.1), 55000.0, false],
		[&"wing_r", Vector3(2.9, -0.06, 0.42), Vector3(2.3, 0.13, 1.1), 55000.0, false],
		[&"fuselage", Vector3(0.0, 0.29, 3.94), Vector3(0.45, 0.45, 1.4), 45000.0, false],
		[&"tail", Vector3(0.0, 0.63, 5.6), Vector3(1.5, 0.75, 0.6), 24000.0, false],
	]
	d.fx_points = {
		&"engine": Vector3(0.0, 0.41, -1.02), &"exhaust": Vector3(-0.6, 0.36, -0.24),
		&"oil": Vector3(0.0, -0.03, -0.81), &"coolant": Vector3(0.0, -0.03, -0.81),
		&"tank": Vector3(0.0, 0.12, 2.51),
	}
	return d
