extends Button
## The download count stays separate so a long translation cannot displace the filters.

const UI := preload("res://pages/song_select/palette.gd")

func _ready() -> void:
	focus_mode = FOCUS_NONE
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	toggle_mode = true
	add_theme_font_override("font", get_theme_font("strong", "Song"))
	add_theme_font_size_override("font_size", 20)
	var rest := UI.panel(Color("15142c88"), 23, Color("ffd4e538"))
	var hover := UI.panel(Color("563450"), 23, Color("ffb5d282"))
	var opened := UI.panel(Color("6a3353"), 23, UI.PINK)
	for style in [rest, hover, opened]:
		style.content_margin_left = 47
		style.content_margin_right = 69
	add_theme_stylebox_override("normal", rest)
	add_theme_stylebox_override("hover", hover)
	add_theme_stylebox_override("pressed", opened)
	add_theme_stylebox_override("hover_pressed", opened)
	add_theme_color_override("font_color", UI.LIGHT)
	add_theme_color_override("font_pressed_color", UI.PINK)
	add_theme_color_override("font_hover_pressed_color", UI.PINK)
	$Count.add_theme_stylebox_override("normal", UI.panel(UI.PINK, 13))
	$Count.add_theme_color_override("font_color", UI.INK)

func set_count(count: int) -> void:
	$Count.text = str(count)
	accessibility_description = $Count.text

func _draw() -> void:
	UI.icon(self, "download", Vector2(25, size.y * 0.5), 20, UI.PINK)
