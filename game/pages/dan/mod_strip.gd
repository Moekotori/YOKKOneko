extends Control

signal mod_requested(code: String)
const UI := preload("res://pages/song_select/palette.gd")
const Bar := preload("res://pages/song_select/bar_button.gd")
var _codes := PackedStringArray()
var _speed: Button
var _speed_request := "DT"

func _draw() -> void:
	draw_line(Vector2(0, 24), Vector2(0, 47), Bar.DIVIDER)

func _mod_button(code: String) -> Button:
	var button := Button.new()
	button.text = code
	button.focus_mode = FOCUS_NONE
	button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	button.toggle_mode = true
	button.custom_minimum_size.x = 56
	button.add_theme_font_override("font", Bar.TYPE)
	button.add_theme_font_size_override("font_size", 17)
	button.add_theme_color_override("font_color", Bar.TOOL)
	button.add_theme_color_override("font_hover_color", Color.WHITE)
	button.add_theme_stylebox_override("normal", UI.panel(Color("ffffff0d"), 5))
	button.add_theme_stylebox_override("hover", UI.panel(Color("ffffff1d"), 5))
	for state in ["pressed", "hover_pressed"]:
		button.add_theme_stylebox_override(state, UI.panel(Color("66d9e924"), 5))
		button.add_theme_color_override("font_" + state + "_color", Bar.ACCENT)
	return button

func present(state: Dictionary) -> void:
	if _codes != state.allowed:
		_codes = state.allowed
		_speed = null
		for child in $Buttons.get_children():
			child.free()
		var cycle := "DT" in _codes and "NC" in _codes
		for code in _codes:
			if cycle and code == "NC":
				continue
			var button := _mod_button(code)
			if cycle and code == "DT":
				_speed = button
				button.pressed.connect(func(): mod_requested.emit(_speed_request))
			else:
				button.tooltip_text = tr("mods." + code)
				button.pressed.connect(mod_requested.emit.bind(code))
			$Buttons.add_child(button)
	if _speed:
		_show_speed(state.active)
	for button: Button in $Buttons.get_children():
		button.set_pressed_no_signal(button.text in state.active)
	$Rate.set_caption(UI.adjustment_value(state.rate) + "×")
	tooltip_text = tr("dan.excluded") % state.excluded if state.excluded else tr("dan.locked")

func _show_speed(active: PackedStringArray) -> void:
	# The bridge replaces DT when NC is requested, then toggles NC off on the next click.
	var nightcore := "NC" in active
	var enabled := nightcore or "DT" in active
	_speed.text = "NC" if nightcore else "DT"
	_speed_request = "NC" if enabled else "DT"
	var current := tr("mods." + _speed.text) if enabled else tr("keys.axis_off")
	var next := tr("keys.axis_off") if nightcore else tr("mods." + _speed_request)
	_speed.tooltip_text = current + "  →  " + next
	_speed.accessibility_name = _speed.tooltip_text
