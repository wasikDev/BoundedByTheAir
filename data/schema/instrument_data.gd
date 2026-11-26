## Przyrząd wskazówkowy w kokpicie. `reading` to klucz odczytu z
## FlightInstruments (np. "ias_mph", "rpm/0"). Tarcza leży w płaszczyźnie
## prostopadłej do `facing` (kierunek, w którym patrzy tarcza).
##
## SWEEP: min..max -> kąt angle_min..angle_max (stopnie, 0 = góra, + w prawo).
## WRAP: wskazówki obiegowe, jedna na wpis `per_rev` (wartość na obrót).
## ATTITUDE: sztuczny horyzont (źródła "pitch_deg" i "bank_deg").
## TURN: zakrętomierz i kulka ("turn_rate" i "slip").
## LAMP: lampka świeci, gdy wartość > 0.5.
class_name InstrumentData
extends SimData

enum Style { SWEEP, WRAP, ATTITUDE, TURN, LAMP }

@export var name: StringName = &""
@export var title: String = ""
@export var style: Style = Style.SWEEP
@export var reading: StringName = &""
@export var position: Vector3 = Vector3.ZERO
@export var facing: Vector3 = Vector3.BACK
@export var radius_m: float = 0.045
@export var min_value: float = 0.0
@export var max_value: float = 1.0
@export var angle_min_deg: float = -135.0
@export var angle_max_deg: float = 135.0
@export var per_rev: PackedFloat32Array = PackedFloat32Array()
## Opisane wartości na tarczy.
@export var labels: PackedFloat32Array = PackedFloat32Array()
## WRAP: własne opisy tarczy rozłożone równo po obwodzie (np. godziny
## zegara, róża kompasu); puste = cyfry 0-9 jak na wysokościomierzu.
@export var dial_texts: PackedStringArray = PackedStringArray()
## Zakres czerwony (ograniczenie) w jednostkach przyrządu; puste = brak.
@export var red_from: float = NAN
@export var color: Color = Color(0.1, 0.9, 0.2)
## Własna obudowa (pierścień i śruby), gdy model kokpitu nie ma tu tarczy.
@export var bezel: bool = false
## Model przyrządu (GLB z kompletu detali R75: obudowa, tarcza z nadrukiem,
## szkło i ruchome węzły "<id>__main_hand", "__short_hand", "__pointer",
## "__bearing_pointer", "__compass_card", "__horizon_card"). Pusty = tarcza
## rysowana z `labels`. Zakres min/max i kąty muszą odpowiadać nadrukowi.
@export var model_path: String = ""


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	if reading == &"":
		errors.append("%s/%s: brak reading" % [_label(), name])
	if style == Style.WRAP and per_rev.is_empty():
		errors.append("%s/%s: WRAP wymaga per_rev" % [_label(), name])
	return errors
