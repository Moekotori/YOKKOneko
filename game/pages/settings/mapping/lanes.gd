extends Control
## A fixed reading line with two dimmer preview rows. Only input changes the board.

const BLUE := Color("96cbff")
const MINT := Color("60f3e0")
const PINK := Color("ff86ad")
const ERROR := Color("ff676e")
const COLORS := [BLUE, MINT, BLUE, PINK, BLUE, MINT, BLUE]
var captions := PackedStringArray()
var _hints := true
var _rows := [0, 0, 0]
var _held := 0
var _wrong := 0

func lane_at(point: Vector2) -> int:
	var local := get_global_transform_with_canvas().affine_inverse() * point
	return floori(local.x * 7 / size.x) if Rect2(Vector2.ZERO, size).has_point(local) else -1

func show_keys(enabled: bool) -> void:
	_hints = enabled
	queue_redraw()

func present(current: int, following: int, last: int, held: int, wrong: int) -> void:
	_rows = [current, following, last]
	_held = held
	_wrong = wrong
	queue_redraw()

func _draw() -> void:
	var w := size.x / 7.0
	var line := size.y - 96
	var font := get_theme_font("font", "KeyCap")
	for i in 7:
		var x := w * i
		var bit := 1 << i
		var accent: Color = COLORS[i]
		var tint := ERROR if _wrong & bit else accent
		var down := (_held & bit) != 0
		draw_rect(Rect2(x + 1, 0, w - 2, size.y), Color("192e50") if i % 2 else Color("122344"))
		if down or _wrong & bit:
			draw_rect(Rect2(x + 1, 0, w - 2, line), Color(tint, 0.2))
		for row in 3:
			if (_rows[row] & bit) == 0:
				continue
			var y := line - 34 - row * (line - 74) / 2
			var alpha := 1.0 if row == 0 else (0.40 if row == 1 else 0.19)
			draw_rect(Rect2(x + 6, y, w - 12, 28), Color(accent, alpha))
			draw_rect(Rect2(x + 6, y, w - 12, 5), Color(Color.WHITE, alpha))
		draw_rect(Rect2(x + 5, line + 12, w - 10, 72), Color(tint, 1.0 if down else 0.19))
		draw_rect(Rect2(x + 5, line + 80, w - 10, 4), tint)
		if _hints and i < captions.size():
			var caption := captions[i]
			var px := 28
			while px > 13 and font.get_string_size(caption, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x > w - 16:
				px -= 1
			draw_string(font, Vector2(x + 6, line + 46 + px * 0.35), caption,
				HORIZONTAL_ALIGNMENT_CENTER, w - 12, px, Color("122344") if down else Color.WHITE)
		if _wrong & bit:
			draw_line(Vector2(x + w / 2 - 9, line - 67), Vector2(x + w / 2 + 9, line - 49), ERROR, 5, true)
			draw_line(Vector2(x + w / 2 + 9, line - 67), Vector2(x + w / 2 - 9, line - 49), ERROR, 5, true)
	draw_line(Vector2(0, line), Vector2(size.x, line), Color.WHITE, 4)
