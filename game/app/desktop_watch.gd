extends Timer
## A display can change timing and size without a new screen ID or a window
## resize. Confirm the new desktop twice before moving a foreground window.
signal settled

const POLL := 0.5
const CONFIRM := 0.15
var _desktop: Rect2i
var _candidate: Rect2i
var _pending := false

func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	one_shot = true
	ignore_time_scale = true
	_desktop = _bounds()
	timeout.connect(_poll)
	get_window().focus_entered.connect(_resume)
	start(POLL)

func _exit_tree() -> void:
	get_window().focus_entered.disconnect(_resume)
	timeout.disconnect(_poll)
	stop()

func _bounds() -> Rect2i:
	var screen := get_window().current_screen
	if screen < 0 or screen >= DisplayServer.get_screen_count():
		return Rect2i()
	return Rect2i(DisplayServer.screen_get_position(screen), DisplayServer.screen_get_size(screen))

func pending() -> bool:
	if not _pending and (not _desktop.has_area() or _bounds() != _desktop):
		_pending = true
		start(CONFIRM)
	return _pending

func _resume() -> void:
	if pending():
		start(CONFIRM)

func _poll() -> void:
	var window := get_window()
	var bounds := _bounds()
	var can_refit := window.visible and window.has_focus() and window.mode != Window.MODE_MINIMIZED
	if can_refit and bounds.has_area() and (bounds != _desktop or _pending):
		var area := DisplayServer.screen_get_usable_rect(window.current_screen)
		can_refit = area.has_area() and bounds.encloses(area)
	var changed := observe(bounds, can_refit)
	start(CONFIRM if can_refit and _candidate.has_area() else POLL)
	if changed:
		settled.emit()

func observe(bounds: Rect2i, can_refit: bool) -> bool:
	if not _pending and bounds.has_area() and bounds == _desktop:
		return false
	_pending = true
	if not can_refit or not bounds.has_area():
		_candidate = Rect2i()
		return false
	if bounds != _candidate:
		_candidate = bounds
		return false
	_desktop = bounds
	_candidate = Rect2i()
	_pending = false
	return true
