extends VBoxContainer

signal changed(name: String, value: float)
signal rerolled
const Switch := preload("res://pages/play/mods/switch.gd")
var _fields := {}
var _sliders: Dictionary[String, HSlider] = {}

func display(options: Array, reroll: bool, speed_range: Vector2) -> void:
	_fields.clear()
	_sliders.clear()
	for child in get_children():
		remove_child(child)
		child.queue_free()
	var overrides := {}
	for option in options:
		var key: String = option.name
		if key.begins_with("set_"):
			overrides[key.trim_prefix("set_")] = key
	for option in options:
		var key: String = option.name
		if key.begins_with("set_"):
			continue
		var row := HBoxContainer.new()
		row.custom_minimum_size.y = 54
		row.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		row.add_theme_constant_override("separation", 6)
		add_child(row)
		var title := Label.new()
		title.text = "mods." + option.name
		title.add_theme_font_size_override("font_size", 20)
		title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		row.add_child(title)
		if option.step == 0:
			_switch(row, key)
			continue
		if overrides.has(key):
			_switch(row, overrides[key])
		_number(row, key)
		if key != "seed":
			var slider := HSlider.new()
			slider.custom_minimum_size.y = 42
			# Use the same scale for both ramp endpoints. The model keeps them ordered.
			if key in ["start", "end"]:
				slider.max_value = speed_range.y
				slider.min_value = speed_range.x
			slider.theme = preload("res://pages/settings/drawer.tres")
			slider.add_theme_stylebox_override("slider", get_theme_stylebox("slider", "HSlider"))
			slider.mouse_default_cursor_shape = CURSOR_POINTING_HAND
			add_child(slider)
			slider.value_changed.connect(func(v: float) -> void: changed.emit(key, v))
			_sliders[key] = slider
	if reroll:
		var button := Button.new()
		button.text = "mods.reroll"
		button.custom_minimum_size.y = 50
		button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		button.pressed.connect(rerolled.emit)
		add_child(button)
	sync(options)

func _switch(row: HBoxContainer, key: String) -> void:
	var toggle := Switch.new()
	toggle.tooltip_text = "mods." + key
	row.add_child(toggle)
	toggle.toggled.connect(func(on: bool) -> void: changed.emit(key, float(on)))
	_fields[key] = toggle

func _number(row: HBoxContainer, key: String) -> void:
	var minus := _step_button("−")
	var plus := _step_button("+")
	var entry := LineEdit.new()
	entry.alignment = HORIZONTAL_ALIGNMENT_CENTER
	entry.custom_minimum_size.x = 192 if key == "seed" else 88
	entry.add_theme_font_size_override("font_size", 20)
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

func _step_button(symbol: String) -> Button:
	var button := Button.new()
	button.text = symbol
	button.add_theme_font_size_override("font_size", 26)
	button.custom_minimum_size = Vector2(52, 48)
	button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	return button

func _step(key: String, direction: int) -> void:
	var option: Dictionary = _fields[key].get_meta("option")
	changed.emit(key, option.value + direction * option.step)

func _commit(key: String, entry: LineEdit) -> void:
	if _fields.get(key) != entry:
		return
	var option: Dictionary = entry.get_meta("option")
	if entry.text == _format(option):
		return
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
			if _sliders.has(option.name):
				var slider := _sliders[option.name]
				slider.set_block_signals(true)
				if option.name not in ["start", "end"]:
					slider.max_value = option.max
					slider.min_value = option.min
				slider.step = option.step
				slider.value = option.value
				slider.set_block_signals(false)
	for key in _sliders:
		var toggle: Button = _fields.get("set_" + key)
		if toggle:
			_sliders[key].modulate.a = 1.0 if toggle.button_pressed else 0.45
