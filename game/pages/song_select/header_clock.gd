extends Control
## Roll only the changed digits, keeping the colon and other digits fixed.

const DURATION := 0.24
const TRAVEL := 9.0
var _text := ""
var _previous := ""
var _progress := 1.0
var _reveal: Tween

func show_time(hour: int, minute: int, animate: bool) -> void:
	var next := "%02d:%02d" % [hour, minute]
	if next == _text:
		return
	settle()
	_previous = _text
	_text = next
	accessibility_name = next
	queue_redraw()
	if not animate or _previous.is_empty() or not is_visible_in_tree():
		return
	_progress = 0.0
	_reveal = create_tween().set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_IN_OUT)
	_reveal.tween_method(_advance, 0.0, 1.0, DURATION)
	_reveal.finished.connect(settle)

func settle() -> void:
	if _reveal:
		_reveal.kill()
		_reveal = null
		queue_redraw()

func _advance(progress: float) -> void:
	_progress = progress
	queue_redraw()

func _draw() -> void:
	if _text.is_empty():
		return
	var font := get_theme_font("font")
	var px := get_theme_font_size("font_size")
	var ink := get_theme_color("font_color")
	var digit := font.get_string_size("0", HORIZONTAL_ALIGNMENT_LEFT, -1, px).x
	var colon := font.get_string_size(":", HORIZONTAL_ALIGNMENT_LEFT, -1, px).x
	var pen := Vector2((size.x - 4 * digit - colon) * 0.5,
		(size.y + font.get_ascent(px) - font.get_descent(px)) * 0.5).round()
	for i in _text.length():
		var at := pen
		var tone := ink
		if _reveal and _previous[i] != _text[i]:
			# Give the outgoing digit a head start so the two glyphs stay distinct.
			var fade := smoothstep(0.25, 0.75, _progress)
			var old := pen + Vector2.UP * TRAVEL * minf(_progress / 0.65, 1.0)
			draw_string(font, old, _previous[i], HORIZONTAL_ALIGNMENT_LEFT, -1, px, Color(ink, ink.a * (1.0 - fade)))
			at += Vector2.DOWN * TRAVEL * minf((1.0 - _progress) / 0.65, 1.0)
			tone.a *= fade
		draw_string(font, at, _text[i], HORIZONTAL_ALIGNMENT_LEFT, -1, px, tone)
		pen.x += colon if i == 2 else digit
