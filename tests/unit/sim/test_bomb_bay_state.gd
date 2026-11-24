## Komora bombowa: drzwi z napędem, blokada zrzutu przy niepełnym otwarciu,
## kolejność zrzutu, salwa awaryjna i zawleczki.
extends GdUnitTestSuite

const NAMES: PackedStringArray = ["Bomb_L00", "Bomb_L01", "Bomb_L10", "Bomb_L11", "Bomb_L20", "Bomb_L21",
		"Bomb_R00", "Bomb_R01", "Bomb_R10", "Bomb_R11", "Bomb_R20", "Bomb_R21"]


func _run(s: BombBayState, seconds: float) -> void:
	var t: float = 0.0
	while t < seconds:
		s.step(0.05)
		t += 0.05


func test_doors_take_time_and_block_release_until_fully_open() -> void:
	var s: BombBayState = BombBayState.new(NAMES)
	assert_bool(s.doors_closed()).is_true()
	assert_int(s.release_next()).is_equal(-1)
	s.command_doors(true)
	_run(s, BombBayState.DOOR_TIME_S * 0.5)
	assert_float(s.doors).is_between(0.4, 0.6)
	assert_int(s.release_next()).is_equal(-1)
	assert_bool(s.start_train()).is_false()
	_run(s, BombBayState.DOOR_TIME_S * 0.6)
	assert_bool(s.doors_open()).is_true()
	assert_int(s.door_motor).is_equal(0)
	assert_int(s.release_next()).is_not_equal(-1)
	assert_int(s.remaining()).is_equal(11)


func test_release_order_is_bottom_up_front_first_alternating_sides() -> void:
	var s: BombBayState = BombBayState.new(NAMES)
	var order: Array[String] = []
	for i: int in s.release_order():
		order.append(String(s.bombs[i].name))
	assert_array(order.slice(0, 4)).is_equal(["Bomb_L00", "Bomb_R00", "Bomb_L01", "Bomb_R01"])
	assert_str(order[11]).is_equal("Bomb_R21")


func test_train_drops_all_at_intervals() -> void:
	var s: BombBayState = BombBayState.new(NAMES)
	var dropped: Array[int] = []
	s.bomb_released.connect(func(i: int, _armed: bool) -> void: dropped.append(i))
	s.doors = 1.0
	assert_bool(s.start_train()).is_true()
	_run(s, BombBayState.INTERVAL_S * 3.5)
	assert_int(dropped.size()).is_between(3, 5)
	_run(s, BombBayState.INTERVAL_S * 12.0)
	assert_int(dropped.size()).is_equal(12)
	assert_bool(s.train_active).is_false()
	assert_int(s.remaining()).is_equal(0)


func test_salvo_opens_doors_then_drops_everything_at_once() -> void:
	var s: BombBayState = BombBayState.new(NAMES)
	var dropped: Array[int] = []
	s.bomb_released.connect(func(i: int, _armed: bool) -> void: dropped.append(i))
	s.salvo()
	_run(s, 1.0)
	assert_int(dropped.size()).is_equal(0)
	assert_int(s.door_motor).is_equal(1)
	_run(s, BombBayState.DOOR_TIME_S)
	assert_int(dropped.size()).is_equal(12)


func test_closing_doors_cancels_salvo_and_pin_decides_arming() -> void:
	var s: BombBayState = BombBayState.new(NAMES)
	s.salvo()
	s.command_doors(false)
	_run(s, BombBayState.DOOR_TIME_S + 1.0)
	assert_int(s.remaining()).is_equal(12)
	var armed: Array[bool] = []
	s.bomb_released.connect(func(_i: int, a: bool) -> void: armed.append(a))
	s.toggle_pin(0)  # wyjęta zawleczka L00
	s.doors = 1.0
	assert_bool(s.release(0)).is_true()
	assert_bool(s.release(0)).is_false()
	assert_bool(s.release(1)).is_true()
	assert_array(armed).is_equal([true, false])
