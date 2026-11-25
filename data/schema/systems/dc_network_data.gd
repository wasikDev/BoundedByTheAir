## Sieć prądu stałego (instalacja 24 V).
class_name DcNetworkData
extends SimData

@export var id: StringName = &""
@export var rate_hz: int = 120
@export var buses: Array[DcBusData] = []
@export var sources: Array[DcSourceData] = []
@export var loads: Array[DcLoadData] = []
@export var links: Array[DcLinkData] = []


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	var label: String = "%s/%s" % [_label(), id]
	if id == &"":
		errors.append("%s: brak 'id' sieci" % label)
	if 120 % maxi(rate_hz, 1) != 0:
		errors.append("%s: rate_hz musi dzielić 120" % label)
	var bus_ids: Dictionary = {}
	var ids: Dictionary = {}
	for b: DcBusData in buses:
		if b == null or b.id == &"" or bus_ids.has(b.id):
			errors.append("%s: szyna bez id lub powtórzona" % label)
			continue
		bus_ids[b.id] = true
		ids[b.id] = true
	for s: DcSourceData in sources:
		_check(errors, label, ids, s.id if s != null else &"", s != null and bus_ids.has(s.bus))
		if s != null and s.r_internal_ohm <= 0.0:
			errors.append("%s/%s: r_internal_ohm musi być > 0" % [label, s.id])
	for l: DcLoadData in loads:
		_check(errors, label, ids, l.id if l != null else &"", l != null and bus_ids.has(l.bus))
	for k: DcLinkData in links:
		_check(errors, label, ids, k.id if k != null else &"", k != null and bus_ids.has(k.from) and bus_ids.has(k.to))
		if k != null and k.r_ohm <= 0.0:
			errors.append("%s/%s: r_ohm musi być > 0" % [label, k.id])
	return errors


static func _check(errors: PackedStringArray, label: String, ids: Dictionary, el_id: StringName, bus_ok: bool) -> void:
	if el_id == &"":
		errors.append("%s: element bez id" % label)
		return
	if ids.has(el_id):
		errors.append("%s: powtórzone id %s" % [label, el_id])
	ids[el_id] = true
	if not bus_ok:
		errors.append("%s/%s: nieznana szyna" % [label, el_id])
