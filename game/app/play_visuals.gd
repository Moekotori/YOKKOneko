extends RefCounted
## Shared by the settings drawer and the active song picker. Previews stay in memory.

const PATH := "user://play-visuals.cfg"
const DEFAULT_DIM := 50
const DEFAULT_MENU_DIM := 17
const MENU_MAX := 70
var storyboard := true
var dim := DEFAULT_DIM
var menu_dim := DEFAULT_MENU_DIM
var _dirty := false
var _config: ConfigFile

func _init(persist := false) -> void:
	if not persist:
		return
	_config = ConfigFile.new()
	if _config.load(PATH) != OK:
		return
	var enabled: Variant = _config.get_value("display", "storyboard", true)
	storyboard = enabled if enabled is bool else true
	dim = _percent("dim", DEFAULT_DIM)
	# Older profiles used the same dim for both screens.
	menu_dim = mini(_percent("menu_dim", dim if _config.has_section_key("display", "dim") else DEFAULT_MENU_DIM), MENU_MAX)

func _percent(key: String, fallback: int) -> int:
	var value: Variant = _config.get_value("display", key, fallback / 100.0)
	if not (value is float or value is int) or not is_finite(float(value)):
		return fallback
	return roundi(clampf(float(value), 0.0, 1.0) * 100)

func set_gameplay(enabled: bool, percent: int) -> void:
	percent = clampi(percent, 0, 100)
	if storyboard == enabled and dim == percent:
		return
	storyboard = enabled
	dim = percent
	_dirty = true

func set_menu_dim(percent: int) -> void:
	percent = clampi(percent, 0, MENU_MAX)
	if menu_dim == percent:
		return
	menu_dim = percent
	_dirty = true

func save() -> Error:
	if not _dirty or not _config:
		return OK
	_config.set_value("display", "storyboard", storyboard)
	_config.set_value("display", "dim", dim / 100.0)
	_config.set_value("display", "menu_dim", menu_dim / 100.0)
	var error := _config.save(PATH + ".tmp")
	if error == OK:
		error = DirAccess.rename_absolute(PATH + ".tmp", PATH)
	_dirty = error != OK
	if _dirty:
		push_warning(tr("studio.save_error"))
	return error
