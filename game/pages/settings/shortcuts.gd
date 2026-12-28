extends ColorRect

signal closed
const Profile := preload("res://app/shortcuts.gd")
const IssueText := preload("res://components/issue_text.gd")
var profile: Profile
var _closing := false
var _draft: Dictionary
var _source: String
var _buttons := {}
var _target := ""
var _index := 0
var _busy := false
var _reader: Node
var _notice := ""
var _imported: PackedStringArray

func _ready() -> void:
	if not profile:
		profile = Profile.new()
	_draft = profile.values.duplicate(true)
	%DeviceKeys.draft = profile.devices.duplicate(true)
	%DeviceKeys.edited.connect(_refresh)
	%DeviceKeys.detected.connect(_learn_external)
	%External.toggled.connect(_show_devices)
	_source = profile.source
	for mode: String in ["4K", "7K"]:
		var row := _row(%Lanes, mode)
		row.get_child(0).custom_minimum_size.x = 77
		row.get_child(0).size_flags_horizontal = SIZE_FILL
		row.get_child(0).theme_type_variation = &"SectionTitle"
		for i in _draft[mode].size():
			_key(row, mode, i)
		if mode == "4K":
			var label := Label.new()
			label.text = "keys.center_alt"
			label.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
			label.custom_minimum_size.x = 190
			row.add_child(label)
			_key(row, "center_alt", 0)
	%Mania.setup(_key)
	%Mania.switched.connect(func() -> void:
		_target = ""
		_refresh()
	)
	_group("keys.home", Profile.HOME_BINDINGS.filter(func(id): return id not in ["playback", "mute"]))
	_group("keys.selection", Profile.SELECT_BINDINGS.filter(func(id): return id not in Profile.HOME_BINDINGS))
	_group("keys.controls", ["playback", "mute", "pause", "retry", "slower", "faster", "skip"] + Profile.ROUND_EXTRA + Profile.REPLAY)
	for id in ["scratch", "dp_left", "dp_right", "9K"]:
		var row := _row(%Decks, "9K" if id == "9K" else "keys." + id)
		for i in _draft[id].size():
			_key(row, id, i)
			var button: Button = _buttons[id][i]
			button.custom_minimum_size.x = 79 if id == "9K" else 90
			if id == "scratch" or id == "dp_left" and i == 0 or id == "dp_right" and i == 7:
				button.set_meta("scratch", true)
	for caption in ["keys.axis_off", "X", "Y", "RX", "RY"]:
		%Axis.add_item(caption)
	%Axis.select(profile.scratch_axis + 1)
	%Axis.item_selected.connect(_refresh.unbind(1))
	%Automatic.sync(profile.auto_scratch)
	%Bms.toggled.connect(func(active: bool) -> void:
		_target = ""
		%Decks.visible = active
		%Groups.visible = not active
		$Card.switch_group(%Decks if active else %Groups)
		%Bms.text = "keys.controls" if active else "keys.bms"
		_refresh()
	)
	%Apply.pressed.connect(_apply)
	%Cancel.pressed.connect(_close)
	%Reset.pressed.connect(reset_keys)
	%Browse.pressed.connect(_browse)
	%Sync.pressed.connect(_sync)
	%AddBinding.toggled.connect(func(active: bool) -> void:
		_target = ""
		%AddBinding.theme_type_variation = &"Primary" if active else &"Link"
		_refresh()
	)
	$Profile.file_selected.connect(read_profile)
	%Sync.visible = OS.has_feature("windows")
	_refresh()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_refresh(_notice, _imported)

func _show_devices(active: bool) -> void:
	_target = ""
	%Guide.text = "keys.device_guide" if active else "keys.guide"
	%External.text = "keys.keyboard" if active else "HID  ·  MIDI"
	%External.theme_type_variation = &"Primary" if active else &"Link"
	%Bms.visible = not active
	%AddBinding.visible = not active
	%Sync.visible = not active and OS.has_feature("windows")
	%Lanes.visible = not active
	%Mania.visible = not active
	%Divider.visible = not active
	%Decks.visible = not active and %Bms.button_pressed
	%Groups.visible = not active and not %Bms.button_pressed
	%DeviceKeys.visible = active
	$Card.switch_group(%DeviceKeys if active else %Lanes)
	_refresh()

func _learn_external(kind: String) -> void:
	if not _target or _busy or _closing:
		return
	var id := _target
	%External.button_pressed = true
	%DeviceKeys.select(kind)
	%DeviceKeys.capture(id, _index)

func present(drawer: Control, motion: bool) -> void:
	%Automatic.motion_enabled = motion
	%DeviceKeys.motion_enabled = motion
	$Card.present(drawer, motion)

