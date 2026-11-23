## Interpolacja liniowa w tablicy (x rosnące). Poza zakresem: wartość brzegowa.
class_name Table1D
extends RefCounted


static func lookup(xs: PackedFloat32Array, ys: PackedFloat32Array, x: float) -> float:
	var n: int = xs.size()
	if x <= xs[0]:
		return ys[0]
	if x >= xs[n - 1]:
		return ys[n - 1]
	var lo: int = 0
	var hi: int = n - 1
	while hi - lo > 1:
		var mid: int = (lo + hi) >> 1
		if xs[mid] <= x:
			lo = mid
		else:
			hi = mid
	var t: float = (x - xs[lo]) / (xs[hi] - xs[lo])
	return lerpf(ys[lo], ys[hi], t)
