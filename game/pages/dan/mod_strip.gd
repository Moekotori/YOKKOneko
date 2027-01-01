extends Control

signal mod_requested(code: String)
const UI := preload("res://pages/song_select/palette.gd")
const Filter := preload("res://pages/song_select/filter_button.gd")
const Choice := preload("res://pages/dan/choice.gd")
var _codes := PackedStringArray()
var _speed: Button
var _speed_request := "DT"

func _draw() -> void:
	var slant := Vector2(-size.y * Filter.SLOPE, size.y)
	var edge := Vector2(size.x, 0)
	draw_colored_polygon(PackedVector2Array([Vector2.ZERO, edge, edge + slant, slant]), Color("23253ed9"))
	var divider := Vector2(size.x - 200, 0)
	draw_line(divider + slant * 0.24, divider + slant * 0.76, Color("53546d"), 2, true)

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
			var button := Choice.new()
			button.text = code
			button.custom_minimum_size.x = 61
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
