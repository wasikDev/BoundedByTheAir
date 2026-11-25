## Instalacja Pitota i statyki (docs/AIRFRAME.md §2.1): głowica Pitota
## z grzałką i otworem odwadniającym, porty statyczne, przewody jako
## objętości ze stałą czasową. Przyrządy ciśnieniowe czytają ciśnienia
## w przewodach, nie prędkość z FDM — dlatego zatkanie i przecięcie
## dają prawdziwe (mylące) wskazania:
##  - wlot Pitota zatkany + odwadniacz otwarty: ciśnienie całkowite spada
##    do statycznego, prędkość -> 0;
##  - wlot i odwadniacz zatkane: ciśnienie uwięzione, prędkościomierz
##    rośnie przy wznoszeniu jak wysokościomierz;
##  - statyka zatkana: wysokościomierz stoi, wariometr 0, prędkość
##    zaniżona przy wznoszeniu;
##  - przewód przecięty w kabinie: przewód ma ciśnienie kabiny.
class_name PitotStatic
extends RefCounted

var d: AvionicsData
## Ciśnienia w przewodach [Pa].
var pt_line_pa: float = 101325.0
var ps_line_pa: float = 101325.0
## Oblodzenie wlotu Pitota 0..1 (1 = zatkany).
var ice: float = 0.0
## Usterki 0..1: zatkanie wlotu (przestrzelina, zgnieciona głowica),
## zatkanie odwadniacza, zatkanie portów statycznych.
var pitot_block: float = 0.0
var drain_blocked: bool = false
var static_block: float = 0.0
var pitot_line_cut: bool = false
var static_line_cut: bool = false
var heater_powered: bool = false
var _initialized: bool = false


func _init(p_data: AvionicsData) -> void:
	d = p_data


## `ps_true`: ciśnienie statyczne otoczenia [Pa], `q`: ciśnienie dynamiczne
## [Pa], `beta_deg`: ślizg (błąd portów), `cabin_pa`: ciśnienie w kabinie,
## `oat_c`: temp. powietrza, `moisture` 0..1 (chmury/opad; parametr misji).
func step(dt: float, ps_true: float, q: float, beta_deg: float, cabin_pa: float, oat_c: float, moisture: float) -> void:
	# Oblodzenie: wilgoć poniżej zera, im szybciej, tym więcej wody na głowicy.
	if heater_powered:
		ice = maxf(ice - d.heater_melt_rate * dt, 0.0)
	elif oat_c < 0.0 and moisture > 0.0:
		var rate: float = d.icing_rate * moisture * clampf(-oat_c / 10.0, 0.2, 1.0) * clampf(q / 3000.0, 0.2, 2.0)
		ice = minf(ice + rate * dt, 1.0)
	# Porty statyczne po obu burtach połączone: ślizg daje mały błąd ∝ q.
	var ps_src: float = ps_true - 0.04 * q * absf(sin(deg_to_rad(beta_deg)))
	var pt_src: float = ps_true + q
	if not _initialized:
		pt_line_pa = pt_src
		ps_line_pa = ps_src
		_initialized = true
	# Statyka: przewodność portów × (1 − zatkanie); przecięcie = kabina.
	var g_s: float = 1.0 - clampf(static_block, 0.0, 1.0)
	if static_line_cut:
		ps_line_pa = _relax(ps_line_pa, cabin_pa, 1.0, dt)
	else:
		ps_line_pa = _relax(ps_line_pa, ps_src, g_s, dt)
	# Pitot: wlot (zatkanie: usterka albo lód) + odwadniacz do otoczenia.
	# Wlot ~20× przewodność odwadniacza (błąd ~0,25% q, w kalibracji).
	var g_in: float = 20.0 * (1.0 - clampf(maxf(pitot_block, ice), 0.0, 1.0))
	var g_dr: float = 0.0 if drain_blocked else d.drain_ratio
	if pitot_line_cut:
		pt_line_pa = _relax(pt_line_pa, cabin_pa, 1.0, dt)
	elif g_in + g_dr > 1e-9:
		var target: float = (g_in * pt_src + g_dr * ps_true) / (g_in + g_dr)
		pt_line_pa = _relax(pt_line_pa, target, g_in + g_dr, dt)


func pitot_blocked() -> bool:
	return maxf(pitot_block, ice) > 0.98


func _relax(p: float, target: float, conductance: float, dt: float) -> float:
	if conductance <= 1e-9:
		return p
	return target + (p - target) * exp(-dt * conductance / d.line_tau_s)


## Prędkość wskazywana [mph] dla obudowy pod ciśnieniem `case_pa`
## (sprawna obudowa = ps_line_pa; pęknięta szybka = kabina).
static func ias_mph(pt_pa: float, case_pa: float) -> float:
	var qc: float = maxf(pt_pa - case_pa, 0.0)
	return Units.ms_to_mph(sqrt(2.0 * qc / ISA.RHO0))


## Wysokość wskazywana [ft] z ciśnienia w obudowie i nastawy Kollsmana.
static func altitude_ft(case_pa: float, kollsman_inhg: float) -> float:
	var p_inhg: float = maxf(case_pa, 100.0) / Units.INHG_TO_PA
	var h_m: float = 44330.8 * (1.0 - pow(p_inhg / 29.92, 0.190263))
	return Units.m_to_ft(h_m) + (kollsman_inhg - 29.92) * 1000.0
