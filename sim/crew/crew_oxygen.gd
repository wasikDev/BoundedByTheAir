## Oddech i niedotlenienie jednego członka załogi (S6): ile tlenu bierze
## regulator na stanowisku (albo butla przenośna), jaki tlen trafia do płuc
## i jak zmienia się wysycenie krwi (SpO2). Z SpO2 wynikają: upośledzenie,
## utrata przytomności i (po kilku minutach głębokiej hipoksji) śmierć.
## Bez węzłów; krok z OxygenCoupling.
##
## Model fizjologii (przybliżony, wystarcza do czasu użytecznej świadomości):
##   PiO2 = FiO2 · (p_otoczenia − 47 mmHg)
##   PaCO2 spada z hiperwentylacją (40 -> 20 mmHg)
##   PAO2 = PiO2 − 0,8 · PaCO2
##   SpO2 z krzywej dysocjacji (Severinghaus), z bezwładnością (zapas tlenu
##   w płucach i krwi; szybciej przy wysiłku).
## Wynik: 25 000 ft bez tlenu ok. 3-4 min do utraty przytomności w spoczynku,
## 35 000 ft ok. 45 s; 10 000 ft ok. 94% SpO2.
class_name CrewOxygen
extends RefCounted

enum Regulator {
	## Na żądanie z rozcieńczaniem (A-12/A-14): AUTO-MIX dodaje powietrze
	## według wysokości; wyłączony = 100% tlenu.
	DEMAND,
	## Ciągły przepływ (A-8B): przepływ ustawiony gałką wysokości, płynie
	## także między wdechami (marnuje tlen).
	CONTINUOUS,
}

const P_STD_KPA: float = 101.325
const KPA_TO_MMHG: float = 7.50062
const WATER_VAPOR_MMHG: float = 47.0
const AIR_O2: float = 0.2095
## Docelowe ciśnienie tlenu we wdechu przy AUTO-MIX [mmHg] (jak przy ziemi).
const PIO2_TARGET_MMHG: float = 130.0
## Progi SpO2: upośledzenie, utrata i odzyskanie przytomności, uszkodzenie mózgu.
const SPO2_IMPAIRED: float = 0.90
const SPO2_UNCONSCIOUS: float = 0.70
const SPO2_WAKE: float = 0.80
const SPO2_DAMAGE: float = 0.55
## Stała czasowa spadku SpO2 w spoczynku i powrotu [s].
const TAU_FALL_S: float = 120.0
const TAU_RISE_S: float = 20.0
## Uszkodzenie mózgu: czas do śmierci przy SpO2 = 0 [s].
const DAMAGE_TIME_S: float = 300.0
## Rany (trafienie pociskiem lub odłamkiem, AirframeDamage): `wound` 0..1
## (0 sprawny, 1 śmierć), krwotok dokłada ranę z czasem. Od WOUND_IMPAIRED
## słabnie (upośledzenie jak przy niedotlenieniu), od WOUND_SHOCK traci
## przytomność (wstrząs), przy 1 umiera. Opatrunek (opaska, apteczka)
## zmniejsza krwotok — na razie bez czynności gracza.
const WOUND_IMPAIRED: float = 0.15
const WOUND_SHOCK: float = 0.6
## Butla przenośna A-4 [L w warunkach normalnych] (HIST-TODO).
const PORTABLE_L: float = 25.0
## Regulator działa od tego ciśnienia w przewodzie [psi] (pełnia od +40 psi).
const REG_MIN_PSI: float = 20.0

