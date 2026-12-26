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
	for row: Array in [[59.94, 480, 240], [75, 450, 300], [119.88, 480, 240], [144, 432, 288],
			[159.975, 480, 320], [240, 480, 480], [540, 1000, 1000], [0, 480, 240],
			[NAN, 480, 240], [INF, 480, 240]]:
		_check(Pacing.play_limit(Mode.AUTO, row[0], 0) == row[1], "auto at %s Hz" % row[0])
		_check(Pacing.play_limit(Mode.AUTO, row[0], 0, false) == row[2], "replay at %s Hz" % row[0])
	var budget := Pacing.AutoBudget.new(60, 480, 0, 10)
	_check(budget.observe(200000, 12) == 480, "ignore partial windows")
	_check(budget.observe(1000000, 450) == 480, "tolerate occasional slow frames")
	_check(budget.observe(2000000, 835) == 360, "step down on sustained missed frames")
	_check(budget.observe(3000000, 1315) == 360, "avoid repeated budget swings")
	_check(budget.observe(4000000, 1400) == 240, "retain normal budget on overload")
	var capped := Pacing.AutoBudget.new(160, 300, 0, 0)
	_check(capped.observe(1000000, 60) == 300, "never raise a startup cap")
	_check(Pacing.play_limit(Mode.VSYNC, 144, 0) == 0, "VSync must let presentation pace the display")
	_check(Pacing.play_limit(Mode.VRR, 144, 0) == 141, "VRR headroom")
	_check(Pacing.play_limit(Mode.DOUBLE, 60, 0) == 120, "2x")
	_check(Pacing.play_limit(Mode.QUAD, 144, 0) == 576, "4x")
	_check(Pacing.play_limit(Mode.EIGHT, 144, 0) == 1000, "8x cap")
	_check(Pacing.play_limit(Mode.CUSTOM, 60, 3) == 60 and Pacing.play_limit(Mode.CUSTOM, 60, 1350) == 1000, "range")
	if DisplayServer.get_name() != "headless" and not OS.has_feature("mobile"):
		_window()
	print("Frame pacing checks, ", DisplayServer.get_name(), " / ", errors, " errors")
	quit(int(errors != 0))

func _window() -> void:
	var initial := Engine.max_fps
	var sync := DisplayServer.window_get_vsync_mode()
	var accumulated := Input.use_accumulated_input
	Engine.max_fps = 360
	Input.use_accumulated_input = true
	var pacing := Pacing.new()
	root.add_child(pacing)
	pacing.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	var menu := Engine.max_fps
	_check(menu > 0 and menu <= 120, "menu budget")
	pacing.round_activity(true, true, Mode.AUTO, 0)
	_check(Engine.max_fps == 360 and not Input.use_accumulated_input, "auto respects startup cap")
	pacing.round_activity(true, true, Mode.CUSTOM, 327)
	_check(Engine.max_fps == 327 and not Input.use_accumulated_input, "manual round")
	pacing.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	_check(Engine.max_fps == 30 and Input.use_accumulated_input, "focus loss")
	pacing.notification(Node.NOTIFICATION_APPLICATION_PAUSED)
	_check(Engine.max_fps == 15, "suspended")
	pacing.notification(Node.NOTIFICATION_APPLICATION_RESUMED)
	pacing.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_check(Engine.max_fps == 327 and not Input.use_accumulated_input, "resume")
	pacing.round_activity(true, false, Mode.CUSTOM, 800)
	_check(Engine.max_fps == 360 and Input.use_accumulated_input, "startup cap and replay")
	pacing.round_activity(false, false, Mode.AUTO, 0)
	_check(Engine.max_fps == menu and DisplayServer.window_get_vsync_mode() == sync, "back to menu")
	pacing.round_activity(true, true, Mode.CUSTOM, 310)
	pacing.free()
	_check(Engine.max_fps == 360 and Input.use_accumulated_input and DisplayServer.window_get_vsync_mode() == sync,
		"shutdown during play")
	Engine.max_fps = initial
	Input.use_accumulated_input = accumulated
