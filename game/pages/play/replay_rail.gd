extends HSlider
## Each bar counts recorded presses in an equal interval of chart time.
const UI := preload("res://pages/song_select/palette.gd")
var _inputs := PackedByteArray()
var _paused := 0.0

func _ready() -> void:
	focus_entered.connect(queue_redraw)
	focus_exited.connect(queue_redraw)
	value_changed.connect(func(_value: float) -> void: queue_redraw())

func show_inputs(counts: PackedByteArray, paused_ms: int) -> void:
	_inputs = counts
	_paused = paused_ms / max_value
	queue_redraw()

func _draw() -> void:
	var inset := get_theme_icon("grabber").get_width() * 0.5
	var width := size.x - 2 * inset
	var bottom := size.y - 14
	var position_x := inset + width * ratio
	var original := inset + width * _paused
	var stride := width / maxi(1, _inputs.size())
	for i in _inputs.size():
		var x := inset + (i + 0.5) * stride
		var height := (bottom - 17) * _inputs[i] / 255.0
		if height > 0.0:
			var tint := UI.PINK if x < position_x else Color("8188b3")
			draw_line(Vector2(x, bottom - 8), Vector2(x, bottom - 8 - height), tint, maxf(1, stride - 2), true)
	draw_line(Vector2(inset, bottom), Vector2(size.x - inset, bottom), Color("424663"), 4, true)
	draw_line(Vector2(inset, bottom), Vector2(position_x, bottom), UI.PINK, 4, true)
	if absf(original - position_x) > 9:
		draw_circle(Vector2(original, bottom), 4, UI.MUTED, true, -1, true)
	draw_line(Vector2(position_x, 6), Vector2(position_x, bottom), UI.LIGHT, 2, true)
	var handle := Vector2(position_x, bottom)
	if has_focus():
		draw_circle(handle, 13, Color(UI.PINK, 0.25), true, -1, true)
	draw_circle(handle, 7.5, UI.LIGHT, true, -1, true)
