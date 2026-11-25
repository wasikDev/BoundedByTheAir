## Zabezpieczenie obwodu: bezpiecznik topikowy albo wyłącznik automatyczny.
## Model cieplny I²t: ciepło rośnie o ((I/In)² − 1)·dt powyżej prądu
## znamionowego i przepala/wyzwala przy `i2t_factor` (domyślnie 3: przy
## 2× In ok. 1 s, przy 10× In ok. 30 ms).
class_name DcProtectionData
extends Resource

@export var rating_a: float = 0.0
@export var i2t_factor: float = 3.0
## true = wyłącznik (reset przyciskiem), false = bezpiecznik (wymiana).
@export var resettable: bool = false
