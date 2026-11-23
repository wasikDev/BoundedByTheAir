## Interpolacja dwuliniowa w tablicy 2D zapisanej wierszami:
## wartość(r, c) = data[r * cols.size() + c]. Poza zakresem: brzeg.
class_name Table2D
extends RefCounted


static func lookup(rows: PackedFloat32Array, cols: PackedFloat32Array, data: PackedFloat32Array, r: float, c: float) -> float:
	var ri: int = _index(rows, r)
	var ci: int = _index(cols, c)
	var tr: float = clampf((r - rows[ri]) / (rows[ri + 1] - rows[ri]), 0.0, 1.0)
	var tc: float = clampf((c - cols[ci]) / (cols[ci + 1] - cols[ci]), 0.0, 1.0)
	var n: int = cols.size()
	var a: float = lerpf(data[ri * n + ci], data[ri * n + ci + 1], tc)
	var b: float = lerpf(data[(ri + 1) * n + ci], data[(ri + 1) * n + ci + 1], tc)
	return lerpf(a, b, tr)


static func _index(xs: PackedFloat32Array, x: float) -> int:
	var lo: int = 0
	var hi: int = xs.size() - 1
	if x <= xs[0]:
		return 0
	if x >= xs[hi]:
		return hi - 1
	while hi - lo > 1:
		var mid: int = (lo + hi) >> 1
		if xs[mid] <= x:
			lo = mid
		else:
			hi = mid
	return lo
