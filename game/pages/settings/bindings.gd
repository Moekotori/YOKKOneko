extends Control
## The preview reads the saved profile. Only the shortcut editor owns a draft.
signal edit_requested(id: String, index: int)
const Profile := preload("res://app/shortcuts.gd")
var _actions: Array = ["playback", "mute"] + Profile.ROUND

func _ready() -> void:
	for count in [4, 7, 9]:
		var row := _row(%Bindings, "%dK" % count)
		var label := row.get_child(0) as Label
		label.custom_minimum_size.x = 40
		label.theme_type_variation = &"LaneCount"
		for index in count:
			var key := _key(row, label.text, index)
			key.size_flags_horizontal = SIZE_EXPAND_FILL
	for id: String in _actions:
		var row := _row($Actions, "keys." + id)
		row.size_flags_horizontal = SIZE_EXPAND_FILL
		row.get_child(0).size_flags_horizontal = SIZE_EXPAND_FILL
		var key := _key(row, id, 0)
		key.custom_minimum_size.x = 100
		key.accessibility_name = "keys." + id

func _row(parent: Container, caption: String) -> HBoxContainer:
	var row := HBoxContainer.new()
	row.mouse_filter = MOUSE_FILTER_IGNORE
	row.size_flags_vertical = SIZE_EXPAND_FILL
	row.add_theme_constant_override("separation", 6)
	parent.add_child(row)
	var label := Label.new()
	label.text = caption
	row.add_child(label)
	return row

func _key(row: HBoxContainer, id: String, index: int) -> Button:
	var key := Button.new()
	key.auto_translate_mode = AUTO_TRANSLATE_MODE_DISABLED
	key.theme_type_variation = &"Binding"
	key.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	key.mouse_filter = MOUSE_FILTER_PASS
	# Tab goes straight to the full editor instead of traversing every key.
	key.focus_mode = FOCUS_CLICK
	key.pressed.connect(edit_requested.emit.bind(id, index))
	key.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	row.add_child(key)
	return key

func sync(profile: Profile) -> void:
	for row: HBoxContainer in %Bindings.get_children():
		var keys := profile.lanes(row.get_child_count() - 1)
		for i in keys.size():
			var key := row.get_child(i + 1) as Button
			_caption(key, profile.lane_caption(keys.size(), i, keys[i]), profile.devices, "%dK" % keys.size(), i)
			key.size_flags_stretch_ratio = 1.45 if key.text.length() > 3 else 1.0
			key.accessibility_name = "%dK  %d  %s" % [keys.size(), i + 1, key.text]
	for i in _actions.size():
		_caption($Actions.get_child(i).get_child(1), profile.label(_actions[i]), profile.devices, _actions[i], 0)

func _caption(key: Button, value: String, layers: Dictionary, id: String, index: int) -> void:
	key.text = value
	key.add_theme_font_size_override("font_size", 13 if value.length() > 3 else 17)
	key.tooltip_text = Profile.Devices.tooltip(value, layers, id, index)
