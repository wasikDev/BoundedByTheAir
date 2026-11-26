## Dane myśliwca do modelu L1 (punkt masowy + obwiednia osiągów,
## docs/ARCHITECTURE.md „LOD symulacji”): masa, skrzydło, opór, moc
## w funkcji wysokości, ograniczenia przeciążenia i prędkości przechylania.
## Uzbrojenie: lista luf w układzie samolotu (-Z = do przodu, +Y = w górę).
class_name FighterData
extends RefCounted

var name: String = ""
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
	# Wyloty w układzie modelu lotu (Bf109Model.FLIGHT_FRAME): MG 151/20
	# w kołpaku śmigła, MG 131 pod osłonami nad silnikiem.
	d.guns = [
		["mg151", Vector3(0.0, 0.12, -3.6), &"mg151_20", 150],
		["mg131_l", Vector3(-0.16, 0.6, -2.0), &"mg131", 300],
		["mg131_r", Vector3(0.16, 0.6, -2.0), &"mg131", 300],
	]
	return d
