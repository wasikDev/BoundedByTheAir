## Komora bombowa B-17F: drzwi (napęd elektryczny, ok. 7 s na pełny ruch),
## ładunek na stojakach i zrzut. Czysta logika bez grafiki (tę robi
## nodes/bombbay/bomb_bay.gd).
##
## Zasady jak w B-17 (AN 01-20EF-1, uproszczone):
##  * bomby schodzą tylko przy w pełni otwartych drzwiach (blokada
##    zrzutu na wyłącznikach krańcowych drzwi),
##  * zrzut kolejno ("train"): z obu stojaków na zmianę, od dołu do góry,
##    przód przed tyłem, w odstępach INTERVAL_S,
##  * salwa awaryjna (dźwignia salvo): otwiera drzwi, jeśli zamknięte,
##    i zrzuca wszystko naraz, gdy tylko się otworzą,
##  * zawleczka zabezpieczająca (drut uzbrajający z czerwoną zawieszką):
##    bomba zrzucona z zawleczką spada nieuzbrojona ("safe").
class_name BombBayState
extends RefCounted

signal bomb_released(index: int, armed: bool)

const DOOR_TIME_S: float = 7.0
const INTERVAL_S: float = 0.35
const BOMB_MASS_KG: float = 500.0 * 0.45359237

class Bomb:
	extends RefCounted
	var name: StringName
	## "L"/"R", poziom od dołu (0..levels-1), kolumna 0 = przód, 1 = tył.
	var side: String
	var level: int
	var column: int
	## Liczba poziomów na stojaku (Rev7: 3, komora R81: 2).
	var levels: int = 3
	var safety_pin: bool = true
	var released: bool = false

	func _init(p_name: StringName) -> void:
		name = p_name
		var s: String = String(p_name).trim_prefix("Bomb_")
		side = s.substr(0, 1)
		level = int(s.substr(1, 1))
		column = int(s.substr(2, 1))

	func title() -> String:
		return "Bomba 500 lb, stojak %s, %s, %s" % [
			"lewy" if side == "L" else "prawy",
			(["dół", "góra"] if levels == 2 else ["dół", "środek", "góra"])[clampi(level, 0, levels - 1)],
			"przód" if column == 0 else "tył"]


var bombs: Array[Bomb] = []
## 0 = zamknięte, 1 = otwarte.
var doors: float = 0.0
## Kierunek napędu drzwi: +1 otwieranie, -1 zamykanie, 0 stoi.
var door_motor: int = 0
## Obroty silnika drzwi 0..1 z instalacji elektrycznej (bez prądu drzwi
## stoją); 1 = bez instalacji (testy, samolot bez systems).
var door_drive: float = 1.0
var salvo_armed: bool = false
var train_active: bool = false
var _train_timer: float = 0.0


func _init(names: PackedStringArray = PackedStringArray()) -> void:
	var top: int = 0
	for n: String in names:
		bombs.append(Bomb.new(StringName(n)))
		top = maxi(top, bombs[-1].level)
	for b: Bomb in bombs:
		b.levels = clampi(top + 1, 1, 3)


func doors_open() -> bool:
	return doors >= 0.999


func doors_closed() -> bool:
	return doors <= 0.001


## Przełącznik drzwi: true = otwieraj, false = zamykaj.
func command_doors(open: bool) -> void:
	door_motor = 1 if open else -1
	if not open:
		salvo_armed = false
		train_active = false


func toggle_doors() -> void:
	command_doors(door_motor <= 0 and not doors_open())


func remaining() -> int:
	var n: int = 0
	for b: Bomb in bombs:
		n += 0 if b.released else 1
	return n


## Kolejność zrzutu: od dołu, przód przed tyłem, lewy/prawy na zmianę.
func release_order() -> Array[int]:
	var order: Array[int] = []
	for i: int in bombs.size():
		order.append(i)
	order.sort_custom(func(a: int, b: int) -> bool:
		var ba: Bomb = bombs[a]
		var bb: Bomb = bombs[b]
		if ba.level != bb.level:
			return ba.level < bb.level
		if ba.column != bb.column:
			return ba.column < bb.column
		return ba.side < bb.side)
	return order


## Zrzuca następną bombę; -1, gdy drzwi nie są otwarte albo stojaki puste.
func release_next() -> int:
	if not doors_open():
		return -1
	for i: int in release_order():
		if not bombs[i].released:
			_release(i)
			return i
	return -1


## Zrzut wybranej bomby (ręczne zwolnienie zaczepu w komorze).
func release(index: int) -> bool:
	if not doors_open() or index < 0 or index >= bombs.size() or bombs[index].released:
		return false
	_release(index)
	return true


## Zrzut kolejny wszystkich bomb (przycisk bombardiera / dźwignia w komorze).
func start_train() -> bool:
	if not doors_open() or remaining() == 0:
		return false
	train_active = true
	_train_timer = 0.0
	return true


## Salwa awaryjna: otwiera drzwi i zrzuca wszystko, gdy są otwarte.
func salvo() -> void:
	command_doors(true)
	salvo_armed = true


func toggle_pin(index: int) -> void:
	if index >= 0 and index < bombs.size() and not bombs[index].released:
		bombs[index].safety_pin = not bombs[index].safety_pin


func step(dt: float) -> void:
	if door_motor != 0:
		doors = clampf(doors + door_motor * door_drive * dt / DOOR_TIME_S, 0.0, 1.0)
		if (door_motor > 0 and doors >= 1.0) or (door_motor < 0 and doors <= 0.0):
			door_motor = 0
	if salvo_armed and doors_open():
		salvo_armed = false
		train_active = false
		for i: int in release_order():
			if not bombs[i].released:
				_release(i)
	if train_active:
		_train_timer -= dt
		if _train_timer <= 0.0:
			_train_timer += INTERVAL_S
			if release_next() < 0:
				train_active = false


func _release(index: int) -> void:
	bombs[index].released = true
	bomb_released.emit(index, not bombs[index].safety_pin)


func door_text() -> String:
	if doors_open():
		return "otwarte"
	if doors_closed():
		return "zamknięte"
	return ("otwierają się" if door_motor > 0 else ("zamykają się" if door_motor < 0 else "w połowie")) + " (%d%%)" % roundi(doors * 100.0)
