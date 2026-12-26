extends Control
## A tap/hold split is meaningful only when the catalog reported both counts.
const UI := preload("res://pages/song_select/palette.gd")
const TAPS := Color("86dcff")
const HOLDS := Color("ff9bc3")
var _taps := 0
var _holds := 0
var _slide: Tween
var _ratio := 0.0:
	set(value):
		_ratio = value
		queue_redraw()

func present(map: Dictionary, motion: bool) -> void:
	if _slide:
		_slide.kill()
	var total := int(map.get("notes", 0))
	_holds = int(map.get("holds", -1))
	var changing := visible
	visible = total > 0 and _holds >= 0 and _holds <= total
	if not visible:
		return
	_taps = total - _holds
	var target := float(_holds) / total
	accessibility_name = "%s %d    %s %d    %.1f%%" % [tr("download.taps"), _taps, tr("download.holds"), _holds, target * 100.0]
	if changing and motion:
		_slide = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_slide.tween_property(self, "_ratio", target, 0.2)
	else:
		_ratio = target
	queue_redraw()

func _draw() -> void:
	var total := _taps + _holds
	if total <= 0:
		return
	var left := 54.0
	var right := size.x - 14
	var font := get_theme_font("strong", "Song")
	var tap_text := "%s   %d" % [tr("download.taps"), _taps]
	var hold_text := "%s   %d    ·    %.1f%%" % [tr("download.holds"), _holds, 100.0 * _holds / total]
	var hold_x := right - font.get_string_size(hold_text, HORIZONTAL_ALIGNMENT_LEFT, -1, 20).x
	UI.icon(self, "note", Vector2(left + 11, 29), 23, TAPS)
	UI.icon(self, "hold", Vector2(hold_x - 21, 29), 24, HOLDS)
	draw_string(font, Vector2(left + 33, 36), tap_text, HORIZONTAL_ALIGNMENT_LEFT, -1, 20, TAPS)
	draw_string(font, Vector2(hold_x, 36), hold_text, HORIZONTAL_ALIGNMENT_LEFT, -1, 20, HOLDS)
	var joint := lerpf(right, left, _ratio)
	var split := minf(4.0, minf(joint - left, right - joint) * 0.5)
	if joint > left:
		_segment(left, joint - split, TAPS)
	if joint < right:
		_segment(joint + split, right, HOLDS)

func _segment(start: float, end: float, color: Color) -> void:
	draw_colored_polygon(PackedVector2Array([Vector2(start, 63), Vector2(end, 63),
		Vector2(end + 3, 55), Vector2(start + 3, 55)]), color)