func _row(parent: Control, title: String) -> HBoxContainer:
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 9)
	parent.add_child(row)
	var label := Label.new()
	label.text = title
	label.size_flags_horizontal = SIZE_EXPAND_FILL
	row.add_child(label)
	return row

func _group(title: String, ids: Array) -> void:
	var column := VBoxContainer.new()
	column.size_flags_horizontal = SIZE_EXPAND_FILL
	column.add_theme_constant_override("separation", 10)
	%Groups.get_node("Columns").add_child(column)
	var label := Label.new()
	label.text = title
	label.theme_type_variation = &"SectionTitle"
	column.add_child(label)
	for id: String in ids:
		var row := _row(column, "keys." + id)
		row.get_child(0).autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		_key(row, id, 0)

func _key(row: Control, id: String, i: int) -> void:
	var button := Button.new()
	button.theme_type_variation = &"KeyCap"
	button.custom_minimum_size = Vector2(108, 51)
	button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	button.add_theme_font_size_override("font_size", 18)
	button.pressed.connect(_capture.bind(id, i))
	button.accessibility_name = id + " " + str(i + 1) if id.ends_with("K") else "keys." + id
	if id.ends_with("K"):
		button.size_flags_horizontal = SIZE_EXPAND_FILL
	row.add_child(button)
	if not _buttons.has(id):
		_buttons[id] = []
	_buttons[id].append(button)

func capture_binding(id: String, index: int) -> void:
	%Bms.button_pressed = id == "9K"
	%Mania.select(id)
	_capture(id, index)

func _capture(id: String, i: int) -> void:
	_target = "" if _target == id and _index == i else id
	_index = i
	_refresh()

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or $Profile.visible:
		return
	var pointer := event is InputEventMouseButton
	if pointer:
		if not _target or not event.pressed or event.canceled or event.device == InputEvent.DEVICE_ID_EMULATION:
			return
	elif not event is InputEventKey:
		return
	if %DeviceKeys.visible and %DeviceKeys.target:
		get_viewport().set_input_as_handled()
		if event.pressed and not event.echo:
			if event.keycode == KEY_ESCAPE:
				%DeviceKeys.cancel()
			elif event.keycode in [KEY_DELETE, KEY_BACKSPACE]:
				%DeviceKeys.clear_slot()
		return
	if not _target and (pointer or event.keycode != KEY_ESCAPE):
		return
	get_viewport().set_input_as_handled()
	if not event.pressed or event.is_echo():
		return
	var code := Profile.input_code(event)
	var adding: bool = %AddBinding.button_pressed and _target != "center_alt"
	if not pointer and event.keycode == KEY_ESCAPE:
		if not _target:
			_close()
			return
	elif adding and code == KEY_DELETE:
		Profile.Slots.remove_last(_draft, _target, _index, _target in Profile.BANKS)
	elif _target == "center_alt" and code in [KEY_DELETE, KEY_BACKSPACE]:
		_draft.center_alt[0] = KEY_NONE
	elif Profile.DEFAULTS[_target][0] == KEY_NONE and code == KEY_DELETE:
		_draft[_target] = [KEY_NONE]
	elif not pointer and Profile.physical(event) in [KEY_SHIFT, KEY_CTRL, KEY_ALT, KEY_META]:
		return
	elif event.get_modifiers_mask() != 0 and (_target in Profile.BANKS or _target == "center_alt"):
		%Status.text = "keys.single"
		return
	elif adding:
		Profile.Slots.append_key(_draft, _target, _index, _target in Profile.BANKS, code)
	else:
		var row: Array = _draft[_target]
		var other := row.find(code)
		if other >= 0:
			row[other] = row[_index]
		row[_index] = code
	_target = ""
	_refresh()

