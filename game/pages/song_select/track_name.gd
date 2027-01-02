extends Label
## Fit song and difficulty names around a fixed centre line, sharing each font's glyph atlas.

@export var single_line_min := 19
@export var wrapped_size := 18
@export var wrapped_min := 16
@onready var _center := get_rect().get_center().y
var _available := 0.0

func fit(value: String, available: float) -> float:
	if text == value and _available == available:
		return size.x * scale.x
	_available = available
	lines_skipped = 0
	text = value
	var font := get_theme_font("font")
	var px := get_theme_font_size("font_size")
	var width := font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x + 4
	var factor := minf(1.0, available / width)
	var wrap := factor * px < single_line_min or "\n" in value
	autowrap_mode = TextServer.AUTOWRAP_WORD_SMART if wrap else TextServer.AUTOWRAP_OFF
	if wrap:
		# A whole word can move to the next line. Check the label's actual line breaks.
		for point in range(wrapped_size, wrapped_min - 1, -1):
			factor = float(point) / px
			size.x = floorf(available / factor)
			if get_line_count() <= max_lines_visible:
				break
	else:
		size.x = width
	scale = Vector2.ONE * factor
	# Wrapped, clipped labels report a minimum height of one pixel.
	size.y = get_line_height() * 2 + get_theme_constant("line_spacing") + 2 if wrap else get_minimum_size().y
	position.y = _center - size.y * factor * 0.5
	var overflow := get_line_count() > max_lines_visible
	tooltip_text = value if overflow else ""
	mouse_default_cursor_shape = CURSOR_POINTING_HAND if overflow else CURSOR_ARROW
	return size.x * factor

func _gui_input(event: InputEvent) -> void:
	if not (event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT):
		return
	var last_start := get_line_count() - max_lines_visible
	if last_start > 0:
		# Advance one line so the text under the previous ellipsis becomes readable.
		lines_skipped = lines_skipped + 1 if lines_skipped < last_start else 0
		accept_event()
