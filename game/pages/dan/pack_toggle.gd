extends Button
## The download count stays separate so a long translation cannot displace the filters.

const UI := preload("res://pages/song_select/palette.gd")
const Filter := preload("res://pages/song_select/filter_button.gd")

func _ready() -> void:
	focus_mode = FOCUS_NONE
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	toggle_mode = true
	add_theme_font_override("font", get_theme_font("strong", "Song"))
	add_theme_font_size_override("font_size", 20)
	var rest := Filter.face(Color.TRANSPARENT)
	var hover := Filter.face(Color("ffffff14"))
	var opened := Filter.face(Color("ff82aa22"))
	for style in [rest, hover, opened]:
		style.content_margin_left = 49
		style.content_margin_right = 74
	add_theme_stylebox_override("normal", rest)
	add_theme_stylebox_override("hover", hover)
	add_theme_stylebox_override("pressed", opened)
	add_theme_stylebox_override("hover_pressed", opened)
	add_theme_color_override("font_color", UI.LIGHT)
	add_theme_color_override("font_pressed_color", UI.PINK)
	add_theme_color_override("font_hover_pressed_color", UI.PINK)
	$Count.add_theme_stylebox_override("normal", Filter.face(UI.PINK))
	$Count.add_theme_color_override("font_color", UI.INK)

func set_count(count: int) -> void:
	$Count.text = str(count)
	accessibility_description = $Count.text

func _draw() -> void:
	UI.icon(self, "download", Vector2(24, size.y * 0.5), 22, UI.PINK)

func _has_point(point: Vector2) -> bool:
	return Rect2(Vector2.ZERO, size).has_point(Filter.face_point(point, size.y))
