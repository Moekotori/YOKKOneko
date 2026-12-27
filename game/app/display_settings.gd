extends Timer
## The main window owns the live mode. Keep its last normal size across
## maximization and F11, and coalesce native resize events before saving.
signal changed

const Resolution := preload("res://app/display_resolution.gd")
const PATH := "user://display.cfg"
const MODES := [Window.MODE_WINDOWED, Window.MODE_MAXIMIZED, Window.MODE_FULLSCREEN]

var _window: Window
var _active := false
var _persist := false
var _applying := false
var _return_mode := Window.MODE_MAXIMIZED
var _window_size := Vector2i.ZERO
var _render_size := Vector2i.ZERO

func _enter_tree() -> void:
	_window = get_window()
	_active = not OS.has_feature("mobile") and DisplayServer.get_name() != "headless"
	if _active:
		_window.size_changed.connect(_resized)

func _ready() -> void:
	timeout.connect(_save)

func _exit_tree() -> void:
	if _window.size_changed.is_connected(_resized):
		_window.size_changed.disconnect(_resized)
	if not is_stopped():
		_save()

func restore() -> void:
	# Only the player opts in. Standalone scenes never change saved preferences.
	if not _active:
		return
	_persist = true
	var file := ConfigFile.new()
	if file.load(PATH) != OK:
		return
	var previous: Variant = file.get_value("display", "return_mode", default_mode())
	if previous is int and previous in [Window.MODE_WINDOWED, Window.MODE_MAXIMIZED]:
		_return_mode = previous
	var normal: Variant = file.get_value("display", "window_size", Vector2i.ZERO)
	if normal is Vector2i:
		_window_size = normal
	var target: Variant = file.get_value("display", "render_size", Vector2i.ZERO)
	if target is Vector2i and target in Resolution.PRESETS:
		_render_size = target
	var saved: Variant = file.get_value("display", "mode", default_mode())
	_apply(saved if saved is int and saved in MODES else default_mode())

func default_mode() -> int:
	return ProjectSettings.get_setting_with_override("display/window/size/mode")

func mode() -> int:
	if not _active:
		return default_mode()
	if _window.mode == Window.MODE_EXCLUSIVE_FULLSCREEN:
		return Window.MODE_FULLSCREEN
	return _window.mode

func resolution() -> Vector2i:
	if mode() == Window.MODE_WINDOWED:
		return _window.size
	return _render_size if Resolution.fits(_render_size, _window.size) else Vector2i.ZERO

func automatic_size() -> Vector2i:
	if mode() == Window.MODE_WINDOWED:
		return Resolution.suggested(Resolution.available(_window).size)
	return _window.size

func choices() -> Array[Vector2i]:
	var limit := Resolution.available(_window).size if mode() == Window.MODE_WINDOWED else _window.size
	var sizes: Array[Vector2i] = []
	for pixels: Vector2i in Resolution.PRESETS:
		if Resolution.fits(pixels, limit):
			sizes.append(pixels)
	return sizes

func toggle_fullscreen() -> void:
	select_mode(_return_mode if mode() == Window.MODE_FULLSCREEN else Window.MODE_FULLSCREEN)

func select_mode(value: int) -> void:
	if not _active or value not in MODES:
		return
	if mode() == Window.MODE_WINDOWED:
		_window_size = _window.size
	if value == Window.MODE_FULLSCREEN and mode() in [Window.MODE_WINDOWED, Window.MODE_MAXIMIZED]:
		_return_mode = mode()
	_apply(value)
	_save()

func select_resolution(pixels: Vector2i) -> void:
	if not _active or (pixels != Vector2i.ZERO and pixels not in choices()):
		return
	if mode() == Window.MODE_WINDOWED:
		_window_size = pixels
	else:
		_render_size = pixels
	_apply(mode())
	_save()

func _apply(value: int) -> void:
	_applying = true
	if mode() != value:
		_window.mode = value
	if value != Window.MODE_FULLSCREEN:
		_window.borderless = false
	if value == Window.MODE_WINDOWED:
		Resolution.place(_window, _window_size)
	_sync()

func _resized() -> void:
	if _applying or mode() not in MODES:
		return
	_applying = true
	_sync()
	if _persist:
		start()

func _sync() -> void:
	var windowed := mode() == Window.MODE_WINDOWED
	if windowed:
		_window_size = _window.size
	Resolution.render(_window, Vector2i.ZERO if windowed else resolution())
	_applying = false
	changed.emit()

func _save() -> void:
	stop()
	if not _persist or mode() not in MODES:
		return
	var file := ConfigFile.new()
	file.set_value("display", "mode", mode())
	file.set_value("display", "return_mode", _return_mode)
	file.set_value("display", "window_size", _window_size)
	file.set_value("display", "render_size", _render_size)
	var error := file.save(PATH + ".tmp")
	if error == OK:
		error = DirAccess.rename_absolute(PATH + ".tmp", PATH)
	if error != OK:
		push_warning(tr("studio.save_error"))
