extends Timer
## Own the process-wide frame budget only while the player application is mounted.
## Gameplay time and input timestamps never come from this timer.

enum Mode { AUTO, VSYNC, VRR, DOUBLE, QUAD, EIGHT, CUSTOM }
const CAP := 1000
const AutoBudget := preload("res://app/auto_frame_budget.gd")
const OPTIONS := ["studio.fps_auto", "studio.fps_sync", "studio.fps_vrr", "studio.fps_2x",
	"studio.fps_4x", "studio.fps_8x", "studio.fps_custom"]

var _initial_limit: int
var _initial_sync: DisplayServer.VSyncMode
var _initial_accumulation: bool
var _active := false
var _focused := true
var _paused := false
var _playing := false
var _manual := false
var _mode: int = Mode.AUTO
var _custom := 0
var _refresh := 0.0
var _budget: AutoBudget

static func screen_rate(window: Window) -> float:
	return refresh_rate(DisplayServer.screen_get_refresh_rate(window.current_screen))

static func refresh_rate(hz: float) -> float:
	return hz if is_finite(hz) and hz >= 20 and hz <= CAP else 60.0

static func play_limit(mode: int, refresh: float, custom: int, manual := true) -> int:
	var hz := refresh_rate(refresh)
	var rounded := roundi(hz)
	match mode:
		Mode.VSYNC:
			return 0
		Mode.VRR:
			# Keep below the top of the variable refresh range. Fixed-rate panels use VSYNC.
			return floori(minf(hz - 2.0, hz * 0.985))
		Mode.DOUBLE, Mode.QUAD, Mode.EIGHT:
			return mini(CAP, rounded * (2 << (mode - Mode.DOUBLE)))
		Mode.CUSTOM:
			return clampi(custom, 60, CAP)
		_:
			return mini(CAP, AutoBudget.target(rounded) if manual else AutoBudget.base(rounded))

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

func _check_display() -> void:
	var hz := screen_rate(get_window())
	if hz != _refresh:
		_apply(hz)
	elif _budget != null:
		var limit := _budget.observe(Time.get_ticks_usec(), Engine.get_frames_drawn())
		if limit != Engine.max_fps:
			Engine.max_fps = limit

func round_activity(playing: bool, manual: bool, mode: int, custom: int) -> void:
	_playing = playing
	_manual = manual
	_mode = mode
	_custom = custom
	if _active:
		_apply()

func _notification(what: int) -> void:
	if not _active:
		return
	match what:
		NOTIFICATION_APPLICATION_FOCUS_OUT: _focused = false
		NOTIFICATION_APPLICATION_FOCUS_IN: _focused = true
		NOTIFICATION_APPLICATION_PAUSED: _paused = true
		NOTIFICATION_APPLICATION_RESUMED: _paused = false
		_: return
	_apply()

func _apply(hz := 0.0) -> void:
	var foreground := _focused and not _paused
	var playing := foreground and _playing
	var sync := _initial_sync
	var limit := _initial_limit
	_budget = null
	if not foreground:
		limit = 15 if _paused else 30
	elif not OS.has_feature("mobile"):
		_refresh = hz if hz > 0 else screen_rate(get_window())
		if playing:
			limit = play_limit(_mode, _refresh, _custom, _manual)
			sync = DisplayServer.VSYNC_ENABLED if _mode in [Mode.VSYNC, Mode.VRR] else DisplayServer.VSYNC_DISABLED
		else:
			# Prefer an even number of scans per menu frame on high refresh screens.
			var rounded := roundi(_refresh)
			limit = roundi(float(rounded) / ceili(rounded / 120.0))
	if _initial_limit > 0:
		limit = mini(limit, _initial_limit) if limit > 0 else _initial_limit
	if playing and _manual and _mode == Mode.AUTO and not OS.has_feature("mobile"):
		var hz_rounded := roundi(_refresh)
		if limit > AutoBudget.base(hz_rounded):
			_budget = AutoBudget.new(hz_rounded, limit, Time.get_ticks_usec(), Engine.get_frames_drawn())
	if DisplayServer.window_get_vsync_mode() != sync:
		DisplayServer.window_set_vsync_mode(sync)
	Engine.max_fps = limit
	Input.use_accumulated_input = _initial_accumulation and not (playing and _manual)
	if foreground and not OS.has_feature("mobile"):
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
