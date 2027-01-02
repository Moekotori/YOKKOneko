extends SceneTree
## Use an empty temporary APPDATA with NEKO_ISOLATED_LIBRARY pointing to it.
const Profiles := preload("res://app/hud_profiles.gd")
var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		errors += 1

func _click(button: BaseButton) -> void:
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		event.position = button.get_global_transform_with_canvas() * (button.size * 0.5)
		root.push_input(event, true)

func _open(panel: Control) -> Control:
	var button: Button = panel.get_node("%EditHud")
	_check(button.is_visible_in_tree() and not button.disabled, "layout action available")
	button.grab_focus()
	_click(button)
	await process_frame
	var editor: Control = panel.get_node("HudEditor")
	var chooser: Control = editor.get_node("%SkinChooser")
	while chooser.busy:
		await process_frame
	_check(not chooser._failed and editor._draft.skin == panel.browser.active.info.id,
		"editor follows the previewed skin")
	_check(not panel.preview.is_processing(), "background preview suspended")
	return editor

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if profile.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(profile + "/"):
		quit(1)
		return
	create_timer(6.0).timeout.connect(func() -> void:
		push_error("HUD skin entry timed out")
		quit(1))
	root.size = Vector2i(2560, 1440)
	var app: Node = load("res://app/windows.tscn").instantiate()
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	var panel := app.get_node("Skins") as Control
	panel.open()
	await panel.library.Finished
	panel.get_node("%Seven").pressed.emit()
	await panel.library.Finished
	panel.get_node("%Compare").button_pressed = true
	await process_frame
	var editor := await _open(panel)
	var skin: String = panel.browser.active.info.id
	var toggle: CheckButton = editor.get_node("%DanToggle")
	_check(editor._draft.mode == 7 and not toggle.button_pressed, "start in 7K with dan off")
	_click(toggle)
	_check(editor.get_node("%Field/DanMeter").visible and editor._draft.selected == "DanMeter", "enable and select")
	editor._step(false)
	_check(not toggle.button_pressed, "undo updates switch")
	editor._step(true)
	_check(toggle.button_pressed, "redo updates switch")
	editor.get_node("%Apply").pressed.emit()
	await process_frame
	_check(panel.preview.is_processing() and panel.get_node("%Compare").button_pressed and
		Profiles.new(true).uses_panel(7, skin, "DanMeter") and not Profiles.new(true).uses_panel(4, skin, "DanMeter"),
		"apply returns to comparison and only changes 7K")
	panel.get_node("%Bms").pressed.emit()
	await panel.library.Finished
	await process_frame
	editor = await _open(panel)
	_check(editor._draft.mode == 0 and editor._other_keys == panel.preview.PreviewKeys(), "BMS preview lane count")
	editor.close()
	await panel._close()
	await app._enter_play("@builtin")
	var select := app.get_node("Play/Select")
	while select._busy() or select._chart.is_empty():
		await process_frame
	select._skins()
	panel = app.get_node("Play/SkinPicker")
	while panel._busy:
		await process_frame
	var original: String = panel.browser.active.info.id
	panel.list.item_selected.emit(1)
	while panel._busy:
		await process_frame
	var draft: String = panel.browser.active.info.id
	_check(original != draft, "preview another skin without applying")
	editor = await _open(panel)
	_check(editor._draft.mode == select._chart.keys, "use the chart key count")
	_click(editor.get_node("%DanToggle"))
	editor.close()
	await process_frame
	_check(panel.browser.active.info.id == draft and not panel.get_node("%Apply").disabled and
		not Profiles.new(true).uses_panel(select._chart.keys, draft, "DanMeter"), "cancel preserves the skin draft")
	panel.close()
	_check(select.can_process(), "return to song selection")
	print("HUD skin entry: %d errors" % errors)
	quit(int(errors != 0))
