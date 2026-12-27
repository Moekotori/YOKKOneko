extends Control

signal mod_requested(code: String)
const UI := preload("res://pages/song_select/palette.gd")
const Filter := preload("res://pages/song_select/filter_button.gd")
const Choice := preload("res://pages/dan/choice.gd")
var _codes := PackedStringArray()

func _draw() -> void:
	var slant := Vector2(-size.y * Filter.SLOPE, size.y)
	var edge := Vector2(size.x, 0)
	draw_colored_polygon(PackedVector2Array([Vector2.ZERO, edge, edge + slant, slant]), Color("23253ed9"))
	var divider := Vector2(size.x - 200, 0)
	draw_line(divider + slant * 0.24, divider + slant * 0.76, Color("53546d"), 2, true)

func present(state: Dictionary) -> void:
	if _codes != state.allowed:
		_codes = state.allowed
		for child in $Buttons.get_children():
			child.free()
		for code in _codes:
			var button := Choice.new()
			button.text = code
			button.tooltip_text = tr("mods." + code)
			button.custom_minimum_size.x = 61
			button.pressed.connect(mod_requested.emit.bind(code))
			$Buttons.add_child(button)
	for button: Button in $Buttons.get_children():
		button.set_pressed_no_signal(button.text in state.active)
	$Rate.set_caption(UI.adjustment_value(state.rate) + "×")
	tooltip_text = tr("dan.excluded") % state.excluded if state.excluded else tr("dan.locked")
