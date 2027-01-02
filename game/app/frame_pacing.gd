extends Timer
## Own the process-wide frame budget only while the player application is mounted.
## Gameplay time and input timestamps never come from this timer.

signal target_changed(fps: int)
signal refresh_changed(hz: float)

# These IDs are persisted in play-tuning.cfg. The menu and Ctrl+F7 use OPTIONS order.
enum Mode { AUTO, VSYNC, VRR, DOUBLE, QUAD, EIGHT, CUSTOM, UNLIMITED }
const MAX_REFRESH_HZ := 1000
const MAX_CUSTOM_FPS := MAX_REFRESH_HZ * 8
const AutoBudget := preload("res://app/auto_frame_budget.gd")
const OPTIONS := {
	Mode.AUTO: "studio.fps_auto", Mode.VSYNC: "studio.fps_sync", Mode.VRR: "studio.fps_vrr",
	Mode.DOUBLE: "studio.fps_2x", Mode.QUAD: "studio.fps_4x", Mode.EIGHT: "studio.fps_8x",
	Mode.UNLIMITED: "studio.fps_unlimited", Mode.CUSTOM: "studio.fps_custom"
}

var target_fps := 0
var playing := false
var _initial_limit: int
var _initial_sync: DisplayServer.VSyncMode
var _initial_accumulation: bool
var _active := false
var _focused := true
var _paused := false
var _manual := false
var _mode: int = Mode.AUTO
var _custom := 0
var _refresh := 0.0
var _screen := -1
var _last_rate := 0.0

static func screen_rate(window: Window, fallback := 60.0) -> float:
	var screen := window.current_screen
	if screen < 0 or screen >= DisplayServer.get_screen_count():
		return fallback
	return refresh_rate(DisplayServer.screen_get_refresh_rate(screen), fallback)

static func refresh_rate(hz: float, fallback := 60.0) -> float:
	return hz if is_finite(hz) and hz >= 20 and hz <= MAX_REFRESH_HZ else fallback

static func menu_limit(sync: DisplayServer.VSyncMode, refresh: float) -> int:
	# A second timer can miss presentation slots even when the GPU has headroom.
	if sync in [DisplayServer.VSYNC_ENABLED, DisplayServer.VSYNC_ADAPTIVE]:
		return 0
	return roundi(refresh_rate(refresh))

static func background_limit(sync: DisplayServer.VSyncMode, refresh: float) -> int:
	# A window behind another app may still be visible. Aim for a whole number
	# of refreshes per frame without dropping below 60 on high-refresh displays.
	var hz := refresh_rate(refresh)
	var interval := floori(roundi(hz) / 60.0)
	return roundi(hz / interval) if interval > 1 else menu_limit(sync, hz)

static func play_limit(mode: int, refresh: float, custom: int, manual := true) -> int:
	var hz := refresh_rate(refresh)
	var rounded := roundi(hz)
	match mode:
		Mode.VSYNC, Mode.UNLIMITED:
			return 0
		Mode.VRR:
			# Keep below the top of the variable refresh range. Fixed-rate panels use VSYNC.
			return floori(minf(hz - 2.0, hz * 0.985))
		Mode.DOUBLE, Mode.QUAD, Mode.EIGHT:
			return roundi(hz * (2 << (mode - Mode.DOUBLE)))
		Mode.CUSTOM:
			return clampi(custom, 60, MAX_CUSTOM_FPS)
		_:
			return AutoBudget.target(rounded) if manual else AutoBudget.base(rounded)

static func caption(mode: int, hz: float, custom := 0, manual := true) -> String:
	var label := String(TranslationServer.translate(OPTIONS[mode]))
	var fps := play_limit(mode, hz, custom, manual)
	if fps == 0 or (mode == Mode.CUSTOM and custom == 0):
		return label
	return "%s · %d FPS" % [label, fps]

func _ready() -> void:
	if DisplayServer.get_name() == "headless" or "--fixed-fps" in OS.get_cmdline_args():
		return
	_initial_limit = Engine.max_fps
	_initial_sync = DisplayServer.window_get_vsync_mode()
	_initial_accumulation = Input.use_accumulated_input
	_focused = get_window().has_focus()
	_active = true
	# Dragging the window to a different monitor need not poll the driver every frame.
	if not OS.has_feature("mobile"):
		timeout.connect(_check_display)
	_apply()

