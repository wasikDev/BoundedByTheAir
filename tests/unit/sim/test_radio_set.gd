## Radiostacja radiooperatora: zasilanie, częstotliwości odbiornika
## i nadajnika, blokada zespołów strojenia, rezonans anteny na mierniku.
extends GdUnitTestSuite


func _on(r: RadioSet) -> void:
	for id: StringName in [&"sw_dynamotor", &"sw_receiver", &"sw_liaison"]:
		r.set_value(id, 1.0)
	r.set_value(&"tx_power", 1.0)


func test_needs_dynamotor_for_receiver_and_transmitter() -> void:
	var r: RadioSet = RadioSet.new()
	r.set_value(&"sw_receiver", 1.0)
	r.set_value(&"sw_liaison", 1.0)
	r.set_value(&"tx_power", 1.0)
	assert_bool(r.receiver_on()).is_false()
	assert_bool(r.transmitter_on()).is_false()
	r.set_value(&"sw_dynamotor", 1.0)
	assert_bool(r.receiver_on()).is_true()
	assert_bool(r.transmitter_on()).is_true()


func test_receiver_frequency_from_band_and_dial() -> void:
	var r: RadioSet = RadioSet.new()
	r.set_value(&"rx_band", 2.0)  # 3.5-6 Mc
	r.set_value(&"rx_tune", 0.5)
	assert_float(r.rx_frequency_kc()).is_equal_approx(4750.0, 0.1)
	# Przełącznik zakresu: tylko całe położenia w granicach.
	r.set_value(&"rx_band", 9.0)
	assert_float(r.value(&"rx_band")).is_equal(5.0)
	r.nudge(&"rx_band", 1)
	assert_float(r.value(&"rx_band")).is_equal(5.0)


func test_tuning_unit_locked_until_released() -> void:
	var r: RadioSet = RadioSet.new()
	var f0: float = r.tu_frequency_kc(1)
	assert_bool(r.set_value(&"tu_tune_1", 1.0)).is_false()
	assert_float(r.tu_frequency_kc(1)).is_equal(f0)
	r.set_value(&"tu_lock_1", 0.0)
	assert_bool(r.set_value(&"tu_tune_1", 1.0)).is_true()
	assert_float(r.tu_frequency_kc(1)).is_equal_approx(4500.0, 0.1)
	r.set_value(&"tx_channel", 1.0)
	assert_float(r.tx_frequency_kc()).is_equal_approx(4500.0, 0.1)


func test_antenna_current_peaks_at_resonance_and_needs_key_on_cw() -> void:
	var r: RadioSet = RadioSet.new()
	_on(r)
	r.set_value(&"tx_channel", 1.0)  # TU-6-B, gałka 0.5 = 3750 kc
	r.set_value(&"ant_select", 1.0)  # wypuszczana: najlepsza poniżej 5 Mc
	var f: float = r.tx_frequency_kc()
	r.set_value(&"ant_tune", (f - RadioSet.ANT_MIN_KC) / (RadioSet.ANT_MAX_KC - RadioSet.ANT_MIN_KC))
	assert_float(r.antenna_current_a()).is_equal(0.0)  # CW: bez klucza nie nadaje
	r.set_value(&"key", 1.0)
	var at_res: float = r.antenna_current_a()
	assert_float(at_res).is_equal_approx(RadioSet.MAX_ANT_AMPS, 0.01)
	var ma_res: float = r.pa_plate_ma()
	r.set_value(&"ant_tune", r.value(&"ant_tune") + 0.1)
	assert_float(r.antenna_current_a()).is_less(0.2 * at_res)
	# Prąd anodowy spada w rezonansie ("dip").
	assert_float(r.pa_plate_ma()).is_greater(ma_res)


func test_value_text_for_hint() -> void:
	var r: RadioSet = RadioSet.new()
	r.set_value(&"rx_band", 1.0)
	r.set_value(&"rx_tune", 0.0)
	assert_str(r.value_text(r.control(&"rx_tune"))).is_equal("1500 kc")
	assert_str(r.value_text(r.control(&"tu_lock_0"))).is_equal("ZABLOKOWANE")
	assert_str(r.value_text(r.control(&"rx_band"))).is_equal("1,5-3,5 Mc")
