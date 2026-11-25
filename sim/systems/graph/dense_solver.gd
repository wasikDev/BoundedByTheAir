## Rozwiązywanie małych gęstych układów liniowych (eliminacja Gaussa z
## częściowym wyborem elementu głównego). Sieci instalacji mają kilka do
## kilkudziesięciu węzłów, więc gęsta macierz jest najtańsza w GDScripcie.
class_name DenseSolver
extends RefCounted


## a: macierz n×n wierszami, b: prawa strona. Nie modyfikuje argumentów.
static func solve(a_in: PackedFloat64Array, b_in: PackedFloat64Array, n: int) -> PackedFloat64Array:
	var a: PackedFloat64Array = a_in.duplicate()
	var b: PackedFloat64Array = b_in.duplicate()
	for col: int in n:
		var piv: int = col
		var best: float = absf(a[col * n + col])
		for r: int in range(col + 1, n):
			var v: float = absf(a[r * n + col])
			if v > best:
				best = v
				piv = r
		if best < 1e-300:
			continue
		if piv != col:
			for c: int in range(col, n):
				var t: float = a[col * n + c]
				a[col * n + c] = a[piv * n + c]
				a[piv * n + c] = t
			var tb: float = b[col]
			b[col] = b[piv]
			b[piv] = tb
		var inv: float = 1.0 / a[col * n + col]
		# Macierze sieci są rzadkie: aktualizuj tylko niezerowe kolumny
		# wiersza głównego (wypełnienie jest małe).
		var nz: PackedInt32Array = PackedInt32Array()
		var base: int = col * n
		for c: int in range(col, n):
			if a[base + c] != 0.0:
				nz.append(c)
		var bcol: float = b[col]
		for r: int in range(col + 1, n):
			var rb: int = r * n
			var f: float = a[rb + col] * inv
			if f == 0.0:
				continue
			for c: int in nz:
				a[rb + c] -= f * a[base + c]
			b[r] -= f * bcol
	var x: PackedFloat64Array = PackedFloat64Array()
	x.resize(n)
	for r: int in range(n - 1, -1, -1):
		var s: float = b[r]
		for c: int in range(r + 1, n):
			s -= a[r * n + c] * x[c]
		var d: float = a[r * n + r]
		x[r] = s / d if absf(d) > 1e-300 else 0.0
	return x