func _visible_rate(reuse := false) -> float:
	var window := get_window()
	if not window.visible or window.mode == Window.MODE_MINIMIZED:
		return 0.0
	var screen := window.current_screen
	if reuse and screen == _screen and _refresh > 0:
		return _refresh
	# A mode switch may temporarily report no active output or an invalid Hz.
	_screen = screen
	return screen_rate(window, _last_rate if _last_rate > 0 else 60.0)

func desktop_changed() -> void:
	if _active and not _paused:
		_check_display()

func current_rate() -> float:
	return _last_rate if _last_rate > 0 else screen_rate(get_window())

func _check_display() -> void:
	# Recover from missed focus notifications during a window mode change.
	var hz := _visible_rate()
	var focused := get_window().has_focus()
	if hz != _refresh or focused != _focused:
		_focused = focused
		_apply(hz)

func set_mode(mode: int, custom: int) -> void:
	if mode == _mode and custom == _custom:
		return
	_mode = mode
	_custom = custom
	if _active:
		_apply()

func round_activity(running: bool, manual: bool) -> void:
	playing = running
	_manual = manual
	if _active:
		_apply()

func _notification(what: int) -> void:
	if not _active:
		return
	match what:
		NOTIFICATION_APPLICATION_FOCUS_OUT, NOTIFICATION_APPLICATION_FOCUS_IN:
			_focus_changed(what == NOTIFICATION_APPLICATION_FOCUS_IN)
			return
		NOTIFICATION_WM_WINDOW_FOCUS_OUT, NOTIFICATION_WM_WINDOW_FOCUS_IN:
			# Native activation and app focus may arrive in either order.
			if not OS.has_feature("mobile"):
				_focus_changed(what == NOTIFICATION_WM_WINDOW_FOCUS_IN)
			return
		NOTIFICATION_APPLICATION_PAUSED: _paused = true
		NOTIFICATION_APPLICATION_RESUMED: _paused = false
		_: return
	_apply()

func _focus_changed(focused: bool) -> void:
	# Avoid querying the display driver on each edge of a rapid Alt+Tab.
	var hz := _visible_rate(true) if not _paused and not OS.has_feature("mobile") else _refresh
	if _focused == focused and hz == _refresh:
		return
	_focused = focused
	_apply(hz)

func _apply(hz := -1.0) -> void:
	var desktop := not OS.has_feature("mobile")
	if desktop and not _paused:
		_refresh = hz if hz >= 0 else _visible_rate()
		if _refresh > 0 and _refresh != _last_rate:
			_last_rate = _refresh
			refresh_changed.emit(_refresh)
	var hidden := _paused or (desktop and _refresh == 0.0)
	var foreground := _focused and not hidden
	var in_round := foreground and playing
	var sync := _initial_sync
	var limit := _initial_limit
	# Keep the presentation mode stable across focus changes. Only the CPU
	# frame budget and input accumulation need to change while switching apps.
	if desktop and not _paused and (playing or _mode == Mode.UNLIMITED):
		sync = DisplayServer.VSYNC_ENABLED if _mode in [Mode.VSYNC, Mode.VRR] else DisplayServer.VSYNC_DISABLED
	if hidden:
		limit = 15
	elif not _focused:
		limit = background_limit(sync, _refresh) if desktop else 30
	elif desktop:
		if in_round or _mode == Mode.UNLIMITED:
			limit = play_limit(_mode, _refresh, _custom, _manual)
		else:
			limit = menu_limit(sync, _refresh)
	if _initial_limit > 0:
		limit = mini(limit, _initial_limit) if limit > 0 else _initial_limit
	if DisplayServer.window_get_vsync_mode() != sync:
		DisplayServer.window_set_vsync_mode(sync)
	Engine.max_fps = limit
	Input.use_accumulated_input = _initial_accumulation and not (in_round and _manual)
	# A synchronised screen can also have a stricter VRR or launch limit.
	var target := limit
	if sync in [DisplayServer.VSYNC_ENABLED, DisplayServer.VSYNC_ADAPTIVE] and _refresh > 0:
		target = mini(limit, roundi(_refresh)) if limit > 0 else roundi(_refresh)
	if target_fps != target:
		target_fps = target
		target_changed.emit(target)
	if desktop and not _paused:
		if is_stopped():
			start()
	else:
		stop()

func _exit_tree() -> void:
	if not _active:
		return
	_active = false
	stop()
	Engine.max_fps = _initial_limit
	Input.use_accumulated_input = _initial_accumulation
	if DisplayServer.window_get_vsync_mode() != _initial_sync:
		DisplayServer.window_set_vsync_mode(_initial_sync)
