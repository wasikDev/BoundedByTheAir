## Śmigło o stałej prędkości obrotowej (np. Hamilton Standard Hydromatic).
##
## Współczynniki ciągu Ct = T/(rho n^2 D^4) i mocy Cp = P/(rho n^3 D^5)
## w funkcji posuwu J = V/(n D) i kąta łopaty na 0.75 R (tablica 2D:
## wiersze = kąt, kolumny = J). Obrót: +1 = zgodnie z zegarem patrząc od tyłu.
class_name PropellerData
extends SimData

@export var id: StringName = &""
@export var diameter_m: float = 3.53
@export var blade_count: int = 3
## Pole jednej łopaty [m^2] (opór nieobracającego się śmigła).
@export var blade_area_m2: float = 0.38
## Przełożenie: obroty śmigła / obroty silnika.
@export var gear_ratio: float = 0.5625
@export var inertia_kgm2: float = 60.0
@export var rotation: int = 1
@export_group("Łopaty [°]")
@export var blade_angle_min_deg: float = 20.0
@export var blade_angle_max_deg: float = 55.0
@export var feather_angle_deg: float = 88.0
## Prędkość zmiany skoku przez regulator i przy chorągiewkowaniu [°/s].
@export var governor_rate_deg_s: float = 8.0
@export var feather_rate_deg_s: float = 7.0
## Zakres regulatora (obroty silnika) dla dźwigni 0..1.
@export var governor_rpm_min: float = 1200.0
@export var governor_rpm_max: float = 2500.0
@export_group("Współczynniki")
@export var j_values: PackedFloat32Array = PackedFloat32Array()
@export var blade_angles_deg: PackedFloat32Array = PackedFloat32Array()
@export var ct_table: PackedFloat32Array = PackedFloat32Array()
@export var cp_table: PackedFloat32Array = PackedFloat32Array()
@export_group("Efekty")
## Przesunięcie punktu przyłożenia ciągu (ułamek R na radian kąta napływu): P-factor.
@export var p_factor: float = 0.15


func disc_area() -> float:
	return PI * 0.25 * diameter_m * diameter_m


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	var label: String = "%s/%s" % [_label(), id]
	for f: String in ["diameter_m", "blade_area_m2", "gear_ratio", "inertia_kgm2", "governor_rate_deg_s", "feather_rate_deg_s"]:
		_require_positive(errors, label, f, float(get(f)))
	if rotation != 1 and rotation != -1:
		errors.append("%s: rotation musi być 1 albo -1" % label)
	var n: int = j_values.size() * blade_angles_deg.size()
	if n == 0 or ct_table.size() != n or cp_table.size() != n:
		errors.append("%s: tablice Ct/Cp muszą mieć %d wartości" % [label, n])
	if not (blade_angle_min_deg < blade_angle_max_deg and blade_angle_max_deg < feather_angle_deg):
		errors.append("%s: kąty łopat: min < max < chorągiewka" % label)
	return errors
