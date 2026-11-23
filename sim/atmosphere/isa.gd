## Międzynarodowa Atmosfera Wzorcowa (ISA, ICAO Doc 7488 / US Standard 1976)
## dla troposfery (0–11 km) i dolnej stratosfery (11–20 km) — zakres
## z zapasem pokrywa pułap B-17G. Wysokość wejściowa jest geometryczna
## (nad poziomem morza), przeliczana na geopotencjalną.
##
## Czysta klasa bez zależności od sceny: gotowa do portu na C#/C++.
## Wiatr i turbulencja to osobne warstwy (M1: `Atmosphere`), nie tutaj.
class_name ISA
extends RefCounted

const G0: float = 9.80665                 # m/s^2
const R_AIR: float = 287.05287            # J/(kg K)
const GAMMA: float = 1.4
const EARTH_RADIUS: float = 6356766.0     # m, promień do wysokości geopotencjalnej
const T0: float = 288.15                  # K
const P0: float = 101325.0                # Pa
const RHO0: float = 1.225                 # kg/m^3
const LAPSE_TROPO: float = -0.0065        # K/m
const H_TROPOPAUSE: float = 11000.0       # m geopotencjalne
const H_TOP: float = 20000.0              # m geopotencjalne, górna granica modelu
const T_TROPOPAUSE: float = T0 + LAPSE_TROPO * H_TROPOPAUSE  # 216.65 K

## Ciśnienie na tropopauzie liczone ze wzoru troposfery (ciągłość warstw).
static var _p_tropopause: float = P0 * pow(T_TROPOPAUSE / T0, -G0 / (LAPSE_TROPO * R_AIR))


static func geopotential_altitude(geometric_m: float) -> float:
	return EARTH_RADIUS * geometric_m / (EARTH_RADIUS + geometric_m)


## Temperatura [K] na wysokości geometrycznej [m].
static func temperature(altitude_m: float) -> float:
	var h: float = _clamp_h(geopotential_altitude(altitude_m))
	if h <= H_TROPOPAUSE:
		return T0 + LAPSE_TROPO * h
	return T_TROPOPAUSE


## Ciśnienie statyczne [Pa] na wysokości geometrycznej [m].
static func pressure(altitude_m: float) -> float:
	var h: float = _clamp_h(geopotential_altitude(altitude_m))
	if h <= H_TROPOPAUSE:
		var t: float = T0 + LAPSE_TROPO * h
		return P0 * pow(t / T0, -G0 / (LAPSE_TROPO * R_AIR))
	return _p_tropopause * exp(-G0 * (h - H_TROPOPAUSE) / (R_AIR * T_TROPOPAUSE))


## Gęstość [kg/m^3] z równania stanu gazu doskonałego.
static func density(altitude_m: float) -> float:
	return pressure(altitude_m) / (R_AIR * temperature(altitude_m))


## Prędkość dźwięku [m/s].
static func speed_of_sound(altitude_m: float) -> float:
	return sqrt(GAMMA * R_AIR * temperature(altitude_m))


## Stosunek gęstości sigma = rho / rho0, potrzebny do IAS <-> TAS.
static func density_ratio(altitude_m: float) -> float:
	return density(altitude_m) / RHO0


## Poniżej 0 m (np. Morze Martwe) model nadal działa ekstrapolacją troposfery;
## powyżej 20 km obcinamy, bo model nie obejmuje górnej stratosfery.
static func _clamp_h(h: float) -> float:
	return minf(h, H_TOP)
