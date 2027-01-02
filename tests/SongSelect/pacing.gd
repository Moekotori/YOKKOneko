extends SceneTree
## No audio, chart or user settings required. A window also exercises the global switches.

const Pacing := preload("res://app/frame_pacing.gd")
const Mode := Pacing.Mode
var errors := 0

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		errors += 1

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	_check(Pacing.OPTIONS.size() == Mode.size(), "missing frame option")
	for hz: float in [59.94, 144.0, 159.975, 240.0]:
		_check(Pacing.menu_limit(DisplayServer.VSYNC_ENABLED, hz) == 0, "menu uses VSync at %s Hz" % hz)
		_check(Pacing.menu_limit(DisplayServer.VSYNC_DISABLED, hz) == roundi(hz), "menu at %s Hz" % hz)
	_check(Pacing.menu_limit(DisplayServer.VSYNC_ADAPTIVE, 144) == 0, "adaptive sync paces the menu")
	_check(Pacing.menu_limit(DisplayServer.VSYNC_MAILBOX, 159.975) == 160, "mailbox needs a limit")
	_check(Pacing.menu_limit(DisplayServer.VSYNC_DISABLED, 0) == 60, "unknown menu refresh rate")
	for hz: float in [59.94, 75.0, 90.0]:
		_check(Pacing.background_limit(DisplayServer.VSYNC_ENABLED, hz) == 0, "no extra timer at %s Hz" % hz)
		_check(Pacing.background_limit(DisplayServer.VSYNC_DISABLED, hz) == roundi(hz), "unsynced background at %s Hz" % hz)
	for row: Array in [[119.88, 60], [144.0, 72], [159.975, 80], [180.0, 60], [239.76, 60], [360.0, 60]]:
		_check(Pacing.background_limit(DisplayServer.VSYNC_ENABLED, row[0]) == row[1], "background at %s Hz" % row[0])
	for row: Array in [[59.94, 480, 240], [75, 450, 300], [119.88, 480, 240], [144, 432, 288],
			[159.975, 480, 320], [240, 480, 480], [360, 720, 720], [480, 960, 960],
			[540, 1080, 1080], [0, 480, 240],
			[NAN, 480, 240], [INF, 480, 240]]:
		_check(Pacing.play_limit(Mode.AUTO, row[0], 0) == row[1], "auto at %s Hz" % row[0])
		_check(Pacing.play_limit(Mode.AUTO, row[0], 0, false) == row[2], "replay at %s Hz" % row[0])
	_check(Pacing.play_limit(Mode.VSYNC, 144, 0) == 0, "VSync must let presentation pace the display")
	_check(Pacing.play_limit(Mode.VRR, 144, 0) == 141, "VRR headroom")
	_check(Pacing.play_limit(Mode.DOUBLE, 60, 0) == 120, "2x")
	_check(Pacing.play_limit(Mode.QUAD, 144, 0) == 576, "4x")
	_check(Pacing.play_limit(Mode.EIGHT, 144, 0) == 1152, "8x above 1000")
	_check(Pacing.play_limit(Mode.EIGHT, 159.975, 0) == 1280, "fractional refresh")
	_check(Pacing.refresh_rate(-1, 159.975) == 159.975 and Pacing.refresh_rate(NAN, 320.0) == 320.0,
		"Keep the last valid rate while the panel reconfigures")
	_check(Pacing.play_limit(Mode.AUTO, 319.95, 0) == 640 and Pacing.play_limit(Mode.DOUBLE, 319.95, 0) == 640
			and Pacing.play_limit(Mode.CUSTOM, 319.95, 777) == 777, "320 Hz dual mode")
	_check(Pacing.play_limit(Mode.EIGHT, 239.76, 0) == 1918, "round after multiplying")
	_check(Pacing.play_limit(Mode.QUAD, 360, 0) == 1440, "4x high refresh")
	_check(Pacing.play_limit(Mode.CUSTOM, 60, 3) == 60 and Pacing.play_limit(Mode.CUSTOM, 60, 1350) == 1350
		and Pacing.play_limit(Mode.CUSTOM, 60, 10000) == Pacing.MAX_CUSTOM_FPS, "range")
	_check(Pacing.play_limit(Mode.UNLIMITED, 60, 0) == 0 and not Pacing.caption(Mode.UNLIMITED, 60).contains("0 FPS"),
		"uncapped is not a zero FPS target")
	if DisplayServer.get_name() != "headless" and not OS.has_feature("mobile"):
		_window()
	print("Frame pacing checks, ", DisplayServer.get_name(), " / ", errors, " errors")
	quit(int(errors != 0))

