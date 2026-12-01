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
	r.set_value(&"tu_coupling_1", r.best_coupling(1))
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


## Strojony nadajnik z kluczem na zespole TU `unit` (antena w rezonansie).
func _tuned_tx(unit: int) -> RadioSet:
	var r: RadioSet = RadioSet.new()
	_on(r)
	r.set_value(&"tx_channel", float(unit))
	r.set_value(&"ant_select", 1.0)
	var f: float = r.tx_frequency_kc()
	r.set_value(&"ant_tune", (f - RadioSet.ANT_MIN_KC) / (RadioSet.ANT_MAX_KC - RadioSet.ANT_MIN_KC))
	r.set_value(&"key", 1.0)
	return r


func test_antenna_coupling_switch_changes_antenna_current() -> void:
	for unit: int in 4:
		var r: RadioSet = _tuned_tx(unit)
		var best: int = r.best_coupling(unit)
		var key: StringName = StringName("tu_coupling_%d" % unit)
		r.set_value(key, best)
		var peak: float = r.antenna_current_a()
		r.set_value(key, best + 1 if best < 3 else best - 1)
		assert_float(r.antenna_current_a()).override_failure_message("TU %d" % unit).is_less(0.8 * peak)
		# Sprzężenie innego zespołu nie zmienia nadawania na tym.
		r.set_value(key, best)
		r.set_value(StringName("tu_coupling_%d" % ((unit + 1) % 4)), 3.0)
		assert_float(r.antenna_current_a()).is_equal_approx(peak, 1e-6)
	# TU-9 nie ma przełącznika sprzężenia.
	assert_int(RadioSet.new().best_coupling(4)).is_equal(-1)


## Odbiornik dostrojony do stacji `i` z RX_STATIONS.
func _tuned_rx(i: int) -> RadioSet:
	var r: RadioSet = RadioSet.new()
	_on(r)
	var f: float = float(RadioSet.RX_STATIONS[i][1])
	for b: int in RadioSet.RX_BANDS.size():
		var band: Array = RadioSet.RX_BANDS[b]
		if f >= float(band[0]) and f <= float(band[1]):
			r.set_value(&"rx_band", b)
			r.set_value(&"rx_tune", inverse_lerp(float(band[0]), float(band[1]), f))
	return r


func test_receiver_hears_station_only_when_tuned() -> void:
	var r: RadioSet = _tuned_rx(1)
	assert_int(r.rx_station()).is_equal(1)
	assert_float(r.rx_signal()).is_greater(0.5)
	r.set_value(&"rx_tune", r.value(&"rx_tune") + 0.05)
	assert_int(r.rx_station()).is_equal(-1)
	r.set_value(&"sw_receiver", 0.0)
	assert_float(r.rx_signal()).is_equal(0.0)


func test_bfo_makes_telegraphy_audible_and_volume_scales_it() -> void:
	var r: RadioSet = _tuned_rx(1)  # CW
	r.set_value(&"rx_bfo", 0.0)
	assert_float(float(r.rx_audio().tone)).is_equal(0.0)
	r.set_value(&"rx_bfo", 1.0)
	var loud: float = float(r.rx_audio().tone)
	assert_float(loud).is_greater(0.2)
	r.set_value(&"rx_volume", 0.2)
	assert_float(float(r.rx_audio().tone)).is_less(0.5 * loud)
	r.set_value(&"rx_volume", 0.0)
	var a: Dictionary = r.rx_audio()
	assert_float(float(a.tone) + float(a.noise)).is_equal(0.0)


func test_avc_evens_out_weak_stations_and_quiets_noise() -> void:
	var r: RadioSet = _tuned_rx(3)  # słaba stacja meteo
	r.set_value(&"rx_bfo", 1.0)
	r.set_value(&"rx_avc", 1.0)
	var with_avc: Dictionary = r.rx_audio()
	r.set_value(&"rx_avc", 0.0)
	var without: Dictionary = r.rx_audio()
	assert_float(float(with_avc.tone)).is_greater(float(without.tone))
	assert_float(float(with_avc.noise)).is_less(float(without.noise))


func test_voice_station_without_bfo() -> void:
	var r: RadioSet = _tuned_rx(2)  # fonia
	r.set_value(&"rx_bfo", 0.0)
	var a: Dictionary = r.rx_audio()
	assert_float(float(a.voice)).is_greater(0.1)
	assert_float(float(a.tone)).is_equal(0.0)


func test_morse_keying() -> void:
	# "E" = kropka (1) + przerwa 7: klucz wciśnięty tylko na początku.
	var dot: float = 1.2 / 15.0
	assert_bool(RadioSet.morse_keyed("E", 0.5 * dot)).is_true()
	assert_bool(RadioSet.morse_keyed("E", 1.5 * dot)).is_false()
	assert_bool(RadioSet.morse_keyed("E", 8.5 * dot)).is_true()  # powtórzenie
	# "T" = kreska (3 kropki).
	assert_bool(RadioSet.morse_keyed("T", 2.5 * dot)).is_true()
	assert_bool(RadioSet.morse_keyed("", 0.1)).is_false()
