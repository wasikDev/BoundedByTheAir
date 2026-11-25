## Płatowiec do uszkodzeń (docs/AIRFRAME.md): poszycie, konstrukcja,
## sterowanie linkami, klapy. Niezależne od siatki modelu — wszystko
## w układzie samolotu.
class_name AirframeData
extends SimData

@export var skin: Array[SkinPanelData] = []
@export var members: Array[StructureMemberData] = []
@export var channels: Array[ControlChannelData] = []
@export var flaps: FlapSystemData
## Promień trafienia elementu instalacji bez kształtu [m].
@export var system_hit_radius_m: float = 0.1
## Opór dziury: ΔCD = k · A_dziur / S_panelu; utrata CL na górze/dole.
@export var hole_cd_k: float = 1.2
@export var hole_cl_k_upper: float = 1.5
@export var hole_cl_k_lower: float = 0.6
## Ciśnienie kabiny: współczynnik ciśnienia przy szczelnym kadłubie i jak
## dziury/okna go zmieniają (HIST-TODO).
@export var cabin_cp: float = -0.03
@export var seed: int = 7


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	var ids: Dictionary = {}
	for p: SkinPanelData in skin:
		if p == null or p.id == &"":
			errors.append("%s: panel poszycia bez id" % _label())
			continue
		if ids.has(p.id):
			errors.append("%s: powtórzone id %s" % [_label(), p.id])
		ids[p.id] = true
		if p.size.x <= 0.0 or p.size.y <= 0.0:
			errors.append("%s/%s: size musi być > 0" % [_label(), p.id])
	var channel_ids: Dictionary = {}
	for c: ControlChannelData in channels:
		channel_ids[c.id] = true
	for c: ControlChannelData in channels:
		if c.tab != &"" and not channel_ids.has(c.tab):
			errors.append("%s/%s: nieznana klapka %s" % [_label(), c.id, c.tab])
		if c.kind != ControlChannelData.Kind.TAB and c.ch_delta >= 0.0:
			errors.append("%s/%s: ch_delta musi być < 0 (stabilny ster)" % [_label(), c.id])
	for m: StructureMemberData in members:
		if m.allowable_nm <= 0.0:
			errors.append("%s/%s: allowable_nm musi być > 0" % [_label(), m.id])
	return errors
