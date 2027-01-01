extends SceneTree
## Real home → settings → mounted song picker, with a disposable stable fixture.
var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		errors += 1
		printerr(message)

func _run() -> void:
	var isolated := OS.get_environment("NEKO_ISOLATED_SETTINGS").replace("\\", "/")
	if isolated.is_empty() or not OS.get_user_data_dir().replace("\\", "/").begins_with(isolated + "/"):
		printerr("Set NEKO_ISOLATED_SETTINGS and APPDATA to the same temporary directory")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	var folder := isolated.path_join("osu!")
	var songs := folder.path_join("Songs/Sync")
	DirAccess.make_dir_recursive_absolute(songs)
	FileAccess.open(folder.path_join("osu!.exe"), FileAccess.WRITE).close()
	var path := folder.path_join("osu!.test.cfg")
	FileAccess.open(path, FileAccess.WRITE).store_string("ManiaLayouts4K = A S K L\nkeyToggleMods = Ctrl+Shift+G|XButton2\nManiaSpeed = 25\n")
	FileAccess.open(songs.path_join("sample.osu"), FileAccess.WRITE).store_buffer(FileAccess.get_file_as_bytes("res://assets/audio/blue_signal_4k.osu"))
	FileAccess.open(songs.path_join("blue_signal.ogg"), FileAccess.WRITE).close()
	var profile := preload("res://app/shortcuts.gd").new()
	profile.apply(profile.values, path)
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	var home := app.get_node("Home")
	home._level(0.0, true, false)
	home._set_motion(false, false)
	var drawer: Control = home.settings
	var model: Node = drawer.osu_sync
	await model.offered
	await process_frame
	var offer := home.get_node("OsuOffer")
	_check(offer.visible and not drawer.visible, "non-blocking prompt")
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://offer.png")
	offer.get_node("%Configure").pressed.emit()
	await model.source.Inspected
	var panel: Control = drawer._editor
	_check(panel._profile.client == "osu!stable" and "library" in panel._choices(), "offer opens the right installation")
	_check("skin" in panel._choices(), "can follow future custom skins")
	panel.get_node("%Automatic").button_pressed = false
	_check("skin" not in panel._choices(), "one-time import skips an absent skin")
	panel.get_node("%Cancel").pressed.emit()
	await process_frame
	_check(not model.automatic and drawer.shortcuts.values["4K"][0] == KEY_D, "cancel leaves original bindings")
	drawer.get_node("%OsuSync").pressed.emit()
	await model.source.Inspected
	panel = drawer._editor
	panel._rows.actions.get_node("Expand").button_pressed = true
	_check(panel.get_node("%Rows/ActionList").visible, "expand shortcuts")
	panel.get_node("%Apply").pressed.emit()
	var deadline := Time.get_ticks_msec() + 2600
	var page := app.get_node("Play/Select")
	while page._chart.is_empty() and Time.get_ticks_msec() < deadline:
		await process_frame
	_check(not drawer.visible and page.is_visible_in_tree() and not page._chart.is_empty(), "mount and open picker")
	_check(model.automatic and page.shortcuts.lanes(4) == PackedInt32Array([KEY_A, KEY_S, KEY_K, KEY_L]), "live lane mapping")
	_check(app.get_node("Play/Catalog").Folders().size() == 1, "one new link")
	var key := InputEventKey.new()
	key.keycode = KEY_G
	key.ctrl_pressed = true
	key.shift_pressed = true
	key.pressed = true
	root.push_input(key, true)
	_check(app.get_node("Play/Mods").visible, "synced chord takes precedence in selection")
	root.push_input(key, true)
	_check(not app.get_node("Play/Mods").visible, "synced chord closes Mods")
	var mouse := InputEventMouseButton.new()
	mouse.button_index = MOUSE_BUTTON_XBUTTON2
	mouse.pressed = true
	root.push_input(mouse, true)
	_check(app.get_node("Play/Mods").visible, "alternative side button opens Mods")
	root.push_input(mouse, true)
	_check(not app.get_node("Play/Mods").visible, "alternative side button closes Mods")
	app.queue_free()
	await process_frame
	print("osu onboarding errors: ", errors)
	quit(int(errors > 0))
