## Klapy (docs/AIRFRAME.md §5.3): silnik w środku, wał skrętny do śrub po
## obu stronach. HIST-TODO: B-17F — silnik w komorze bombowej/przy tylnym
## dźwigarze, korba awaryjna.
class_name FlapSystemData
extends Resource

@export var panels_left: PackedStringArray = PackedStringArray()
@export var panels_right: PackedStringArray = PackedStringArray()
@export var motor_position: Vector3 = Vector3(0.0, 0.0, 1.0)
## Wał skrętny L i P (od silnika do śrub) i śruby (jack) po stronach.
@export var tube_left: PackedVector3Array = PackedVector3Array()
@export var tube_right: PackedVector3Array = PackedVector3Array()
@export var jack_left: Vector3 = Vector3.ZERO
@export var jack_right: Vector3 = Vector3.ZERO
## Klapa z przeciętym wałem: ciśnienie dynamiczne [Pa], od którego
## strumień ją składa, i tempo składania [1/s].
@export var blowback_q_pa: float = 800.0
@export var blowback_rate: float = 0.25
