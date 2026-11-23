## Scena startowa M0: szary samolot nad płaszczyzną i licznik zegara
## symulacji. Służy do sprawdzenia, że projekt się uruchamia i że krok
## fizyki to 120 Hz. Prawdziwy lot zaczyna się w M1.
extends Node3D

const AIRCRAFT_DATA_PATH: String = "res://data/aircraft/b17g/aircraft.tres"

var clock: SimClock = SimClock.new(Engine.physics_ticks_per_second)
var aircraft_data: AircraftData

@onready var _info: Label = %Info


func _ready() -> void:
	aircraft_data = load(AIRCRAFT_DATA_PATH) as AircraftData
	var errors: PackedStringArray = aircraft_data.validate()
	for e: String in errors:
		push_error(e)


func _physics_process(_delta: float) -> void:
	clock.advance()


func _process(_delta: float) -> void:
	if _info == null:
		return
	_info.text = "BoundedByTheAir — M0\n%s\nkrok symulacji: %d Hz, czas: %.2f s, tick: %d\nrho na 25 000 ft: %.4f kg/m³" % [
		aircraft_data.display_name,
		clock.rate_hz,
		clock.time(),
		clock.tick,
		ISA.density(Units.ft_to_m(25000.0)),
	]
