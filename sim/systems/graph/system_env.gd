## Otoczenie instalacji w danym kroku: przyspieszenie efektywne w układzie
## samolotu (to samo, które czuje załoga: kierunek "w dół" dla płynów),
## ciśnienie i temperatura otoczenia oraz napędy (obroty silników,
## obroty silników elektrycznych publikowane przez sieci DC).
class_name SystemEnv
extends RefCounted

const P_STD_KPA: float = 101.325

## Siła właściwa w układzie samolotu [m/s²]: lot poziomy = (0, -9,81, 0).
var g_eff: Vector3 = Vector3(0.0, -9.80665, 0.0)
var ambient_kpa: float = P_STD_KPA
var ambient_c: float = 15.0
## klucz -> wartość (np. "rpm/0" -> 2100, "elec/booster_1" -> 0..1).
var drives: Dictionary = {}


func drive(key: StringName) -> float:
	return float(drives.get(key, 0.0))
