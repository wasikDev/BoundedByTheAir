## Atmosfera misji: ISA + wiatr zależny od wysokości + turbulencja.
##
## Turbulencja: proces Gaussa-Markowa 1. rzędu na każdą oś z długościami
## skali i proporcjami intensywności z modelu Drydena (MIL-F-8785C), zamiast
## pełnych transmitancji Drydena. Uzasadnienie: ta sama częstotliwość
## załamania widma (V/L), więc podobna "ziarnistość" podmuchów w zakresie,
## który czuje bombowiec; jeden mnożnik i jedna liczba losowa na oś na krok,
## deterministyczne przy danym seedzie. Pełny Dryden można podmienić tu bez
## zmian w FDM. Gradient podmuchu w poprzek rozpiętości (lewa/prawa strona)
## daje przechylające podmuchy.
##
## TODO(M6): turbulencja w śladzie innych bombowców formacji i strumień
## zaśmigłowy — dochodzi przez `extra_wind_sources`.
class_name Atmosphere
extends RefCounted

const FT: float = 0.3048

## Wiatr: wysokości [m] rosnąco i wektory wiatru (kierunek, w który wieje) [m/s].
var wind_altitudes: PackedFloat32Array = PackedFloat32Array([0.0])
var wind_vectors: PackedVector3Array = PackedVector3Array([Vector3.ZERO])
## Intensywność turbulencji sigma_w na dużej wysokości [m/s]
## (ok. 0.5 lekka, 1.5 umiarkowana, 3 silna).
var turbulence_sigma: float = 0.0

var _rng: RandomNumberGenerator = RandomNumberGenerator.new()
var _gust: Vector3 = Vector3.ZERO
var _gust_side_w: float = 0.0


func _init(seed_value: int = 1) -> void:
	_rng.seed = seed_value


func set_seed(seed_value: int) -> void:
	_rng.seed = seed_value
	_gust = Vector3.ZERO
	_gust_side_w = 0.0


func set_wind_layers(altitudes: PackedFloat32Array, vectors: PackedVector3Array) -> void:
	assert(altitudes.size() == vectors.size() and altitudes.size() > 0)
	wind_altitudes = altitudes
	wind_vectors = vectors


func density(altitude_m: float) -> float:
	return ISA.density(altitude_m)


## Średni wiatr na wysokości (w układzie świata).
func wind_at(altitude_m: float) -> Vector3:
	var n: int = wind_altitudes.size()
	if altitude_m <= wind_altitudes[0]:
		return wind_vectors[0]
	for i: int in range(1, n):
		if altitude_m <= wind_altitudes[i]:
			var t: float = (altitude_m - wind_altitudes[i - 1]) / (wind_altitudes[i] - wind_altitudes[i - 1])
			return wind_vectors[i - 1].lerp(wind_vectors[i], t)
	return wind_vectors[n - 1]


## Podmuch w układzie świata dla strony samolotu (-1 lewa, 0 środek, +1 prawa).
## `right_dir`: oś "w prawo" samolotu w układzie świata.
func gust(side: int, _right_dir: Vector3) -> Vector3:
	var up_component: float = _gust_side_w * float(side)
	var g: Vector3 = _gust + Vector3(0.0, up_component, 0.0)
	return g


## Krok procesu turbulencji. `airspeed` > 0 [m/s].
func step(dt: float, altitude_m: float, airspeed: float) -> void:
	if turbulence_sigma <= 0.0:
		_gust = Vector3.ZERO
		_gust_side_w = 0.0
		return
	var h_ft: float = maxf(altitude_m / FT, 10.0)
	var sigma_w: float = turbulence_sigma
	var sigma_uv: float = turbulence_sigma
	var l_w: float = 1750.0 * FT
	var l_uv: float = 1750.0 * FT
	if h_ft < 1000.0:
		# Mała wysokość (MIL-F-8785C): skale rosną z wysokością.
		l_w = h_ft * FT
		l_uv = h_ft / pow(0.177 + 0.000823 * h_ft, 1.2) * FT
		sigma_uv = sigma_w / pow(0.177 + 0.000823 * h_ft, 0.4)
	var v: float = maxf(airspeed, 10.0)
	_gust.x = _markov(_gust.x, sigma_uv, l_uv / v, dt)
	_gust.z = _markov(_gust.z, sigma_uv, l_uv / v, dt)
	_gust.y = _markov(_gust.y, sigma_w, l_w / v, dt)
	# Różnica podmuchu pionowego między skrzydłami (ok. 30% sigma_w),
	# krótsza skala (rozpiętość ~30 m).
	_gust_side_w = _markov(_gust_side_w, 0.3 * sigma_w, maxf(l_w * 0.25, 30.0) / v, dt)


func _markov(x: float, sigma: float, tau: float, dt: float) -> float:
	var a: float = exp(-dt / maxf(tau, 1e-3))
	return x * a + sigma * sqrt(1.0 - a * a) * _rng.randfn(0.0, 1.0)