var regulator: Regulator = Regulator.DEMAND
## Ciągły przepływ: nastawa gałki wysokości [ft] (0 = zamknięty).
var continuous_setting_ft: float = 0.0
## Wysiłek 0..1 (siedzi / chodzi, przeładowuje, nosi rannego) — z gry.
var exertion: float = 0.0
var spo2: float = 0.98
var conscious: bool = true
## 0 = sprawny, 1 = mocno upośledzony (myli się, zwalnia).
var impairment: float = 0.0
var brain_damage: float = 0.0
var dead: bool = false
## Rana 0..1 i krwotok [rany/s].
var wound: float = 0.0
var bleeding: float = 0.0
## Lód z wilgoci oddechu w masce 0..1 (powyżej 0,7 dławi przepływ).
var mask_ice: float = 0.0
var on_portable: bool = false
var portable_l: float = PORTABLE_L
## Tlen pobrany w ostatnim kroku [L/s w warunkach normalnych].
var o2_l_s: float = 0.0
## Udział gazu z regulatora we wdechu 0..1 i tlen we wdechu.
var supply_fraction: float = 0.0
var fio2: float = AIR_O2
## Mrugacz przepływu: 1 w czasie wdechu z regulatora.
var flow_indicator: float = 0.0
var _breath_phase: float = 0.0


## Wentylacja minutowa [L/min w warunkach otoczenia].
func ventilation_l_min() -> float:
	if dead:
		return 0.0
	return (8.0 + 22.0 * clampf(exertion, 0.0, 1.0)) if conscious else 6.0


## Krok. p_amb_kpa, t_amb_c: powietrze w kabinie (bez hermetyzacji = otoczenie).
## line_psi: ciśnienie w przewodzie stanowiska; mask/automix/emergency: dźwignie.
## Zwraca pobór z przewodu stanowiska [L/s normalnych] (0 na butli przenośnej).
func step(dt: float, p_amb_kpa: float, t_amb_c: float, line_psi: float, mask_on: bool, automix: bool,
		emergency: bool) -> float:
	var ve_l_s: float = ventilation_l_min() / 60.0
	var avail: float = 0.0
	if on_portable:
		avail = 1.0 if portable_l > 0.0 else 0.0
	else:
		avail = clampf((line_psi - REG_MIN_PSI) / 40.0, 0.0, 1.0)
	if not mask_on:
		avail = 0.0
	# Zamarznięta maska: lód dławi przepływ.
	var ice_block: float = 1.0 - clampf((mask_ice - 0.7) / 0.3, 0.0, 1.0)
	var x: float = 0.0
	var used_std: float = 0.0
	match regulator:
		Regulator.DEMAND:
			var need: float = 1.0
			if automix and not emergency:
				var p_insp: float = maxf(p_amb_kpa * KPA_TO_MMHG - WATER_VAPOR_MMHG, 1.0)
				need = clampf((PIO2_TARGET_MMHG / p_insp - AIR_O2) / (1.0 - AIR_O2), 0.0, 1.0)
			x = need * avail * ice_block
			used_std = ve_l_s * p_amb_kpa / P_STD_KPA * x
			if emergency and avail > 0.0:
				used_std *= 1.3  # lekkie nadciśnienie, część ucieka bokiem maski
		Regulator.CONTINUOUS:
			# A-8B: ok. 1,2 L/min na 10 000 ft nastawy (HIST-TODO).
			var flow_std: float = maxf(continuous_setting_ft, 0.0) / 10000.0 * 1.2 / 60.0
			flow_std *= avail if not on_portable else 1.0
			used_std = flow_std
			var flow_amb: float = flow_std * P_STD_KPA / maxf(p_amb_kpa, 1.0)
			x = clampf(flow_amb / maxf(ve_l_s, 1e-3), 0.0, 1.0) * ice_block * (1.0 if mask_on else 0.0)
	supply_fraction = x
	fio2 = x + AIR_O2 * (1.0 - x)
	o2_l_s = used_std
	if on_portable:
		portable_l = maxf(portable_l - used_std * dt, 0.0)
	_step_blood(dt, p_amb_kpa)
	_step_mask(dt, t_amb_c, mask_on, ve_l_s)
	# Mrugacz: wdech ok. 40% cyklu oddechu.
	var rate_hz: float = (12.0 + 18.0 * clampf(exertion, 0.0, 1.0)) / 60.0
	_breath_phase = fposmod(_breath_phase + dt * rate_hz, 1.0)
	if regulator == Regulator.CONTINUOUS:
		flow_indicator = 1.0 if used_std > 0.0 else 0.0
	else:
		flow_indicator = 1.0 if x > 0.0 and ve_l_s > 0.0 and _breath_phase < 0.4 else 0.0
	return 0.0 if on_portable else used_std