func _window() -> void:
	var initial := Engine.max_fps
	var sync := DisplayServer.window_get_vsync_mode()
	var accumulated := Input.use_accumulated_input
	Engine.max_fps = 0
	var pacing := Pacing.new()
	root.add_child(pacing)
	pacing.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	var expected := Pacing.menu_limit(sync, Pacing.screen_rate(root))
	var background := Pacing.background_limit(sync, Pacing.screen_rate(root))
	var unsynced := Pacing.background_limit(DisplayServer.VSYNC_DISABLED, Pacing.screen_rate(root))
	_check(Engine.max_fps == expected, "foreground menu")
	pacing.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	_check(Engine.max_fps == background and DisplayServer.window_get_vsync_mode() == sync, "visible background menu")
	pacing._apply(0.0)
	_check(Engine.max_fps == 15 and not pacing.is_stopped(), "minimized after focus loss")
	pacing._check_display()
	_check(Engine.max_fps == (expected if root.has_focus() else background), "restore according to actual window focus")
	pacing.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_check(Engine.max_fps == expected, "restore menu on focus")
	pacing.set_mode(Mode.UNLIMITED, 0)
	_check(Engine.max_fps == 0 and pacing.target_fps == 0 and DisplayServer.window_get_vsync_mode() == DisplayServer.VSYNC_DISABLED
		and Input.use_accumulated_input == accumulated, "unlimited applies immediately in menus")
	pacing.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	pacing._apply(159.975)
	_check(Engine.max_fps == 80, "only the unfocused window uses the half-rate limit at 160 Hz")
	pacing._check_display()
	_check(Engine.max_fps == (0 if root.has_focus() else unsynced), "reconcile stale focus after display change")
	pacing.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_check(Engine.max_fps == 0 and pacing.target_fps == 0, "restore unlimited menu after focus loss")
	pacing.round_activity(true, true)
	pacing.round_activity(false, false)
	_check(Engine.max_fps == 0 and DisplayServer.window_get_vsync_mode() == DisplayServer.VSYNC_DISABLED
		and Input.use_accumulated_input == accumulated, "unlimited survives return to selection")
	pacing.set_mode(Mode.AUTO, 0)
	_check(Engine.max_fps == expected and DisplayServer.window_get_vsync_mode() == sync, "leave unlimited in menu")
	pacing.round_activity(true, true)
	var target := Pacing.play_limit(Mode.AUTO, Pacing.screen_rate(root), 0)
	# Simulate a slow sample with no presentations, then run the same check
	# as the display timer. A background test window can have a different cap.
	OS.delay_msec(505)
	pacing._check_display()
	_check(Engine.max_fps == (target if root.has_focus() else unsynced), "slow draws must not lower the automatic target")
	pacing.set_mode(Mode.CUSTOM, 1000)
	pacing._check_display()
	_check(Engine.max_fps == (1000 if root.has_focus() else unsynced), "custom target after display check")
	pacing.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_check(Engine.max_fps == 1000, "retain the player's high FPS setting")
	pacing.set_mode(Mode.EIGHT, 0)
	_check(Engine.max_fps == Pacing.play_limit(Mode.EIGHT, Pacing.screen_rate(root), 0), "8x actual screen")
	pacing.set_mode(Mode.UNLIMITED, 0)
	_check(Engine.max_fps == 0 and DisplayServer.window_get_vsync_mode() == DisplayServer.VSYNC_DISABLED
		and pacing.target_fps == 0 and not Input.use_accumulated_input, "unlimited means no sync or timer")
	for i in 8:
		pacing.notification(Node.NOTIFICATION_WM_WINDOW_FOCUS_OUT if i % 2 else Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
		_check(Engine.max_fps == unsynced and Input.use_accumulated_input
				and DisplayServer.window_get_vsync_mode() == DisplayServer.VSYNC_DISABLED, "stable background presentation")
		pacing.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
		pacing.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN if i % 2 else Node.NOTIFICATION_WM_WINDOW_FOCUS_IN)
		_check(Engine.max_fps == 0 and not Input.use_accumulated_input, "restore unlimited on focus")
	pacing.set_mode(Mode.VSYNC, 0)
	_check(Engine.max_fps == 0 and DisplayServer.window_get_vsync_mode() == DisplayServer.VSYNC_ENABLED
		and pacing.target_fps == roundi(Pacing.screen_rate(root)), "VSync has a screen target")
	pacing.free()
	Engine.max_fps = 360
	Input.use_accumulated_input = true
	pacing = Pacing.new()
	root.add_child(pacing)
	pacing.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	var menu := Engine.max_fps
	_check(menu == (mini(expected, 360) if expected > 0 else 360), "menu respects startup cap")
	pacing.round_activity(true, true)
	_check(Engine.max_fps == 360 and not Input.use_accumulated_input, "auto respects startup cap")
	pacing.set_mode(Mode.UNLIMITED, 0)
	_check(Engine.max_fps == 360 and pacing.target_fps == 360, "unlimited respects startup cap")
	pacing.set_mode(Mode.CUSTOM, 327)
	_check(Engine.max_fps == 327 and not Input.use_accumulated_input, "manual round")
	pacing.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	_check(Engine.max_fps == mini(360, unsynced) and Input.use_accumulated_input, "focus loss")
	pacing.notification(Node.NOTIFICATION_APPLICATION_PAUSED)
	_check(Engine.max_fps == 15 and pacing.is_stopped(), "suspended")
	pacing.notification(Node.NOTIFICATION_APPLICATION_RESUMED)
	_check(Engine.max_fps == mini(360, unsynced), "resumed without focus")
	pacing.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_check(Engine.max_fps == 327 and not Input.use_accumulated_input, "resume")
	pacing.set_mode(Mode.CUSTOM, 800)
	pacing.round_activity(true, false)
	_check(Engine.max_fps == 360 and Input.use_accumulated_input, "startup cap and replay")
	pacing.round_activity(false, false)
	_check(Engine.max_fps == menu and DisplayServer.window_get_vsync_mode() == sync, "back to menu")
	pacing.set_mode(Mode.CUSTOM, 310)
	pacing.round_activity(true, true)
	pacing.free()
	_check(Engine.max_fps == 360 and Input.use_accumulated_input and DisplayServer.window_get_vsync_mode() == sync,
		"shutdown during play")
	Engine.max_fps = 24
	pacing = Pacing.new()
	root.add_child(pacing)
	pacing.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	_check(Engine.max_fps == 24, "background respects a low startup limit")
	pacing.free()
	Engine.max_fps = initial
	Input.use_accumulated_input = accumulated
