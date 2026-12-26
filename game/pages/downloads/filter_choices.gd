extends HBoxContainer
## Single-selection text tabs used by the key and directory filters.
signal chosen(value: String)
const Style := preload("res://pages/downloads/style.gd")
const UI := preload("res://pages/song_select/palette.gd")
@export var underline := false
var _values: Array = []
var _normal := StyleBoxEmpty.new()
var _over := UI.panel(Color("ffffff0c"), 6)
var _selected := UI.panel(Color("ff91b526"), 6)
var _pressed := UI.panel(Color("ff91b535"), 6)

func configure(options: Dictionary, minimum: int) -> void:
	if _values == options.keys():
		return
	if underline:
		_selected = UI.panel(Color.TRANSPARENT, 0)
		_selected.border_width_bottom = 3
		_selected.border_color = Style.ACCENT
		_pressed = _selected
	for box in [_normal, _over, _selected, _pressed]:
		box.content_margin_left = 11
		box.content_margin_right = 11
	_values = options.keys()
	for old in get_children():
		remove_child(old)
		old.queue_free()
	for value: String in _values:
		var button := Button.new()
		button.text = options[value]
		button.toggle_mode = true
		button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		button.size_flags_vertical = SIZE_SHRINK_CENTER
		button.custom_minimum_size = Vector2(minimum, 42)
		button.add_theme_font_size_override("font_size", 21 if underline else 19)
		button.add_theme_stylebox_override("normal", _normal)
		button.add_theme_stylebox_override("disabled", _normal)
		button.add_theme_stylebox_override("hover", _over)
		button.add_theme_stylebox_override("pressed", _selected)
		button.add_theme_stylebox_override("hover_pressed", _pressed)
		button.add_theme_color_override("font_pressed_color", Style.ACCENT)
		button.pressed.connect(chosen.emit.bind(value))
		add_child(button)

func present(value: String, busy: bool) -> void:
	for button: Button in get_children():
		button.set_pressed_no_signal(_values[button.get_index()] == value)
		button.disabled = busy
