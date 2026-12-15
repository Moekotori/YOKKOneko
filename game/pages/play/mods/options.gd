extends VBoxContainer

signal changed(name: String, value: float)
signal rerolled
const Glyphs := preload("res://pages/play/mods/glyphs.gd")
const Switch := preload("res://pages/play/mods/switch.gd")
var _fields := {}
var _slider: HSlider
var _slider_key := ""

func display(options: Array, reroll: bool) -> void:
	_fields.clear()
	_slider = null
	for child in get_children():
		remove_child(child)
		child.queue_free()
	for option in options:
		var row := HBoxContainer.new()
		row.custom_minimum_size.y = 50
		row.add_theme_constant_override("separation", 6)
		add_child(row)
		var title := Label.new()
		title.text = "mods." + option.name
		title.add_theme_font_size_override("font_size", 22)
		title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		row.add_child(title)
		var key: String = option.name
		if option.step == 0:
			var toggle := Switch.new()
			row.add_child(toggle)
			toggle.toggled.connect(func(on: bool) -> void: changed.emit(key, float(on)))
			_fields[key] = toggle
		else:
			_number(row, key)
			if options.size() <= 2 and key != "seed":
				_slider_key = key
				_slider = HSlider.new()
				_slider.custom_minimum_size.y = 42
				add_child(_slider)
				_slider.value_changed.connect(func(v: float) -> void: changed.emit(key, v))
	if reroll:
		var button := Button.new()
		button.text = "mods.reroll"
		button.custom_minimum_size.y = 58
		button.pressed.connect(rerolled.emit)
		add_child(button)
	sync(options)

func _number(row: HBoxContainer, key: String) -> void:
	var minus := _step_button(40)
	var plus := _step_button(39)
	var entry := LineEdit.new()
	entry.alignment = HORIZONTAL_ALIGNMENT_CENTER
	entry.custom_minimum_size.x = 192 if key == "seed" else 100
	entry.add_theme_font_size_override("font_size", 22)
	entry.select_all_on_focus = true
	entry.virtual_keyboard_type = LineEdit.KEYBOARD_TYPE_NUMBER_DECIMAL
	row.add_child(minus)
	row.add_child(entry)
	row.add_child(plus)
	_fields[key] = entry
	minus.pressed.connect(_step.bind(key, -1))
	plus.pressed.connect(_step.bind(key, 1))
	entry.text_submitted.connect(func(_text: String) -> void: entry.release_focus())
	entry.focus_exited.connect(_commit.bind(key, entry))

func _step_button(index: int) -> Button:
	var button := Button.new()
	button.icon = Glyphs.icon(index)
	button.expand_icon = true
	button.icon_alignment = HORIZONTAL_ALIGNMENT_CENTER
	button.add_theme_constant_override("icon_max_width", 24)
	button.custom_minimum_size = Vector2(44, 48)
	button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	return button

func _step(key: String, direction: int) -> void:
	var option: Dictionary = _fields[key].get_meta("option")
	changed.emit(key, option.value + direction * option.step)

func _commit(key: String, entry: LineEdit) -> void:
	if _fields.get(key) != entry:
		return
	var option: Dictionary = entry.get_meta("option")
	var text := entry.text.strip_edges().replace(",", ".")
	if text.is_valid_float() and is_finite(text.to_float()):
		changed.emit(key, text.to_float())
	else:
		entry.text = _format(option)

func _format(option: Dictionary) -> String:
	return "%d" % roundi(option.value) if option.step == 1 else ("%.1f" % option.value if option.step == 0.1 else "%.2f" % option.value)

# The other ramp endpoint and the DA overrides can change without rebuilding focused controls.
func sync(options: Array) -> void:
	for option in options:
		var control: Control = _fields[option.name]
		if control is Button:
			control.set_pressed_no_signal(option.value > 0)
			control.queue_redraw()
		elif control is LineEdit:
			control.set_meta("option", option)
			control.text = _format(option)
			if _slider and _slider_key == option.name:
				_slider.set_block_signals(true)
				_slider.max_value = option.max
				_slider.min_value = option.min
				_slider.step = option.step
				_slider.value = option.value
				_slider.set_block_signals(false)
