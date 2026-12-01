## Narzędzie: ile przelotów Fw 190 A-6 potrzeba do zestrzelenia B-17
## (FighterPassSim, bez sceny). Wynik: średnia, mediana, rozkład przyczyn,
## celność. Uruchomienie:
##   godot --headless --path . -s res://tools/sim_fighter_passes.gd
## RUNS=<n> w środowisku (domyślnie 20).
extends SceneTree


func _initialize() -> void:
	var runs: int = int(OS.get_environment("RUNS")) if OS.get_environment("RUNS") != "" else 20
	var results: Array[int] = []
	var reasons: Dictionary = {}
	var fired: int = 0
	var hit: int = 0
	var hit20: int = 0
	var passes_total: int = 0
	var wounded: int = 0
	var killed: int = 0
	var t0: int = Time.get_ticks_msec()
	for i: int in runs:
		var s: FighterPassSim = FighterPassSim.new(1000 + i * 7919)
		var n: int = s.run()
		results.append(n)
		var why: String = s.survival.downed_reason()
		why = "przetrwał" if why == "" else why.get_slice(":", 0)
		reasons[why] = int(reasons.get(why, 0)) + 1
		fired += s.rounds_fired
		hit += s.rounds_hit
		hit20 += s.hits_20mm
		passes_total += s.passes_done
		var cas: Vector2i = s.crew_casualties()
		wounded += cas.x
		killed += cas.y
		print("przebieg %2d: przeloty=%2d trafienia=%3d (20 mm %3d) ranni=%d zabici=%d przyczyna=%s" % [i, n, s.rounds_hit, s.hits_20mm, cas.x, cas.y, s.survival.downed_reason()])
	results.sort()
	var sum: float = 0.0
	for n: int in results:
		sum += n
	print("ŚREDNIO przelotów do zestrzelenia: %.1f, mediana %d, min %d, max %d" % [sum / runs, results[runs / 2], results[0], results[runs - 1]])
	print("zestrzelony w 1. przelocie: %d / %d" % [results.count(1), runs])
	print("celność: %.1f%% (%d / %d), trafień na przelot %.1f, w tym 20 mm %.1f; 20 mm na zestrzelenie %.1f" % [
		100.0 * hit / maxf(fired, 1), hit, fired, float(hit) / passes_total, float(hit20) / passes_total, float(hit20) / runs])
	print("przyczyny: ", reasons)
	print("załoga na walkę: ranni %.1f, zabici %.1f (z 10)" % [float(wounded) / runs, float(killed) / runs])
	print("czas: %d ms" % (Time.get_ticks_msec() - t0))
	quit()
