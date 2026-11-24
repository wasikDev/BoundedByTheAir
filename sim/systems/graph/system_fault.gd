## Usterka elementu instalacji. Wspólny słownik dla płynów i elektryki
## (docs/SYSTEMS.md §2.2); znaczenie `value` zależy od rodzaju.
class_name SystemFault
extends RefCounted

enum Kind {
	## Wyciek: value = pole otworu [mm²], where = wysokość otworu w zbiorniku 0..1.
	LEAK,
	## Zatkanie/zgniecenie: value = mnożnik przewodności 0..1.
	BLOCK,
	## Zablokowanie: value = położenie zaworu/przekaźnika 0..1.
	STUCK,
	## Zatarcie pompy lub silnika elektrycznego.
	SEIZED,
	## Przerwa (przewód, uzwojenie, czujnik).
	OPEN,
	## Zwarcie do masy: value = rezystancja [Ω].
	SHORT,
	## Osłabienie: value = mnożnik wydajności 0..1.
	DEGRADED,
	## Zanieczyszczenie (woda w paliwie, opiłki w oleju).
	CONTAMINATED,
}

var kind: Kind
var value: float
var where: float


static func make(p_kind: Kind, p_value: float = 0.0, p_where: float = 0.0) -> SystemFault:
	var f: SystemFault = SystemFault.new()
	f.kind = p_kind
	f.value = p_value
	f.where = p_where
	return f
