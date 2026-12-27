extends SceneTree
## Use only the built-in library in an isolated APPDATA directory.
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_errors += 1

func _key(code: Key, ctrl := false, alt := false) -> void:
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = code
		event.physical_keycode = code
		event.ctrl_pressed = ctrl
		event.alt_pressed = alt
		event.pressed = down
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
	var drawer: Control = home.settings
	_key(KEY_O, true)
	_check(drawer.is_visible_in_tree(), "Ctrl+O opens settings at home")
	_key(KEY_O, true)
	_check(not drawer.visible, "Ctrl+O closes settings at home")
	app._enter_play("@builtin")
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
	await _capture("picker")
	_key(KEY_O, false, true)
	_check(page.popups.visible and page.popups.get_node("Sources").visible, "Alt+O opens sources")
	_key(KEY_O, true)
	_check(drawer.is_visible_in_tree() and not page.popups.visible and not home.visible, "Settings replace the popover in place")
	_check(not page.can_process() and drawer.search.has_focus(), "Drawer owns input")
	_key(KEY_DOWN)
	_check(page._chart.index == chart, "Drawer navigation leaves the current chart alone")
	_key(KEY_ESCAPE)
	_check(not drawer.visible and page.can_process(), "Escape returns to song selection")
	page.bars.query.grab_focus()
	_key(KEY_O, true)
	_check(drawer.visible and not page.popups.visible, "Ctrl+O works in the song search")
	_key(KEY_O, true)
	_check(page.bars.query.has_focus(), "Return focus to search")
	page.bars.query.release_focus()
	_click(page.bars.get_node("Header/Settings"))
	_check(drawer.is_visible_in_tree() and not page.popups.visible, "Gear opens the same drawer")
	if drawer.visible:
		await _capture("settings")
		drawer.get_node("%EditJudgement").pressed.emit()
		_check(drawer._editor.model == play.get_node("Judgement").model, "Use the live rules and chart context")
		_key(KEY_ESCAPE)
		_check(drawer.visible and not drawer.editing_keys, "Closing a nested panel returns to the drawer")
		drawer.get_node("%EditKeys").pressed.emit()
		var editor: Control = drawer._editor
		editor.capture_binding("sources", 0)
		_key(KEY_I)
		editor.get_node("%Apply").pressed.emit()
		await process_frame
		_key(KEY_ESCAPE)
		_check(page.shortcuts.label("sources") == "Alt+I" and page.bars.get_node("Header/Open").tooltip_text.ends_with("Alt+I"),
			"Applying bindings refreshes shortcuts and hints")
	_key(KEY_I, false, true)
	_check(page.popups.visible, "Remapped source key applies immediately")
	_key(KEY_ESCAPE)
	_key(KEY_O, true)
	_check(drawer.visible, "Ctrl+O survives rebinding")
	_key(KEY_ESCAPE)
	_check(page._chart.index == chart and page.can_process(), "Restored the same difficulty")
	_click(page.bars.get_node("Header/Display"))
	_check(page.popups.get_node("Display").is_visible_in_tree(), "Quick display controls remain reachable")
	page.popups.close()
	page.back.emit()
	deadline = Time.get_ticks_msec() + 1500
	while (app._play or not home.visible or app._working) and Time.get_ticks_msec() < deadline:
		await process_frame
	_check(drawer.judgement_model == play.get_node("Judgement").model, "Home shares the parked rules")
	await app._enter_play("@builtin")
	_check(app._play == play and page.shortcuts.label("sources") == "Alt+I", "Reuse the picker with current bindings")
	app.queue_free()
	await process_frame
	print("Selection settings: %d errors" % _errors)
	quit(int(_errors != 0))
