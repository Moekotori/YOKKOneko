extends SceneTree
## Short, silent 4K round. Use a fresh APPDATA matching NEKO_ISOLATED_LIBRARY.
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(valid: bool, reason: String) -> void:
	if not valid:
		push_error(reason)
		_errors += 1

func _shot(name: String) -> void:
	var folder := OS.get_environment("NEKO_SHOTS")
	if folder and DisplayServer.get_name() != "headless":
		await create_timer(0.28).timeout
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(folder.path_join(name + ".png"))

func _choose(picker: Control, button: String) -> void:
	var target := picker.direction.get_node(button) as Button
	_check(not target.disabled, "Direction should be editable")
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.position = target.get_global_rect().get_center()
		event.pressed = down
		root.push_input(event, true)
	_check(target.button_pressed, "Select " + button)

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if profile.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(profile + "/"):
		push_error("Use an isolated APPDATA profile")
		quit(1)
		return
	create_timer(7.0).timeout.connect(func() -> void: quit(1))
	var app: Node = load("res://app/windows.tscn").instantiate()
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	TranslationServer.set_locale("zh_CN")
	var panel := app.get_node("Skins")
	panel.open()
	await panel.library.Finished
	panel.list.item_selected.emit(2)
	await panel.library.Finished
	await process_frame
	var toggle := panel.skin_speed.get_node("Toggle") as CheckButton
	_check(not toggle.button_pressed and not panel.skin_speed.get_node("Adjust").visible, "Off by default")
	toggle.button_pressed = true
	panel.skin_speed.get_node("Adjust/More").pressed.emit()
	_check(panel.skin_speed.speed() == 9, "Settings speed edit")
	panel.list.item_selected.emit(1)
	await panel.library.Finished
	_check(not toggle.button_pressed and panel.skin_speed.speed() == 8, "Separate package")
	panel.list.item_selected.emit(2)
	await panel.library.Finished
	_check(toggle.button_pressed and panel.skin_speed.speed() == 9, "Restore package")
	_choose(panel, "Down")
	_check(panel.scroll.direction == 1 and not panel.preview.IsUpscroll(), "Settings commit immediately")
	await _shot("library")
	await panel._close()
	await app._enter_play("@builtin")
	var page := app.get_node("Play")
	var select := page.get_node("Select")
	while select._chart.is_empty() or select._busy():
		await process_frame
	var picker := page.get_node("SkinPicker")
	var field := page.get_node("Field")
	var model: RefCounted = field.ScrollSettings()
	var pause := page.get_node("PauseMenu")
	for cancel in [true, false]:
		select.bars.get_node("Header/Skins").pressed.emit()
		while not picker.visible or picker._busy:
			await process_frame
		await process_frame
		_check(picker.skin_speed.speed() == 9 and model.ScrollSpeed() == 9, "Selected package speed")
		_check(picker.direction.selected == 1 and picker.direction.get_node("Down").button_pressed
			and not picker.direction.get_node("Up").button_pressed
			and picker.get_node("%Apply").disabled, "Open in saved direction")
		if cancel:
			await _shot("downscroll")
			picker.get_node("%Compare").button_pressed = true
			await process_frame
		picker.skin_speed.get_node("Adjust/More").pressed.emit()
		_check(not picker.get_node("%Apply").disabled and model.ScrollSpeed() == 9, "Draft speed only")
		if cancel:
			var number := picker.skin_speed.get_node("Adjust/Value") as LineEdit
			number.grab_focus()
			number.text = "10.5"
			number.release_focus()
			_check(picker.skin_speed.speed() == 10.5, "Read decimal before deferred change")
		_choose(picker, "Up")
		_check(picker.preview.IsUpscroll() and not field.IsUpscroll(), "Preview only until Apply")
		if cancel:
			var pin: Control = picker.get_node("%Reference")
			_check(not pin.get_node("Backdrop/Frame/Preview").IsUpscroll(), "Pinned direction")
			await _shot("compare")
			picker.get_node("%Back").pressed.emit()
			_check(page.scroll_preferences().direction == 1, "Cancel retains saved direction")
		else:
			await _shot("upscroll")
			picker.get_node("%Apply").pressed.emit()
	_check(field.IsUpscroll() and pause.speed.get_node("%Direction").selected == 2, "Apply without reloading")
	_check(model.ScrollSpeed() == 10, "Applied speed")
	var chart: Dictionary = select._chart.duplicate()
	chart.merge({"from": 0, "to": 3800, "loop": false})
	page._begin(chart.index, chart)
	while page._state not in ["playing", "error"]:
		await process_frame
	_check(page._state == "playing" and field.IsUpscroll(), "Enter live upscroll")
	_check(model.ScrollSpeed() == 10, "Play with skin speed")
	var round_node := page.get_node("Round")
	round_node.PauseRound()
	while page._state != "paused":
		await process_frame
	pause.get_node("%Options").pressed.emit()
	while pause.skin_picker._busy:
		await process_frame
	var draft: Control = pause.skin_picker
	draft.skin_speed.get_node("Toggle").button_pressed = false
	_check(draft.skin_speed.speed() == 8 and model.ScrollSpeed() == 10, "Disable in draft")
	_check(draft.preview.IsUpscroll(), "Pause opens in upscroll")
	_choose(draft, "Auto")
	draft.display.get_node("Tilt").value = 20
	draft.get_node("%Apply").pressed.emit()
	while draft.visible:
		await process_frame
	_check(not field.IsUpscroll() and select.speed.get_node("%Direction").selected == 0, "Apply layout and direction")
	_check(model.ScrollSpeed() == 8, "Restored underlying speed")
	var saved := ConfigFile.new()
	_check(saved.load("user://mania-scroll.cfg") == OK and saved.get_value("display", "direction") == 0, "Persist direction")
	round_node.Leave()
	print("Skin scroll direction errors: ", _errors)
	quit(int(_errors != 0))
