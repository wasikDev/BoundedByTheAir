## Karta zużycia paliwa do planowania (jak tabele „Flight Operation
## Instruction Chart” z AN 01-20EF-1): zużycie całego samolotu w galonach
## USA na godzinę dla przelotu w szyku, wznoszenia i zniżania.
## Przelot: 2000 obr./min, AUTO-LEAN, 155 mph IAS, ok. 55 900 lb; 10 000 i
## 20 000 ft zgodne z pomiarem symulacji po kalibracji spalania (PR #31),
## 25 000 i 30 000 ft oszacowane (tam symulacja wymaga pełnego gazu).
## HIST-TODO: sprawdzić z kartą z AN 01-20EF-1.
class_name FuelChart
extends Resource

## Wysokości [ft] i zużycie w przelocie [gal/h] przy `cruise_ias_mph`.
@export var cruise_alt_ft: PackedFloat32Array = PackedFloat32Array([0.0, 10000.0, 20000.0, 25000.0, 30000.0])
@export var cruise_gph: PackedFloat32Array = PackedFloat32Array([185.0, 200.0, 229.0, 245.0, 265.0])
@export var cruise_ias_mph: float = 155.0
## Wykładnik zależności zużycia od prędkości (gph ~ (IAS/ref)^k).
@export var speed_exponent: float = 2.0
## Wznoszenie: zużycie i prędkość wznoszenia przy ziemi i na pułapie planowym.
@export var climb_gph: float = 400.0
@export var climb_ias_mph: float = 150.0
@export var climb_fpm_sea: float = 650.0
@export var climb_fpm_ceiling: float = 250.0
@export var climb_ceiling_ft: float = 30000.0
## Zniżanie (moc zmniejszona, ta sama prędkość przyrządowa).
@export var descent_gph: float = 140.0
@export var descent_fpm: float = 500.0
## Rozruch, grzanie, kołowanie i start (ryczałt).
@export var start_taxi_gal: float = 60.0


func cruise_gph_at(alt_ft: float, ias_mph: float) -> float:
	return _interp(alt_ft) * pow(maxf(ias_mph, 100.0) / cruise_ias_mph, speed_exponent)


func climb_fpm_at(alt_ft: float) -> float:
	return lerpf(climb_fpm_sea, climb_fpm_ceiling, clampf(alt_ft / climb_ceiling_ft, 0.0, 1.0))


## Czas wznoszenia [min] z h0 do h1 (całka 1/v po wysokości, kroki 500 ft).
func climb_minutes(h0: float, h1: float) -> float:
	var t: float = 0.0
	var h: float = h0
	while h < h1 - 1e-3:
		var step: float = minf(500.0, h1 - h)
		t += step / climb_fpm_at(h + 0.5 * step)
		h += step
	return t


func _interp(alt_ft: float) -> float:
	var n: int = cruise_alt_ft.size()
	if alt_ft <= cruise_alt_ft[0]:
		return cruise_gph[0]
	for i: int in range(1, n):
		if alt_ft <= cruise_alt_ft[i]:
			var t: float = (alt_ft - cruise_alt_ft[i - 1]) / (cruise_alt_ft[i] - cruise_alt_ft[i - 1])
			return lerpf(cruise_gph[i - 1], cruise_gph[i], t)
	return cruise_gph[n - 1]
