extends HBoxContainer

signal began
signal chosen(color: Variant)
signal ended

const TINTS := [Color("ff87b1"), Color("6dedcf"), Color("89caff"), Color("ffdb78")]
var _swatches: Array[Button] = []

func _ready() -> void:
	for color: Color in TINTS:
		var button := Button.new()
		button.custom_minimum_size = Vector2(42, 44)
		button.focus_mode = Control.FOCUS_NONE
		button.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
		button.tooltip_text = "#" + color.to_html(false).to_upper()
		button.accessibility_name = button.tooltip_text
		button.draw.connect(_swatch.bind(button, color))
		button.pressed.connect(_choose.bind(color))
		add_child(button)
		_swatches.append(button)
	move_child($Custom, -1)
	$Auto.pressed.connect(_choose.bind(null))
	var wheel := Control.new()
	wheel.mouse_filter = Control.MOUSE_FILTER_IGNORE
	$Custom.add_child(wheel)
	wheel.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	wheel.draw.connect(_wheel.bind(wheel))
	$Custom.get_popup().about_to_popup.connect(began.emit)
	$Custom.color_changed.connect(chosen.emit)
	$Custom.popup_closed.connect(ended.emit)

func _wheel(control: Control) -> void:
	var center := control.size / 2
	for i in 48:
		var start := TAU * i / 48
		control.draw_arc(center, 13, start, start + TAU / 46, 3, Color.from_hsv(i / 48.0, .57, 1), 5, true)
	control.draw_line(center - Vector2(6, 0), center + Vector2(6, 0), Color.WHITE, 2, true)
	control.draw_line(center - Vector2(0, 6), center + Vector2(0, 6), Color.WHITE, 2, true)

func is_open() -> bool:
	return $Custom.get_popup().visible

func _choose(color: Variant) -> void:
	began.emit()
	chosen.emit(color)
	ended.emit()

func _swatch(button: Button, color: Color) -> void:
	var center := button.size / 2
	button.draw_circle(center, 12, color, true, -1, true)
	if button.has_meta("chosen"):
		button.draw_circle(center, 16, Color.WHITE, false, 1.8, true)

func sync(color: Variant) -> void:
	$Auto.disabled = color == null
	if not is_open():
		$Custom.color = Color.WHITE if color == null else color
	for i in TINTS.size():
		var button := _swatches[i]
		var active: bool = color is Color and color.is_equal_approx(TINTS[i])
		if active == button.has_meta("chosen"):
			continue
		if active:
			button.set_meta("chosen", true)
		else:
			button.remove_meta("chosen")
		button.queue_redraw()