func _refresh(message := "", imported := PackedStringArray()) -> void:
	_notice = message
	_imported = imported
	var problem := Profile.conflict(_draft)
	var external: String = %DeviceKeys.problem(%Axis.selected - 1)
	%DeviceKeys.listen(%DeviceKeys.visible or _target in Profile.BANKS or _target in Profile.ROUND)
	for id: String in _buttons:
		for i in _buttons[id].size():
			var button: Button = _buttons[id][i]
			var active: bool = id == _target and i == _index
			button.disabled = _busy
			var codes: Array = _draft[id]
			if id in Profile.BANKS:
				codes = [codes[i]] + _draft.get(Profile.Slots.extra_id(id, i), [])
			var full := Profile.caption_list(codes)
			button.text = "…" if active else (full if full else "+")
			button.clip_text = true
			button.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
			button.tooltip_text = Profile.Devices.tooltip(full, %DeviceKeys.draft, id, i)
			var accessible := id if id.ends_with("K") else tr("keys." + id)
			if id in Profile.BANKS:
				accessible += " " + str(i + 1)
			button.accessibility_name = accessible + "  " + full
			button.add_theme_font_size_override("font_size", 14 if button.text.length() > 6 else 18)
			if active:
				button.theme_type_variation = &"KeyWaiting"
			elif problem == id:
				button.theme_type_variation = &"KeyConflict"
			elif _draft[id][i] != Profile.DEFAULTS[id][i] or codes.size() > 1:
				button.theme_type_variation = &"KeyChanged"
			else:
				button.theme_type_variation = &"ScratchKey" if button.has_meta("scratch") else &"KeyCap"
	%Apply.disabled = _busy or problem != "" or external != "" or _target != "" or %DeviceKeys.target != ""
	%External.disabled = _busy
	%AddBinding.disabled = _busy
	%Reset.disabled = _busy
	%Sync.disabled = _busy
	%Browse.disabled = _busy
	%Browse.visible = %Sync.visible and not _source.is_empty()
	%Sync.tooltip_text = _source if _source else "keys.choose"
	if message == "keys.imported":
		var names := PackedStringArray()
		for id in imported:
			names.append(id if id.ends_with("K") else tr("keys." + id))
		var separator := "、" if TranslationServer.get_locale().get_slice("_", 0) in ["zh", "ja"] else ", "
		%Status.text = tr(message) % (separator.join(names) if names.size() < 10 else tr("sync.action_count") % names.size())
	elif message:
		%Status.text = IssueText.render(message) if IssueText.dynamic(message) else message
	elif %DeviceKeys.visible:
		%Status.text = %DeviceKeys.hint()
	else:
		%Status.text = "keys.bms_hint" if %Decks.visible else "keys.hint"
	%Status.theme_type_variation = &"Warning" if problem or external else &"Caption"
	if problem:
		%Status.text = tr("keys.conflict") % (problem if problem.ends_with("K") else tr("keys." + problem))
	elif external and not %DeviceKeys.target:
		%Status.text = external
	if _target:
		%Status.text = "keys.capture_any" if _target in Profile.BANKS or _target in Profile.ROUND else "keys.capture"
		if _target == "center_alt":
			%Status.text = "keys.center_capture"
		elif Profile.DEFAULTS[_target][0] == KEY_NONE:
			%Status.text = "keys.optional_capture"
	if %AddBinding.visible and %AddBinding.button_pressed and not problem and not message and _target != "center_alt":
		%Status.text = "keys.add_hint"

func reset_keys() -> void:
	_target = ""
	_draft = Profile.DEFAULTS.duplicate(true)
	%DeviceKeys.reset()
	%Automatic.button_pressed = false
	%Axis.select(0)
	_refresh()

func _close() -> void:
	if _closing:
		return
	_closing = true
	%DeviceKeys.listen(false)
	set_process_input(false)
	$Card.process_mode = PROCESS_MODE_DISABLED
	await $Card.dismiss()
	hide()
	closed.emit()
	queue_free()

func _apply() -> void:
	if profile.apply(_draft, _source, Profile.FILE, %Automatic.button_pressed, %Axis.selected - 1, %DeviceKeys.draft):
		_close()
	else:
		_refresh("keys.save_error")

func _browse() -> void:
	_target = ""
	_refresh()
	if _source:
		$Profile.current_dir = _source.get_base_dir()
	$Profile.popup_centered_ratio(0.72)

func _sync() -> void:
	if _source:
		read_profile(_source)
	else:
		_browse()

func read_profile(path: String) -> void:
	if _busy or _closing or not %Sync.visible:
		return
	if not _reader:
		var reader := load("res://bridge/ShortcutImport.cs") as Script
		if not reader or not reader.can_instantiate():
			_refresh("keys.failed")
			return
		_reader = reader.new()
		add_child(_reader)
	_target = ""
	_busy = true
	_refresh("keys.loading")
	_reader.ReadProfile.call_deferred(path)
	var reply: Array = await _reader.Loaded
	_busy = false
	if reply[1]:
		_refresh(reply[1])
		return
	var rows: Dictionary = reply[0]
	var change := preload("res://app/osu_profile.gd").merge(_draft, rows)
	var imported := PackedStringArray(rows.keys().filter(func(id): return id not in change.skipped and ":" not in id))
	if change.count == 0:
		_refresh("keys.failed")
	else:
		_source = path
		_draft = change.draft
		_refresh("sync.conflicts" if change.skipped else "keys.imported", imported)
