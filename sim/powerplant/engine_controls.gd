## Dźwignie i przełączniki jednego silnika (wartości ustawiane przez
## stanowiska pilotów i mechanika; symulacja tylko je czyta).
class_name EngineControls
extends RefCounted

enum Mixture { CUTOFF, AUTO_LEAN, AUTO_RICH }

## Przepustnica 0..1.
var throttle: float = 0.0
## Dźwignia obrotów (regulator śmigła) 0..1 = governor_rpm_min..max.
var prop_lever: float = 1.0
## Turbo 0..10 (B-17F: osobna dźwignia na silnik; B-17G: jedno pokrętło dla czterech).
var boost: float = 8.0
var mixture: Mixture = Mixture.AUTO_RICH
## Osłony silnika (cowl flaps) 0 = zamknięte, 1 = otwarte.
var cowl_flaps: float = 1.0
## Iskrowniki (BOTH) i rozrusznik inercyjny. `starter` = przycisk
## sekwencji (rozpędź koło, potem sprzęgnij); `energize`/`mesh` = osobne
## przełączniki jak w B-17F (z instalacją elektryczną, docs/SYSTEMS.md §6.2).
var ignition: bool = true
var starter: bool = false
var energize: bool = false
var mesh: bool = false
## Przycisk chorągiewkowania: true = pompa ustawia łopaty w chorągiewkę.
var feather: bool = false


func copy_from(o: EngineControls) -> void:
	throttle = o.throttle
	prop_lever = o.prop_lever
	boost = o.boost
	mixture = o.mixture
	cowl_flaps = o.cowl_flaps
	ignition = o.ignition
	starter = o.starter
	energize = o.energize
	mesh = o.mesh
	feather = o.feather


func clamp_all() -> void:
	throttle = clampf(throttle, 0.0, 1.0)
	prop_lever = clampf(prop_lever, 0.0, 1.0)
	boost = clampf(boost, 0.0, 10.0)
	cowl_flaps = clampf(cowl_flaps, 0.0, 1.0)
