extends VBoxContainer
## Unlinked installations stay separate from saved sources.
signal mount(paths: PackedStringArray)

func searching() -> void:
	_clear()
	show()
	_label(_row(), "library.detecting")

func populate(locations: Array[Dictionary], enabled: bool) -> void:
	_clear()
	visible = enabled
	if not visible:
		return
	var heading := _row()
	if locations.is_empty():
		_label(heading, "library.none_found")
		return
	_label(heading, "library.found")
	var paths := PackedStringArray()
	for location in locations:
		paths.append(location.path)
		var line := _row()
		var client := _label(line, location.name)
		client.size_flags_horizontal = SIZE_SHRINK_BEGIN
		client.custom_minimum_size.x = 200
		client.tooltip_text = location.name
		client.mouse_filter = MOUSE_FILTER_PASS
		client.theme_type_variation = &"Heading"
		client.add_theme_font_size_override("font_size", 21)
		var folder := _label(line, location.target)
		folder.auto_translate_mode = AUTO_TRANSLATE_MODE_DISABLED
		folder.mouse_filter = MOUSE_FILTER_PASS
		folder.tooltip_text = location.target
		_button(line, "library.osu.mount", PackedStringArray([location.path]))
	if paths.size() > 1:
		_button(heading, "library.osu.all", paths)

func _clear() -> void:
	for child in get_children():
		remove_child(child)
		child.queue_free()

func _row() -> HBoxContainer:
	var line := HBoxContainer.new()
	line.custom_minimum_size.y = 54
	line.add_theme_constant_override("separation", 16)
	add_child(line)
	return line

func _label(line: HBoxContainer, caption: String) -> Label:
	var label := Label.new()
	label.theme_type_variation = &"Muted"
	label.text = caption
	label.size_flags_horizontal = SIZE_EXPAND_FILL
	label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	line.add_child(label)
	return label

func _button(line: HBoxContainer, caption: String, paths: PackedStringArray) -> void:
	var button := Button.new()
	button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	button.text = caption
	button.pressed.connect(mount.emit.bind(paths))
	line.add_child(button)
