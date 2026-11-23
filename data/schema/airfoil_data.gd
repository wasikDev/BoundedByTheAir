## Charakterystyki profilu/panelu w pełnym zakresie kątów natarcia -180..180°.
##
## Dwie gałęzie, żeby odwzorować przeciągnięcie z histerezą:
## - `attached_*`: opływ przylegający, ważny do kąta przeciągnięcia,
## - `separated_*`: opływ oderwany, ważny w całym zakresie (płaska płyta).
## Panel przechodzi na gałąź oderwaną po przekroczeniu `stall_alpha_deg`
## i wraca dopiero poniżej `reattach_alpha_deg` (histereza).
##
## Tablice to pary (kąt w stopniach, wartość) posortowane rosnąco po kącie,
## interpolowane liniowo. Celowo nie `Curve` — ma zakres 0..1 i nie
## przenosi się do C#/C++.
class_name AirfoilData
extends SimData

@export var id: StringName = &""
## Wartości współczynników są już "3D" (nachylenie krzywej nośności
## skrzydła o skończonym wydłużeniu), opór indukowany liczy panel osobno.
@export var attached_alpha_deg: PackedFloat32Array = PackedFloat32Array()
@export var attached_cl: PackedFloat32Array = PackedFloat32Array()
@export var attached_cd: PackedFloat32Array = PackedFloat32Array()
@export var attached_cm: PackedFloat32Array = PackedFloat32Array()
@export var separated_alpha_deg: PackedFloat32Array = PackedFloat32Array()
@export var separated_cl: PackedFloat32Array = PackedFloat32Array()
@export var separated_cd: PackedFloat32Array = PackedFloat32Array()
@export var separated_cm: PackedFloat32Array = PackedFloat32Array()
## Kąt przeciągnięcia dla dodatnich i ujemnych kątów (wartość bezwzględna).
@export var stall_alpha_deg: float = 15.0
@export var negative_stall_alpha_deg: float = 12.0
## Kąt ponownego przylgnięcia opływu (mniejszy niż przeciągnięcia).
@export var reattach_alpha_deg: float = 10.0
## Stała czasowa oderwania/przylgnięcia w długościach cięciwy przebytych
## przez powietrze (t = k * c / V). Wygładza przejście między gałęziami.
@export var separation_lag_chords: float = 4.0


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	var label: String = _label()
	_check_table(errors, label, "attached", attached_alpha_deg, [attached_cl, attached_cd, attached_cm])
	_check_table(errors, label, "separated", separated_alpha_deg, [separated_cl, separated_cd, separated_cm])
	if separated_alpha_deg.size() > 0:
		if separated_alpha_deg[0] > -180.0 or separated_alpha_deg[separated_alpha_deg.size() - 1] < 180.0:
			errors.append("%s: gałąź 'separated' musi pokrywać -180..180°" % label)
	if attached_alpha_deg.size() > 0:
		if attached_alpha_deg[0] > -negative_stall_alpha_deg or attached_alpha_deg[attached_alpha_deg.size() - 1] < stall_alpha_deg:
			errors.append("%s: gałąź 'attached' musi pokrywać zakres do kątów przeciągnięcia" % label)
	if reattach_alpha_deg >= stall_alpha_deg:
		errors.append("%s: reattach_alpha_deg musi być mniejszy niż stall_alpha_deg (histereza)" % label)
	return errors


static func _check_table(errors: PackedStringArray, label: String, name: String, alpha: PackedFloat32Array, columns: Array) -> void:
	if alpha.size() < 2:
		errors.append("%s: tablica '%s' ma mniej niż 2 punkty" % [label, name])
		return
	for col: PackedFloat32Array in columns:
		if col.size() != alpha.size():
			errors.append("%s: kolumny tablicy '%s' mają różne długości" % [label, name])
			return
	for i: int in range(1, alpha.size()):
		if alpha[i] <= alpha[i - 1]:
			errors.append("%s: kąty tablicy '%s' nie rosną w punkcie %d" % [label, name, i])
			return
