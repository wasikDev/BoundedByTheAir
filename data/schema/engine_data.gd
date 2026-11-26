## Silnik tłokowy z turbodoładowaniem (np. Wright R-1820-97 + GE B-22).
##
## Jednostki z epoki tam, gdzie tak podaje instrukcja pilota: ciśnienie
## w kolektorze [inHg], obroty [obr/min], moc [KM]. Temperatury w °C.
## Model mocy: bhp = k * (MAP - MAP_pomp) * RPM * wzbogacenie - tarcie(RPM), gdzie k
## i wzbogacenie wynikają z dwóch punktów znamionowych (start i moc nominalna).
class_name EngineData
extends SimData

@export var id: StringName = &""
@export_group("Punkty znamionowe")
## Moc startowa: bhp przy obrotach i MAP.
@export var takeoff_bhp: float = 1200.0
@export var takeoff_rpm: float = 2500.0
@export var takeoff_map_inhg: float = 46.0
## Moc nominalna (maks. ciągła).
@export var rated_bhp: float = 1000.0
@export var rated_rpm: float = 2300.0
@export var rated_map_inhg: float = 38.0
## Moc tarcia przy takeoff_rpm [KM] (skaluje się z RPM^2).
@export var friction_bhp: float = 120.0
## Straty pompowania jako MAP, przy którym moc indykowana spada do zera [inHg].
@export var pumping_map_inhg: float = 8.0
## MAP, powyżej którego gaźnik wzbogaca mieszankę (spada sprawność).
@export var enrichment_map_inhg: float = 40.0
@export_group("Doładowanie")
## Sprężarka wewnętrzna: MAP = ciśnienie przed gaźnikiem * (1 + gain * (rpm/takeoff_rpm)^2) * przepustnica.
@export var supercharger_gain: float = 0.17
## Przepustnica zamknięta: ułamek przepływu (MAP na biegu jałowym).
@export var throttle_min_flow: float = 0.3
## Pokrętło turbo 0..10: przy `boost_takeoff_setting` regulator utrzymuje takeoff_map_inhg.
@export var boost_takeoff_setting: float = 8.0
@export var turbo_max_rpm: float = 26400.0
## Spręż turbosprężarki przy turbo_max_rpm.
@export var turbo_pressure_ratio_at_max: float = 3.0
## Ponad tyle razy spręż przy max obrotach turbiny nie da się wytworzyć.
@export var turbo_physical_limit: float = 1.15
@export var turbo_time_constant_s: float = 1.5
@export_group("Wał i rozruch")
## Bezwładność wirujących części silnika (po stronie wału korbowego) [kg m^2].
@export var engine_inertia_kgm2: float = 3.0
@export var idle_rpm: float = 500.0
@export var stall_rpm: float = 200.0
@export var starter_torque_nm: float = 900.0
@export var starter_max_rpm: float = 180.0
@export var max_rpm: float = 2500.0
@export var overspeed_rpm: float = 2800.0
@export_group("Temperatury [°C]")
@export var cht_max_c: float = 260.0
@export var cht_max_continuous_c: float = 232.0
@export var oil_max_c: float = 95.0
## CHT_cel = T_otoczenia + heat_coeff * bhp * mieszanka / (cool_base + cool_flow * sigma * V_eff * (0.55 + 0.45 * osłony)).
@export var heat_coeff: float = 1.0
@export var cool_base: float = 2.62
@export var cool_flow: float = 0.0303
@export var cht_time_constant_s: float = 40.0
@export var oil_time_constant_s: float = 120.0
@export_group("Paliwo i olej")
## Jednostkowe zużycie paliwa na moc WSKAZANĄ (moc na wale + tarcie)
## [lb/KM/h]: auto-rich i auto-lean. Dobrane do karty R-1820-97 (HIST-TODO,
## AN 01-20EF-1): przelot 2000 obr./min ok. 600 KM ok. 0,46 lb/KM/h na wale,
## moc ciągła 2300 obr./min 1000 KM ok. 0,60, start 1200 KM ok. 0,75.
@export var isfc_rich: float = 0.545
@export var isfc_lean: float = 0.41
## Wzbogacenie przy starcie: dodatkowe paliwo przy MAP startowym (od
## enrichment_map_inhg w górę rośnie liniowo) — chłodzi cylindry.
@export var enrichment_fuel_extra: float = 0.25
## Najmniejszy przepływ pracującego silnika (bieg jałowy) [kg/h].
@export var idle_fuel_kg_h: float = 14.0
@export var oil_capacity_l: float = 139.7
## Olej zostawiony na chorągiewkowanie (rezerwa poniżej wylotu do silnika).
@export var feather_oil_reserve_l: float = 10.0


## Współczynnik k i spadek mocy przy wzbogaceniu wynikające z punktów znamionowych.
func power_constant() -> float:
	var rated_friction: float = friction_bhp * pow(rated_rpm / takeoff_rpm, 2.0)
	return (rated_bhp + rated_friction) / ((rated_map_inhg - pumping_map_inhg) * rated_rpm)


## Ułamek mocy traconej na każdy inHg ponad enrichment_map_inhg.
func enrichment_loss_per_inhg() -> float:
	var ideal: float = power_constant() * (takeoff_map_inhg - pumping_map_inhg) * takeoff_rpm
	var needed: float = (takeoff_bhp + friction_bhp) / ideal
	return (1.0 - needed) / maxf(takeoff_map_inhg - enrichment_map_inhg, 0.1)


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	var label: String = "%s/%s" % [_label(), id]
	for f: String in ["takeoff_bhp", "takeoff_rpm", "takeoff_map_inhg", "rated_bhp", "rated_rpm",
			"rated_map_inhg", "turbo_max_rpm", "engine_inertia_kgm2", "cool_base", "oil_capacity_l"]:
		_require_positive(errors, label, f, float(get(f)))
	if turbo_pressure_ratio_at_max <= 1.0:
		errors.append("%s: turbo_pressure_ratio_at_max musi być > 1" % label)
	if rated_map_inhg > enrichment_map_inhg or takeoff_map_inhg <= enrichment_map_inhg:
		errors.append("%s: enrichment_map_inhg musi leżeć między MAP nominalnym a startowym" % label)
	var loss: float = enrichment_loss_per_inhg()
	if loss < 0.0 or loss * (takeoff_map_inhg - enrichment_map_inhg) > 0.3:
		errors.append("%s: punkty znamionowe niespójne (spadek przy wzbogaceniu %.3f/inHg)" % [label, loss])
	return errors
