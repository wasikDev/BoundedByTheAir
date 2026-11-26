## Karty pomocy stanowisk: każda karta jest kompletna, każde stanowisko ma
## kartę i podkładkę, podkładkę da się wskazać celownikiem.
extends GdUnitTestSuite


func test_every_card_is_well_formed() -> void:
	for key: String in StationHelp.ORDER:
		var c: Dictionary = StationHelp.card(key)
		assert_bool(c.is_empty()).override_failure_message("brak karty " + key).is_false()
		assert_str(c["title"] as String).is_not_empty()
		assert_int((c["blocks"] as Array).size()).is_greater(0)
		for blk: Array in c["blocks"]:
			assert_str(blk[0] as String).is_not_empty()
			assert_int((blk[1] as Array).size()).is_greater(0)


func test_every_station_has_a_card_and_a_board() -> void:
	var origin: WorldOrigin = auto_free(WorldOrigin.new())
	add_child(origin)
	var ac: AircraftNode = AircraftNode.new()
	ac.aircraft_data = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	ac.sim_frozen = true
	origin.add_child(ac)
	var interior: InteriorData = ac.aircraft_data.interior
	for nm: String in interior.station_names:
		assert_bool(StationHelp.has_card(nm)).override_failure_message("brak karty stanowiska " + nm).is_true()
		var found: bool = false
		for b: HelpBoard in ac.help_boards:
			found = found or b.card_key == nm
		assert_bool(found).override_failure_message("brak podkładki " + nm).is_true()


func test_board_is_picked_by_crosshair() -> void:
	var b: HelpBoard = auto_free(HelpBoard.new())
	add_child(b)
	b.position = Vector3(0.0, 0.0, -1.0)
	b._build()
	assert_float(b.pick_distance(Vector3.ZERO, Vector3.FORWARD)).is_equal_approx(1.0, 0.01)
	assert_float(b.pick_distance(Vector3.ZERO, Vector3(0.5, 0.0, -1.0).normalized())).is_less(0.0)
	assert_float(b.pick_distance(Vector3(0.0, 0.0, -4.0), Vector3.FORWARD)).is_less(0.0)
