extends Control

const UI := preload("res://pages/song_select/palette.gd")
const MINT := Color("74deef")
@export var embedded := false
@export var early_color := MINT
@export var late_color := UI.PINK

var histogram := PackedInt32Array()
var curve := PackedFloat64Array()
var accent := MINT
var percentage := true

func _ready() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	size_flags_horizontal = SIZE_EXPAND_FILL
	if not embedded:
		custom_minimum_size.y = 153

func _draw() -> void:
	var font := get_theme_font("body", "Song")
	var pad := 0.0 if embedded else 19.0
	var w := size.x - 2.0 * pad
	var top := 0.0 if embedded else 13.0
	var floor_y := size.y - 34.0
	var height := floor_y - top
	if not embedded:
		draw_style_box(UI.panel(Color("101324c0"), 14), Rect2(Vector2.ZERO, size))
	for i in 4:
		var y := floor_y - height * i / 3.0
		draw_line(Vector2(pad, y), Vector2(size.x - pad, y), Color("cfdaff1a"), 1.0)
	if not histogram.is_empty():
		var step := w / histogram.size()
		var peak := 1.0
		for hits in histogram:
			peak = maxf(peak, hits)
		for i in histogram.size():
			var h := height * histogram[i] / peak
			if h <= 0:
				continue
			var color := early_color if i < 20 else (late_color if i > 20 else UI.LIGHT)
			draw_rect(Rect2(pad + step * i + 1, floor_y - h, maxf(1.0,step - 2), h), color)
		for i in 5:
			var label := ["−100 ms", "−50", "0", "+50", "+100 ms"][i] as String
			var center := lerpf(0.5 * step, w - 0.5 * step, i / 4.0)
			var x := clampf(center - 51, 0, w - 102)
			draw_string(font, Vector2(pad + x, size.y - 9), label,
				HORIZONTAL_ALIGNMENT_LEFT if i == 0 else (HORIZONTAL_ALIGNMENT_RIGHT if i == 4 else HORIZONTAL_ALIGNMENT_CENTER),
				102, 16, UI.MUTED)
	elif not curve.is_empty():
		var low := curve[0]
		var high := curve[0]
		for value in curve:
			low = minf(low, value)
			high = maxf(high, value)
		low = maxf(0, low - 0.015)
		high = 1.0 if percentage else high + 0.02
		var points := PackedVector2Array()
		for i in curve.size():
			var p := (curve[i] - low) / maxf(0.001, high - low)
			points.append(Vector2(pad + w * i / maxi(curve.size() - 1, 1), floor_y - p * height))
		if points.size() >= 2:
			draw_polyline(points, Color(accent,0.13), 9.0, true)
			draw_polyline(points, accent, 3.0, true)
		draw_circle(points[-1], 5, accent, true, -1, true)
		for i in 2:
			var value := curve[0 if i == 0 else -1]
			var text := "%.2f%%" % (value * 100.0) if percentage else "%.2f" % value
			draw_string(font, Vector2(pad, size.y - 9), text, HORIZONTAL_ALIGNMENT_LEFT if i == 0 else HORIZONTAL_ALIGNMENT_RIGHT, w, 16, UI.MUTED)
	else:
		draw_string(font, Vector2(pad, size.y/2), tr("studio.empty"), HORIZONTAL_ALIGNMENT_CENTER, w, 18, UI.MUTED)
