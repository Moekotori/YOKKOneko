extends RefCounted
## Fit the preset to the current skin once. The result is ordinary editable
## positions and sizes, including when both columns must share one side.
var _canvas: Vector2
var _left: Vector2
var _right: Vector2
var _top := 0.0
var _span := 1.0

func _init(canvas: Vector2, stage: Rect2) -> void:
	_canvas = canvas
	var left := maxf(0.0, stage.position.x)
	var right := maxf(0.0, canvas.x - stage.end.x)
	var start := 0.0
	var end := canvas.x
	if left < 365 and right > 650:
		start = stage.end.x
		left = right * 0.52
		right -= left
	elif right < 365 and left > 650:
		end = stage.position.x
		right = left * 0.48
		left -= right
	var margin := clampf(left * 0.105, 14, 70)
	_left = Vector2(start + margin, maxf(1, left - margin * 1.6))
	margin = clampf(right * 0.105, 14, 70)
	_right = Vector2(end - margin, maxf(1, right - margin * 1.6))

func _place(width: float, y: float, scale := 100, style := "", right := false) -> Dictionary:
	var column := _right if right else _left
	var zoom := clampi(floori(100.0 * column.y / width), 50, scale)
	var x := column.x + (-1 if right else 1) * width * zoom / 200.0
	var result := {"visible": true, "center": Vector2(x / _canvas.x, _top + _span * y)}
	if zoom != 100:
		result.scale = zoom
	if style:
		result.style = style
	return result

func training(field: Control) -> Dictionary:
	var inset: Rect2 = field.HudInsetBounds()
	if inset.has_area():
		_monitor_columns(inset)
	var zoom := 80 if inset.has_area() else 100
	return {
		"Difference": {"visible": false}, "Track": _place(468, 0.118, zoom),
		"DanMeter": _place(496, 0.266, mini(zoom, 88)),
		"Target": _place(404, 0.254, zoom, "glass", true),
		"Run": _place(404, 0.440, zoom, "glass", true),
		"Curve": _place(440, 0.795, zoom, "glass", true),
		"Bias": _place(440, 0.424, zoom, "glass"),
		"Load": _place(440, 0.670, zoom, "glass"), "Keys": _place(400, 0.804, zoom)
	}

func build(field: Control) -> Dictionary:
	var inset: Rect2 = field.HudInsetBounds()
	if inset.has_area():
		return _monitor(inset)
	var result := {
		"Track": _place(468, 0.108),
		"Text": _place(688, 0.213, 72, "glass"),
		"Grades": _place(290, 0.415, 93),
		"Flow": _place(400, 0.726, 100, "glass"),
		"Keys": _place(400, 0.865),
		"PP": _place(215, 0.446, 100, "stripe", true),
		"UR": _place(215, 0.518, 100, "glass", true),
		"CPS": _place(215, 0.590, 100, "neon", true),
		"Clock": _place(274, 0.916, 100, "", true),
		"Percent": _place(182, 0.813, 100, "", true)
	}
	result.Text.template = "{Keys}K    /    {BPM} BPM    ·    ×{Rate}"
	if not field.HudUsesArtwork("Health"):
		result.Health = _place(340, 0.028)
	if _right.x < _canvas.x - 75 or _right.y < 420:
		if not field.HudUsesArtwork("Score"):
			result.Score = _place(248, 0.05, 100, "", true)
			if not field.HudUsesArtwork("Accuracy"):
				result.Accuracy = _place(132, 0.086, 100, "", true)
		result.Difference = _place(333, 0.312, 100, "", true)
	return result

func _monitor_columns(inset: Rect2) -> void:
	# A deck may own both header and footer. Leave its score, BPM, time
	# and progress intact and put the optional readouts inside the window.
	var gap := minf(44, inset.size.x * 0.04)
	var width := inset.size.x * 0.5 - gap * 1.4
	_left = Vector2(inset.position.x + gap, width)
	_right = Vector2(inset.end.x - gap, width)
	_top = inset.position.y / _canvas.y
	_span = inset.size.y / _canvas.y

func _monitor(inset: Rect2) -> Dictionary:
	_monitor_columns(inset)
	var compact := inset.size.x < 850
	var result := {
		"Track": _place(468, 0.104, 90),
		"Flow": _place(400, 0.726, 88, "glass"),
		"Keys": _place(400, 0.919, 88),
		"Difference": _place(333, 0.15, 82, "", true),
		"PP": _place(215, 0.356, 94, "stripe", true),
		"UR": _place(215, 0.476, 94, "glass", true),
		"CPS": _place(215, 0.596, 94, "neon", true),
		"Clock": _place(274, 0.912, 90, "", true),
		"Percent": _place(182, 0.799, 90, "", true)
	}
	result.Grades = _place(290, 0.418, 64 if compact else 74)
	if not compact:
		result.Text = _place(688, 0.218, 63, "glass")
		result.Text.template = "{Keys}K    /    {BPM} BPM    ·    ×{Rate}"
	return result