## SpO2 docelowe dla tlenu we wdechu przy ciśnieniu otoczenia.
func target_spo2(p_amb_kpa: float, p_fio2: float) -> float:
	var pio2: float = p_fio2 * maxf(p_amb_kpa * KPA_TO_MMHG - WATER_VAPOR_MMHG, 0.0)
	var paco2: float = clampf(40.0 - (110.0 - pio2) * 0.3, 20.0, 40.0)
	var pao2: float = maxf(pio2 - 0.8 * paco2, 0.0)
	return 1.0 / (23400.0 / maxf(pao2 * pao2 * pao2 + 150.0 * pao2, 1e-6) + 1.0)


## Trafienie: rana dokładana do dotychczasowej, krwotok sumuje się.
func take_wound(severity: float, bleed_per_s: float) -> void:
	if dead:
		return
	wound = minf(wound + maxf(severity, 0.0), 1.0)
	bleeding += maxf(bleed_per_s, 0.0)
	if wound >= 1.0:
		_die()
	elif wound >= WOUND_SHOCK:
		conscious = false


## Opatrunek: krwotok spada do ułamka `keep`.
func bandage(keep: float = 0.1) -> void:
	bleeding *= clampf(keep, 0.0, 1.0)


## Ranny (lekko lub ciężej), ale żywy.
func wounded() -> bool:
	return wound > 0.0 and not dead


func _die() -> void:
	wound = 1.0
	dead = true
	conscious = false
	bleeding = 0.0


func _step_blood(dt: float, p_amb_kpa: float) -> void:
	if dead:
		spo2 = 0.0
		return
	if bleeding > 0.0:
		wound = minf(wound + bleeding * dt, 1.0)
		if wound >= 1.0:
			_die()
			spo2 = 0.0
			return
	var target: float = target_spo2(p_amb_kpa, fio2)
	var tau: float = TAU_RISE_S if target > spo2 else TAU_FALL_S / (1.0 + 2.0 * clampf(exertion, 0.0, 1.0))
	spo2 += (target - spo2) * clampf(dt / tau, 0.0, 1.0)
	var shock: bool = wound >= WOUND_SHOCK
	if conscious and (spo2 < SPO2_UNCONSCIOUS or shock):
		conscious = false
	elif not conscious and spo2 > SPO2_WAKE and not shock:
		conscious = true
	impairment = maxf(clampf((SPO2_IMPAIRED - spo2) / (SPO2_IMPAIRED - SPO2_UNCONSCIOUS), 0.0, 1.0),
			clampf((wound - WOUND_IMPAIRED) / (WOUND_SHOCK - WOUND_IMPAIRED), 0.0, 1.0))
	if spo2 < SPO2_DAMAGE:
		brain_damage += dt * (SPO2_DAMAGE - spo2) / SPO2_DAMAGE / DAMAGE_TIME_S * 2.0
		if brain_damage >= 1.0:
			dead = true
			conscious = false


## Wilgoć oddechu zamarza w masce poniżej ok. −20 °C (ok. godzina przy −40 °C).
func _step_mask(dt: float, t_amb_c: float, mask_on: bool, ve_l_s: float) -> void:
	if not mask_on or t_amb_c > -20.0:
		return
	mask_ice = minf(mask_ice + dt * (ve_l_s * 60.0 / 8.0) * (-20.0 - t_amb_c) / 20.0 / 3600.0, 1.0)


## Zgniecenie maski dłonią kruszy lód.
func clear_mask() -> void:
	mask_ice = 0.0


## Napełnianie butli przenośnej z gniazda stanowiska: ile wziąć [L/s].
func refill_rate(line_psi: float) -> float:
	if on_portable or portable_l >= PORTABLE_L or line_psi < REG_MIN_PSI:
		return 0.0
	return 1.0
