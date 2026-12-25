extends ColorRect

signal closed
const Profile := preload("res://app/shortcuts.gd")
var profile: Profile
var _draft: Dictionary
var _source: String
var _buttons := {}
var _target := ""
var _index := 0
var _busy := false
var _reader: Node

func _ready() -> void:
	if not profile:
		profile = Profile.new()
	_draft = profile.values.duplicate(true)
	_source = profile.source
	for mode: String in ["4K", "7K"]:
		var row := _row(%Lanes, mode)
		row.get_child(0).custom_minimum_size.x = 77
		row.get_child(0).size_flags_horizontal = SIZE_FILL
		row.get_child(0).theme_type_variation = &"SectionTitle"
		for i in _draft[mode].size():
			_key(row, mode, i)
	_group("keys.home", ["select", "editor", "online", "library", "options"])
	_group("keys.selection", ["mods", "random", "like", "art", "sources", "judgement"])
	_group("keys.controls", ["playback", "mute", "pause", "retry", "slower", "faster"])
	%Apply.pressed.connect(_apply)
	%Cancel.pressed.connect(_close)
	%Reset.pressed.connect(reset_keys)
	%Browse.pressed.connect(_browse)
	%Sync.pressed.connect(_sync)
	$Profile.file_selected.connect(read_profile)
	%Sync.visible = OS.has_feature("windows")
	_refresh()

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
	%Groups.add_child(column)
	var label := Label.new()
	label.text = title
	label.theme_type_variation = &"SectionTitle"
	column.add_child(label)
	for id: String in ids:
		_key(_row(column, "keys." + id), id, 0)

func _key(row: Control, id: String, i: int) -> void:
	var button := Button.new()
	button.theme_type_variation = &"Link"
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

func _capture(id: String, i: int) -> void:
	_target = "" if _target == id and _index == i else id
	_index = i
	_refresh()

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or $Profile.visible or not event is InputEventKey:
		return
	if not _target and event.keycode != KEY_ESCAPE:
		return
	get_viewport().set_input_as_handled()
	if not event.pressed or event.echo:
		return
	if event.keycode == KEY_ESCAPE:
		if not _target:
			_close()
			return
	elif event.get_modifiers_mask() != 0:
		%Status.text = "keys.single"
		return
	else:
		var code := Profile.physical(event)
		var row: Array = _draft[_target]
		var other := row.find(code)
		if other >= 0:
			row[other] = row[_index]
		row[_index] = code
	_target = ""
	_refresh()

func _refresh(message := "") -> void:
	var problem := Profile.conflict(_draft)
	for id: String in _buttons:
		for i in _buttons[id].size():
			var button: Button = _buttons[id][i]
			var active: bool = id == _target and i == _index
			button.disabled = _busy
			button.text = "…" if active else Profile.caption(_draft[id][i])
			button.tooltip_text = button.text
			button.add_theme_font_size_override("font_size", 14 if button.text.length() > 6 else 18)
			button.self_modulate = Color("ff80aa") if active or problem == id else (
				Color("86ffea") if _draft[id][i] != Profile.DEFAULTS[id][i] else Color.WHITE)
	%Apply.disabled = _busy or not problem.is_empty() or not _target.is_empty()
	%Reset.disabled = _busy
	%Sync.disabled = _busy
	%Browse.disabled = _busy
	%Browse.visible = %Sync.visible and not _source.is_empty()
	%Sync.tooltip_text = _source if _source else tr("keys.choose")
	%Status.text = message if message else "keys.hint"
	if problem:
		%Status.text = tr("keys.conflict") % (problem if problem.ends_with("K") else tr("keys." + problem))
	if _target:
		%Status.text = "keys.capture"

func reset_keys() -> void:
	_target = ""
	_draft = Profile.DEFAULTS.duplicate(true)
	_refresh()

func _close() -> void:
	hide()
	closed.emit()
	queue_free()

func _apply() -> void:
	if profile.apply(_draft, _source):
		_close()
	else:
		%Status.text = "keys.save_error"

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
	if _busy or not %Sync.visible:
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
	var rows: Dictionary = await _reader.Loaded
	_busy = false
	var imported := PackedStringArray()
	for id: String in Profile.DEFAULTS:
		if not rows.has(id):
			continue
		var keys := Array(rows[id])
		if keys.size() != Profile.DEFAULTS[id].size() or keys.has(KEY_NONE) or keys.has(KEY_UNKNOWN):
			continue
		_draft[id] = keys
		imported.append(id if id.ends_with("K") else tr("keys." + id))
	if imported.is_empty():
		_refresh("keys.failed")
	else:
		_source = path
		var separator := "、" if TranslationServer.get_locale().begins_with("zh") else ", "
		_refresh(tr("keys.imported") % separator.join(imported))
