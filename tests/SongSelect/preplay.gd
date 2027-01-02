extends SceneTree
## Run with temporary APPDATA and NEKO_ISOLATED_SETTINGS, like settings.gd.
const Tuning := preload("res://app/play_tuning.gd")
var _errors := 0
var _starts := []

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_errors += 1

func _key(code: Key, ctrl := false, echo := false) -> void:
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = code
		event.physical_keycode = code
		event.pressed = down
		event.ctrl_pressed = ctrl
		event.echo = echo
		root.push_input(event, true)

func _click(control: Control) -> void:
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.position = control.get_global_rect().get_center()
		event.pressed = down
		root.push_input(event, true)

func _capture(label: String) -> void:
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://" + label + ".png")

func _run() -> void:
	var isolated := OS.get_environment("NEKO_ISOLATED_SETTINGS").replace("\\", "/")
	if isolated.is_empty() or not OS.get_user_data_dir().replace("\\", "/").begins_with(isolated + "/"):
		printerr("Use a temporary APPDATA and set NEKO_ISOLATED_SETTINGS to that directory")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	var home := app.get_node("Home")
	home._level(0.0, true, false)
	home._set_motion(false, false)
	await app._enter_play("@builtin")
	var play := app.get_node("Play")
	var page := play.get_node("Select")
	var deadline := Time.get_ticks_msec() + 2500
	while page._chart.is_empty() and Time.get_ticks_msec() < deadline:
		await process_frame
	if page._chart.is_empty():
		push_error("The built-in songs did not load")
		quit(1)
		return
	var chart: int = page._chart.index
	var modal: Control = page.popups.preplay
	var panel: Control = modal.speed_panel
	var dock := panel.get_rect()
	page.chosen.disconnect(play._begin)
	page.chosen.connect(func(index: int, data: Dictionary) -> void: _starts.append([index, data.get("autoplay", false)]))
	_key(KEY_ENTER)
	_check(not modal.visible and _starts == [[chart, false]], "Default launches immediately")
	_key(KEY_O, true)
	var toggle: CheckButton = home.settings.get_node("%PreplayPrompt")
	toggle.button_pressed = true
	_key(KEY_ESCAPE)
	_check(Tuning.new().value("preplay_prompt") == 1, "Switch survives reload")
	_key(KEY_ENTER, true)
	_check(not modal.visible and _starts.pop_back() == [chart, true], "Autoplay stays direct")
	_key(KEY_ENTER)
	_key(KEY_ENTER, false, true)
	_key(KEY_DOWN)
	_check(modal.get_node("%Invite").is_visible_in_tree() and page._chart.index == chart, "Ignore repeats and freeze selection")
	modal.notification(Node.NOTIFICATION_WM_WINDOW_FOCUS_OUT)
	_check(not page.popups.visible and modal.get_node("Delay").is_stopped(), "Focus loss cancels pending play")
	page.popups.motion = true
	_click(page.bars.get_node("Footer/Start"))
	await process_frame
	await _capture("prompt")
	_click(modal.get_node("%Prompt"))
	await process_frame
	_check(panel.is_visible_in_tree() and modal.get_node("Delay").is_stopped(), "Click opens settings without a timer")
	await _capture("options")
	_click(modal.get_node("%Rules"))
	_check(play.get_node("Judgement").visible and not page.can_process(), "Open judgement")
	_key(KEY_ESCAPE)
	_check(page.can_process() and panel.is_visible_in_tree(), "Return from judgement")
	_key(KEY_F1)
	_check(play.get_node("Mods").visible, "Open mods")
	_key(KEY_F1)
	_check(page.can_process() and panel.is_visible_in_tree(), "Return from mods")
	_click(modal.get_node("%Settings"))
	_check(home.settings.visible, "Open full settings")
	_key(KEY_ESCAPE)
	_key(KEY_ESCAPE)
	_check(not page.popups.visible and panel.get_rect() == dock and _starts.size() == 1, "Cancel restores speed panel and does not start")
	_key(KEY_ENTER)
	_key(KEY_KP_ENTER)
	_key(KEY_UP, true)
	_check(modal.visible and is_equal_approx(page._rate, 1.05), "Preplay shares the picker rate keys")
	_key(KEY_DOWN, true)
	var rate: LineEdit = panel.get_node("Playback/Entry")
	rate.grab_focus()
	rate.text = "1.25"
	_key(KEY_ENTER)
	_check(modal.visible and page._rate == 1.25, "Submitting a speed edit does not launch")
	_key(KEY_ENTER)
	_check(not modal.visible and _starts == [[chart, false], [chart, false]], "Start once on original chart")
	# The test keeps the picker alive after launch. Let ratings finish refreshing.
	for frame in 30:
		if not page._browser.filtering:
			break
		await process_frame
	_key(KEY_O, true)
	toggle.get_node("Restore").pressed.emit()
	_check(Tuning.new().value("preplay_prompt") == 0, "Restore returns to default off")
	toggle.button_pressed = true
	_key(KEY_ESCAPE)
	page.chosen.connect(play._begin)
	page.popups.motion = true
	_key(KEY_ENTER)
	deadline = Time.get_ticks_msec() + 3000
	while play._state != "playing" and play._state != "error" and Time.get_ticks_msec() < deadline:
		await process_frame
	_check(not modal.visible and _starts.size() == 3 and play._state == "playing", "Timeout launches through the normal play path once")
	play.get_node("Round").Leave()
	await process_frame
	app.queue_free()
	await process_frame
	print("Preplay: %d errors" % _errors)
	quit(int(_errors != 0))
