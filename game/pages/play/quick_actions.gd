extends Control
## A hold belongs to the key, mouse button or finger that started it.
signal retry_requested
signal exit_requested

const Profile := preload("res://app/shortcuts.gd")
const UI := preload("res://pages/song_select/palette.gd")
const SHORTCUT_SECONDS := 0.2
const NO_PAUSE_EXIT_SECONDS := 0.5
const DRAG_TOLERANCE := 32.0
var _trigger: InputEvent
var _leaving := false
var _caption := ""

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and _caption:
		_caption = tr("play.return") if _leaving else tr("play.retry")
		queue_redraw()

func _ready() -> void:
	$Hold.timeout.connect(_confirm)
	cancel()

func handle(event: InputEvent, retry_key: int, instant_exit: bool, profile: Profile = null) -> bool:
	if not event.is_pressed() or event.is_echo():
		return false
	var code := Profile.input_code(event)
	var leaving := code == (KEY_MASK_CTRL | KEY_QUOTELEFT)
	var retrying := code == retry_key or code == (KEY_MASK_CTRL | KEY_R)
	if profile:
		if profile.values.quick_exit[0]:
			leaving = code in profile.values.quick_exit
		retrying = code in profile.values.retry or code in profile.values.retry_alt or (
			not profile.values.retry_alt[0] and profile.values.retry.size() == 1 and code == (KEY_MASK_CTRL | KEY_R))
	if not leaving and not retrying:
		return false
	if _trigger:
		cancel()
		return true
	if event is InputEventMouseButton and event.button_index in [MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN, MOUSE_BUTTON_WHEEL_LEFT, MOUSE_BUTTON_WHEEL_RIGHT]:
		if leaving:
			exit_requested.emit()
		else:
			retry_requested.emit()
	elif leaving and instant_exit:
		exit_requested.emit()
	else:
		_begin(event, leaving, SHORTCUT_SECONDS)
	return true

func hold_exit(event: InputEvent) -> void:
	if not _trigger:
		_begin(event, true, NO_PAUSE_EXIT_SECONDS)

func _begin(event: InputEvent, leaving: bool, seconds: float) -> void:
	_trigger = event
	_leaving = leaving
	_caption = tr("play.return") if _leaving else tr("play.retry")
	$Hold.start(seconds)
	show()
	set_process_input(true)
	set_process(true)
	queue_redraw()

func _input(event: InputEvent) -> void:
	# Listen even if focus has since moved to another control.
	if _trigger is InputEventKey:
		if event is InputEventKey and not event.echo:
			var key := Profile.physical(event)
			if key == Profile.physical(_trigger) or key in [KEY_CTRL, KEY_META, KEY_SHIFT, KEY_ALT]:
				cancel()
		elif event is InputEventMouseButton and event.pressed:
			cancel()
	elif _trigger is InputEventScreenTouch:
		if event is InputEventScreenTouch and event.index == _trigger.index and (event.canceled or not event.pressed):
			cancel()
		elif event is InputEventScreenDrag and event.index == _trigger.index and _moved(event.position):
			cancel()
	elif _trigger is InputEventMouseButton:
		if event is InputEventMouseButton and event.button_index == _trigger.button_index and not event.pressed:
			cancel()
		elif event is InputEventMouseMotion and _trigger.button_index == MOUSE_BUTTON_LEFT and _moved(event.position):
			cancel()

func _moved(point: Vector2) -> bool:
	return point.distance_to(_trigger.position) > DRAG_TOLERANCE

func cancel() -> void:
	_trigger = null
	$Hold.stop()
	hide()
	set_process_input(false)
	set_process(false)

func _confirm() -> void:
	if not _trigger:
		return
	cancel()
	if _leaving:
		exit_requested.emit()
	else:
		retry_requested.emit()

func _process(_delta: float) -> void:
	queue_redraw()

func _draw() -> void:
	var progress: float = 1.0 - $Hold.time_left / $Hold.wait_time
	var tint := UI.PINK if _leaving else Color("70f3e0")
	var font := get_theme_font("strong", "Song")
	var width := maxf(258.0, font.get_string_size(_caption, HORIZONTAL_ALIGNMENT_LEFT, -1, 26).x + 60)
	var origin := Vector2((size.x - width) * 0.5, size.y * 0.13)
	draw_rect(Rect2(Vector2.ZERO, size), Color(0.02, 0.02, 0.07, progress * 0.42))
	draw_rect(Rect2(origin, Vector2(width, 62)), Color("121327ed"))
	draw_string(font, origin + Vector2(0, 39), _caption, HORIZONTAL_ALIGNMENT_CENTER, width, 26, UI.LIGHT)
	draw_rect(Rect2(origin + Vector2(0, 57), Vector2(width * progress, 5)), tint)
