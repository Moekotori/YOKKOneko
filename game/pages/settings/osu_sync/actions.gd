extends GridContainer
const Keys := preload("res://app/shortcuts.gd")

func populate(bindings: Dictionary) -> void:
	for child in get_children():
		remove_child(child)
		child.queue_free()
	for id: String in bindings:
		var line := HBoxContainer.new()
		line.size_flags_horizontal = SIZE_EXPAND_FILL
		add_child(line)
		var label := Label.new()
		label.size_flags_horizontal = SIZE_EXPAND_FILL
		label.theme_type_variation = &"Caption"
		label.text = "keys." + id
		label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		line.add_child(label)
		var key := Label.new()
		key.auto_translate_mode = AUTO_TRANSLATE_MODE_DISABLED
		key.theme_type_variation = &"Caption"
		key.add_theme_color_override("font_color", get_theme_color("font_color", "Link"))
		key.custom_minimum_size.x = 132
		key.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		key.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		key.text = Keys.caption_list(bindings[id]) if bindings[id][0] else "?"
		line.add_child(key)
