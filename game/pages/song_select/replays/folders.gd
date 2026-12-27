extends "res://components/studio_sheet.gd"
## Device-specific folders are opt-in. Removing one never removes its archived copies.
signal folders_changed
const Preferences := preload("res://app/replay_preferences.gd")
var _preferences: Preferences
var _add: Button

func _ready() -> void:
	super()
	$Choose.dir_selected.connect(_selected)

func open(preferences: Preferences, motion: bool) -> void:
	_preferences = preferences
	present("replays.folders", "replays.folders_hint", Vector2(940, 600), motion)
	_add = action("replays.add", $Choose.popup_centered, true)
	_list()

func _list() -> void:
	clear_rows()
	_add.disabled = _preferences.folders.size() >= Preferences.LIMIT
	if not _preferences.folders:
		label(row(), "replays.default_folders", UI.MUTED, 20)
	for i in _preferences.folders.size():
		var line := row()
		var path := _preferences.folders[i]
		var text := label(line, path, UI.LIGHT, 20)
		text.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
		text.mouse_filter = Control.MOUSE_FILTER_PASS
		text.tooltip_text = path
		button(line, "replays.remove", _remove.bind(i))
	status("" if _preferences.automatic else "replays.manual_only")

func _selected(path: String) -> void:
	if not _preferences.add(path):
		status("studio.save_error")
		return
	_list()
	folders_changed.emit()

func _remove(index: int) -> void:
	if not _preferences.remove(index):
		status("studio.save_error")
		return
	_list()
	folders_changed.emit()

func close() -> void:
	$Choose.hide()
	super()
