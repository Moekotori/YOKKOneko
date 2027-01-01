extends RefCounted

signal applied
const FILE := "user://mania-presets.cfg"
const UI := preload("res://pages/song_select/palette.gd")
var _sheet: Control
var _model: Node
var _preview: bool
var _motion: bool
var _entries := {}

func open(sheet: Control, model: Node, preview: bool, motion: bool) -> void:
	_sheet = sheet
	_model = model
	_preview = preview
	_motion = motion
	if not preview and FileAccess.file_exists(FILE):
		var config := ConfigFile.new()
		if config.load(FILE) != OK or not config.get_value("mania", "entries", null) is Dictionary:
			_sheet.present("presets.title", "issue.settings.mods", Vector2(660, 280), motion)
			return
		_entries = config.get_value("mania", "entries")
	_list()

func _list() -> void:
	_sheet.present("presets.title", "presets.hint", Vector2(1010, 370 + 64 * mini(6, _entries.size())), _motion)
	var summary: Dictionary = _model.Summary()
	_sheet.label(_sheet.row(), summary.details if summary.details else "presets.none", UI.PINK)
	var line: HBoxContainer = _sheet.row()
	var edit := LineEdit.new()
	edit.placeholder_text = "presets.name"
	edit.max_length = 40
	edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	line.add_child(edit)
	edit.text_submitted.connect(_save)
	_sheet.button(line, "presets.save", func() -> void: _save(edit.text), true)
	for key in _entries:
		if not key is String:
			continue
		var row: HBoxContainer = _sheet.row()
		var pick: Button = _sheet.button(row, key, _apply.bind(key))
		pick.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
		pick.alignment = HORIZONTAL_ALIGNMENT_LEFT
		pick.clip_text = true
		pick.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		pick.tooltip_text = key
		var entry: Variant = _entries[key]
		var details := str(entry.get("details", "")) if entry is Dictionary else ""
		var info: Label = _sheet.label(row, details if details else "presets.none", UI.MUTED, 19)
		info.tooltip_text = details
		_sheet.button(row, "presets.delete", _confirm.bind(key, false))

func _apply(key: String) -> void:
	var entry: Variant = _entries[key]
	if not entry is Dictionary or not entry.get("value") is String or not _model.ApplyPreset(entry.value):
		_sheet.status("issue.settings.mods")
		return
	_sheet.close()
	applied.emit()

func _save(value: String) -> void:
	var key := value.strip_edges()
	if key.is_empty():
		_sheet.status("presets.name")
	elif _entries.has(key):
		_confirm(key, true)
	else:
		_commit(key, true)

func _confirm(key: String, replace: bool) -> void:
	var title := "presets.replace" if replace else "presets.delete"
	_sheet.present(title, "", Vector2(680, 302), _motion)
	_sheet.label(_sheet.row(), key)
	_sheet.action("select.cancel_list", _list)
	_sheet.action(title, _commit.bind(key, replace), true)

func _commit(key: String, save: bool) -> void:
	var next := _entries.duplicate()
	if save:
		next[key] = {"value": _model.CapturePreset(), "details": _model.Summary().details}
	else:
		next.erase(key)
	if not _preview:
		var config := ConfigFile.new()
		config.set_value("mania", "entries", next)
		if config.save(FILE) != OK:
			_sheet.status("issue.settings.save_mods")
			return
	_entries = next
	_list()
