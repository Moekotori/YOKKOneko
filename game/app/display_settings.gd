extends Timer
## The main window owns the live mode. Keep its last normal size across
## maximization and F11, and coalesce native resize events before saving.
signal changed
signal desktop_changed

const Resolution := preload("res://app/display_resolution.gd")
const DesktopWatch := preload("res://app/desktop_watch.gd")
const PATH := "user://display.cfg"
# Persisted application ID, distinct from every native Window.Mode.
const BORDERLESS := 5
const RETURN_MODES := [Window.MODE_WINDOWED, Window.MODE_MAXIMIZED, BORDERLESS]
const MODES := [Window.MODE_WINDOWED, Window.MODE_MAXIMIZED, BORDERLESS, Window.MODE_FULLSCREEN]

var _window: Window
var _watch: DesktopWatch
var _stable_mode := Window.MODE_WINDOWED
var _active := false
var _persist := false
var _applying := false
var _return_mode := Window.MODE_MAXIMIZED
var _window_size := Vector2i.ZERO
var _borderless_size := Vector2i.ZERO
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
	_stable_mode = mode() if mode() in MODES else default_mode()
	if not _watch:
		_watch = DesktopWatch.new()
		_watch.settled.connect(_desktop_changed)
		add_child(_watch)
	var file := ConfigFile.new()
	if file.load(PATH) != OK:
		return
	var previous: Variant = file.get_value("display", "return_mode", default_mode())
	if previous is int and previous in RETURN_MODES:
		_return_mode = previous
	var normal: Variant = file.get_value("display", "window_size", Vector2i.ZERO)
	if normal is Vector2i:
		_window_size = normal
	var borderless: Variant = file.get_value("display", "borderless_size", Vector2i.ZERO)
	if borderless is Vector2i and borderless in Resolution.PRESETS:
		_borderless_size = borderless
	var target: Variant = file.get_value("display", "render_size", Vector2i.ZERO)
	if target is Vector2i and target in Resolution.PRESETS:
		_render_size = target
	var saved: Variant = file.get_value("display", "mode", default_mode())
	_apply(saved if saved is int and saved in MODES else default_mode())

func default_mode() -> int:
	return ProjectSettings.get_setting_with_override("display/window/size/mode")

static func window_mode(window: Window) -> int:
	if window.mode == Window.MODE_MINIMIZED:
		return Window.MODE_MINIMIZED
	if window.borderless:
		return BORDERLESS
	if window.mode == Window.MODE_EXCLUSIVE_FULLSCREEN:
		return Window.MODE_FULLSCREEN
	return window.mode

func mode() -> int:
	return window_mode(_window) if _active else default_mode()

func resolution() -> Vector2i:
	if mode() == Window.MODE_WINDOWED:
		return _window.size
	if mode() == BORDERLESS:
		return _window.size if _window.mode == Window.MODE_WINDOWED else Vector2i.ZERO
	return _render_size if Resolution.fits(_render_size, _window.size) else Vector2i.ZERO

func automatic_size() -> Vector2i:
	if mode() == Window.MODE_WINDOWED:
		return Resolution.suggested(Resolution.available(_window).size)
	if mode() == BORDERLESS:
		return DisplayServer.screen_get_size(_window.current_screen)
	return _window.size

func choices() -> Array[Vector2i]:
	var current := mode()
	var limit := _window.size
	if current == Window.MODE_WINDOWED:
		limit = Resolution.available(_window).size
	elif current == BORDERLESS:
		limit = DisplayServer.screen_get_usable_rect(_window.current_screen).size
	var sizes: Array[Vector2i] = []
	for pixels: Vector2i in Resolution.PRESETS:
		if Resolution.fits(pixels, limit) and (current != BORDERLESS or pixels != limit):
			sizes.append(pixels)
	return sizes

func toggle_fullscreen() -> void:
	select_mode(_return_mode if mode() == Window.MODE_FULLSCREEN else Window.MODE_FULLSCREEN)

func select_mode(value: int) -> void:
	var current := mode()
	if not _active or value not in MODES or current not in MODES:
		return
	if current == Window.MODE_WINDOWED and _window_size == Vector2i.ZERO:
		_window_size = _window.size
	elif current == BORDERLESS and _window.mode == Window.MODE_WINDOWED and not _persist:
		_borderless_size = _window.size
	if value == Window.MODE_FULLSCREEN and current in RETURN_MODES:
		_return_mode = current
	_apply(value)
	_save()

func select_resolution(pixels: Vector2i) -> void:
	if not _active or mode() not in MODES or (pixels != Vector2i.ZERO and pixels not in choices()):
		return
	if mode() == Window.MODE_WINDOWED:
		_window_size = pixels
	elif mode() == BORDERLESS:
		_borderless_size = pixels
	else:
		_render_size = pixels
	_apply(mode())
	_save()

func _desktop_changed() -> void:
	# Windows can report the old fullscreen rectangle as an ordinary window
	# during a panel mode switch. Recover the last settled mode, without saving
	# the smaller fallback over the player's preferred size.
	_apply(_stable_mode, true)
	desktop_changed.emit()

func _apply(value: int, refit := false) -> void:
	_applying = true
	if refit:
		Resolution.release_stale_bounds(_window)
	if value == BORDERLESS:
		Resolution.place_borderless(_window, _borderless_size)
	else:
		if _window.borderless:
			_window.borderless = false
		if _window.mode != value:
			_window.mode = value
	if value == Window.MODE_WINDOWED:
		Resolution.place(_window, _window_size)
	_sync(false)

func _resized() -> void:
	if _applying or mode() not in MODES or _window.size.x <= 0 or _window.size.y <= 0:
		return
	if _watch and _watch.pending():
		stop()
		return
	_applying = true
	_sync()
	if _persist:
		start()

func _sync(native_resize := true) -> void:
	var current := mode()
	_stable_mode = current
	if current == Window.MODE_WINDOWED and (native_resize or _window_size == Vector2i.ZERO):
		_window_size = _window.size
	var native_size := current in [Window.MODE_WINDOWED, BORDERLESS]
	Resolution.render(_window, Vector2i.ZERO if native_size else resolution())
	_applying = false
	changed.emit()

func _save() -> void:
	stop()
	if not _persist or _stable_mode not in MODES:
		return
	var file := ConfigFile.new()
	file.set_value("display", "mode", _stable_mode)
	file.set_value("display", "return_mode", _return_mode)
	file.set_value("display", "window_size", _window_size)
	file.set_value("display", "borderless_size", _borderless_size)
	file.set_value("display", "render_size", _render_size)
	var error := file.save(PATH + ".tmp")
	if error == OK:
		error = DirAccess.rename_absolute(PATH + ".tmp", PATH)
	if error != OK:
		push_warning(tr("studio.save_error"))
