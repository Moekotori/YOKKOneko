extends RefCounted
## Only runs on first show or duplication. Never relocate a saved placement.
const Profiles := preload("res://app/hud_profiles.gd")
const GAP := Vector2(22, 18)
var _size: Vector2
var _boxes: Dictionary
var _lanes: Rect2
var _inset: Rect2

func _init(canvas: Vector2, boxes: Dictionary, inset: Rect2) -> void:
	_size = canvas
	_boxes = boxes
	_lanes = boxes[Profiles.AREA]
	_inset = inset

func _overlap(rect: Rect2) -> float:
	var covered := 0.0
	for id: String in _boxes:
		var weight := 0.25 if id == Profiles.AREA else 1.0
		covered += rect.intersection(_boxes[id]).get_area() * weight
	return covered

func _columns() -> Array[Rect2]:
	if _inset.has_area():
		return [_inset.grow(-24)]
	return [Rect2(0, 0, _lanes.position.x, _size.y).grow(-24),
		Rect2(_lanes.end.x, 0, _size.x - _lanes.end.x, _size.y).grow(-24)]

func _fit(source: Rect2, copy: bool) -> Vector2:
	var center := source.get_center()
	var half := source.size * 0.5
	var best := center
	var cost := INF
	if copy:
		# Prefer a sibling in the same column. Keep the scale even when
		# there isn't a completely free spot for another full-width gauge.
		for direction: Vector2 in [Vector2.DOWN, Vector2.UP, Vector2.RIGHT, Vector2.LEFT]:
			var at := (center + direction * (source.size + GAP)).clamp(half, _size - half)
			if at.distance_to(center) < 6:
				continue
			var overlap := _overlap(Rect2(at - half, source.size))
			if overlap == 0:
				return at / _size
			if overlap < cost:
				cost = overlap
				best = at
	for column in _columns():
		if column.size.x < source.size.x or column.size.y < source.size.y:
			continue
		var low := column.position + half
		var high := column.end - half
		var nearest := center.clamp(low, high)
		var rows := [nearest.y, low.y, high.y]
		for box: Rect2 in _boxes.values():
			rows.append(clampf(box.position.y - half.y - GAP.y, low.y, high.y))
			rows.append(clampf(box.end.y + half.y + GAP.y, low.y, high.y))
		for x: float in [nearest.x, low.x, high.x]:
			for y: float in rows:
				var point := Vector2(x, y)
				if copy and center.distance_to(point) < 6:
					continue
				var overlap := _overlap(Rect2(point - half, source.size))
				if overlap < cost or (overlap == cost and center.distance_squared_to(point) < center.distance_squared_to(best)):
					cost = overlap
					best = point
	return best / _size

func copy_center(source: Rect2) -> Vector2:
	return _fit(source, true)

func initial(id: String, source: Rect2) -> Dictionary:
	if id == "Image":
		# Reserve a square before an imported image's aspect ratio is known.
		source = Rect2(source.get_center() - Vector2(160, 160), Vector2(320, 320))
	if not _inset.has_area() and _overlap(source) == 0:
		return {}
	var width := 0.0
	for column in _columns():
		width = maxf(width, column.size.x)
	var scale := clampi(floori(100 * width / source.size.x), Profiles.min_scale(id), 100)
	var extent := source.size * scale / 100.0
	var rect := Rect2(source.get_center() - extent * 0.5, extent)
	var item := {"center": _fit(rect, false)}
	if scale < 100:
		item.scale = scale
	return item
