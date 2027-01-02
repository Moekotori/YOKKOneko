extends Control
## Each column keeps its place in the take. Scale to the accepted taps
## and mark off-scale outliers without truncating their signed values.

const Ruler := preload("res://pages/play/offset/ruler.gd")
var _samples: Dictionary
var _result: Dictionary
var _beats := 0

func display(samples: Dictionary, result: Dictionary, beats: int) -> void:
	_samples = samples.duplicate()
	_result = result
	_beats = beats
	queue_redraw()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED:
		queue_redraw()

func _draw() -> void:
	if _samples.is_empty():
		return
	var bound := 20
	for i: int in _samples:
		if not _result.stable or _result.accepted & (1 << i):
			bound = maxi(bound, ceili((absi(_samples[i]) + 2) / 10.0) * 10)
	var left := 98.0
	var stride := (size.x - left) / _beats
	var axis := 98.0
	var scale_ms := 70.0 / bound
	var caption := get_theme_color("font_color", "Caption")
	var font := get_theme_default_font()
	for sign_ms in range(-1, 2):
		var y := axis - sign_ms * 70.0
		var tone := Ruler.tone(sign_ms)
		var label := tr("offset.late") if sign_ms > 0 else tr("offset.early")
		draw_string(font, Vector2(0, y + 6), ("%s  %+d" % [label, sign_ms * bound]) if sign_ms else "0 ms",
				HORIZONTAL_ALIGNMENT_LEFT, left - 4, 17, tone)
		draw_line(Vector2(left, y), Vector2(size.x, y), Color(caption, 0.4 if not sign_ms else 0.14), 1.5, true)
	if _result.stable:
		var y: float = axis - _result.offset * scale_ms
		draw_dashed_line(Vector2(left, y), Vector2(size.x, y), Ruler.ACCENT, 2, 7)
	for i in _beats:
		var x := left + (i + 0.5) * stride
		var recorded := _samples.has(i)
		var ms: int = _samples.get(i, 0)
		var accepted := bool(_result.accepted & (1 << i))
		var tone := Ruler.tone(ms) if accepted else Color(caption, 0.65)
		var value := ("%+d" % ms if ms else "0") if recorded else "–"
		draw_string(Ruler.DIGITS, Vector2(x - stride * 0.5, 217), value,
				HORIZONTAL_ALIGNMENT_CENTER, stride, 18, tone)
		if not recorded:
			continue
		var at := Vector2(x, axis - clampi(ms, -bound, bound) * scale_ms)
		draw_line(Vector2(x, axis), at, Color(tone, 0.5), 4, true)
		if accepted:
			draw_circle(at, 7, tone, true, -1, true)
		else:
			draw_circle(at, 6, tone, false, 2.5, true)
			if absi(ms) > bound:
				var edge := at + Vector2.UP * signi(ms) * 16.0
				draw_line(edge, edge + Vector2(-5, signi(ms) * 5), tone, 2, true)
				draw_line(edge, edge + Vector2(5, signi(ms) * 5), tone, 2, true)
