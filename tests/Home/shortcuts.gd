extends SceneTree
## Windows .NET. No player settings, chart scan or audio output required.
const Profile := preload("res://app/shortcuts.gd")
var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, label: String) -> void:
	if not ok:
		errors += 1
		printerr(label)

func _key(code: Key, physical := KEY_NONE) -> void:
	for down in [true, false]:
		var e := InputEventKey.new()
		e.pressed = down
		e.keycode = code
		e.physical_keycode = physical
		root.push_input(e, true)

func _run() -> void:
	root.size = Vector2i(1280, 720)
	var drawer = load("res://pages/settings/drawer.tscn").instantiate()
	drawer.hide()
	root.add_child(drawer)
	drawer.shortcuts = Profile.new()
	drawer.open(0.55, false, false, true, 0.68, 0.68, 0.55)
	await process_frame
	drawer.list.navigate(3)
	await process_frame
	_check(drawer.get_node("%Tabs/Keyboard").button_pressed, "Keyboard tab")
	drawer.get_node("%EditKeys").pressed.emit()
	var ui = drawer.get_node("Shortcuts")
	await process_frame
	_check(ui.get_node("Card").get_global_rect().encloses(ui.get_node("%Apply").get_global_rect()), "Apply fits")
	for id in Profile.DEFAULTS:
		_check(ui._buttons.has(id), "Editable binding " + id)
	ui._buttons.replay_menu[0].pressed.emit()
	var chord := InputEventKey.new()
	chord.keycode = KEY_H
	chord.ctrl_pressed = true
	chord.pressed = true
	root.push_input(chord, true)
	_check(ui._draft.replay_menu == [KEY_MASK_CTRL | KEY_H], "Edit a replay chord")
	ui._buttons.replay_menu[0].pressed.emit()
	_key(KEY_DELETE)
	_check(ui._draft == Profile.DEFAULTS, "Clear an optional shortcut")
	ui.get_node("%AddBinding").button_pressed = true
	var mouse := InputEventMouseButton.new()
	mouse.button_index = MOUSE_BUTTON_XBUTTON2
	mouse.pressed = true
	ui._buttons.mods[0].pressed.emit()
	root.push_input(mouse, true)
	_check(ui._draft.mods == [KEY_F1, Profile.input_code(mouse)], "Capture an extra mouse binding")
	ui._buttons.mods[0].pressed.emit()
	_key(KEY_DELETE)
	ui._buttons["4K"][0].pressed.emit()
	root.push_input(mouse, true)
	_check(ui._draft.get("4K:0") == [Profile.input_code(mouse)], "Add a mouse button to a lane")
	ui._buttons["4K"][0].pressed.emit()
	_key(KEY_DELETE)
	ui.get_node("%AddBinding").button_pressed = false
	_check(ui._draft == Profile.DEFAULTS, "Removing the last extra keeps primary keys")
	ui._buttons["4K"][0].pressed.emit()
	_key(KEY_A, KEY_F)
	_check(ui._draft["4K"] == [KEY_F, KEY_D, KEY_J, KEY_K], "Physical lane swap")
	ui._buttons.retry[0].pressed.emit()
	_key(KEY_D)
	_check(ui.get_node("%Apply").disabled, "Retry cannot take over a lane")
	ui._buttons.retry[0].pressed.emit()
	_key(KEY_ESCAPE)
	_check(ui.visible and not ui._target, "Escape cancels capture")
	ui.get_node("%Reset").pressed.emit()
	_check(ui._draft == Profile.DEFAULTS, "Reset")
	ui._buttons.center_alt[0].pressed.emit()
	_key(KEY_SPACE)
	_check(ui.get_node("%Apply").disabled, "Duplicate center binding")
	ui._buttons.center_alt[0].pressed.emit()
	_key(KEY_F3)
	_check(ui.get_node("%Apply").disabled, "Alternate conflicts with speed shortcut")
	ui._buttons.center_alt[0].pressed.emit()
	_key(KEY_DELETE)
	_check(ui._draft == Profile.DEFAULTS and not ui.get_node("%Apply").disabled, "Clear alternate")
	ui.get_node("%Bms").button_pressed = true
	await process_frame
	_check(ui.get_node("%Decks").visible and not ui.get_node("%Groups").visible, "BMS bindings")
	_check(ui._buttons["9K"].size() == 9 and ui.profile.lanes(9)[4] == KEY_SPACE, "BMSON 9K bindings")
	_check(ui.get_node("Card").get_global_rect().encloses(ui.get_node("%Apply").get_global_rect()), "BMS fits")
	ui._buttons.scratch[0].pressed.emit()
	_key(KEY_D)
	_check(ui.get_node("%Apply").disabled, "Conflicting SP scratch")
	ui.get_node("%Reset").pressed.emit()
	ui.get_node("%Bms").button_pressed = false
	var temp := FileAccess.create_temp(FileAccess.READ_WRITE, "osu", "cfg")
	temp.store_string("ManiaLayouts4K = Z X OemPeriod OemQuestion\nManiaLayouts7K = A S D Space L Oem1 Oem7\nkeyQuickRetry = Oemtilde\nkeyPause = Back\nkeyIncreaseSpeed = F8\nManiaLayouts4KSplit = A B C D\n")
	var path := temp.get_path_absolute()
	temp.close()
	await ui.read_profile(path)
	_check(ui._draft["4K"] == [KEY_Z, KEY_X, KEY_PERIOD, KEY_SLASH], "Stable 4K punctuation")
	_check(ui._draft["7K"] == [KEY_A, KEY_S, KEY_D, KEY_SPACE, KEY_L, KEY_SEMICOLON, KEY_APOSTROPHE], "Stable 7K")
	_check(ui._draft.retry == [KEY_QUOTELEFT] and ui._draft.faster == [KEY_F8] and ui._draft.pause == [KEY_BACKSPACE], "Stable shortcuts")
	_check(drawer.shortcuts.values == Profile.DEFAULTS, "Import remains a draft")
	var saved := FileAccess.create_temp(FileAccess.READ_WRITE, "neko", "cfg")
	var file := saved.get_path_absolute()
	saved.close()
	var legacy := ConfigFile.new()
	legacy.set_value("bindings", "online", [KEY_D])
	legacy.set_value("bindings", "mods", [KEY_F6])
	legacy.set_value("bindings", "retry", [KEY_F7])
	legacy.set_value("bindings", "slower", [KEY_F8])
	legacy.set_value("bindings", "faster", [KEY_F9])
	legacy.set_value("bindings", "random", [KEY_F10])
	legacy.save(file)
	var migrated := Profile.new()
	migrated.restore(file)
	_check(not ui._buttons.has("online") and migrated.values.download == [KEY_D],
			"Retired home binding does not reserve the download key")
	_check(migrated.values.mods == [KEY_F6] and migrated.values.retry == [KEY_F7] and
			migrated.values.offset[0] > KEY_F11 and Profile.conflict(migrated.values).is_empty(),
			"Missing offset binding preserves legacy shortcuts and skips fullscreen")
	var profile := Profile.new()
	ui._buttons.center_alt[0].pressed.emit()
	_key(KEY_V)
	_check(profile.apply(ui._draft, ui._source, file, true, 2), "Save isolated profile")
	var restored := Profile.new()
	restored.restore(file)
	_check(restored.values == ui._draft and restored.source == ui._source, "Restore keys and sync source")
	_check(restored.center_alt(7) == KEY_V and restored.center_alt(4) == KEY_NONE and
		restored.lanes(7).size() == 7 and KEY_V in restored.bound_keys(7), "Second center key is not an extra lane")
	_check(restored.auto_scratch and restored.scratch_axis == 2, "BMS settings")
	for width in Profile.WIDTHS:
		var row := restored.lanes(width)
		_check(row.size() == width and Array(row).all(func(key): return row.count(key) == 1), "Unique keys %d" % width)
	_key(KEY_ESCAPE)
	_check(not drawer.editing_keys and drawer.shortcuts.values == Profile.DEFAULTS, "Cancel import")
	drawer.queue_free()
	await process_frame

	var play = load("res://pages/play/play.tscn").instantiate()
	root.add_child(play)
	play.get_node("Mods").preview = true
	restored.values.mods = [KEY_F6]
	play._bind_keys(restored)
	var select = play.get_node("Select")
	_check(not play.has_node("Online") and not play.has_node("Overlay/Card/Community")
			and not select.bars.has_node("Header/Community"), "Local selection and results")
	_check(select.shortcuts.lanes(4) == PackedInt32Array([KEY_Z, KEY_X, KEY_PERIOD, KEY_SLASH]),
		"Selection keeps the imported lane bindings for play")
	select.bars.query.grab_focus()
	_key(KEY_F6)
	_check(not play.get_node("Mods").visible, "Typing suppresses shortcuts")
	select.bars.query.release_focus()
	_key(KEY_F1)
	_check(not play.get_node("Mods").visible, "Old binding removed")
	_key(KEY_F6)
	_check(play.get_node("Mods").visible, "Rebound Mods opens")
	_key(KEY_F6)
	_check(not play.get_node("Mods").visible, "Rebound Mods closes")
	play.queue_free()
	await process_frame
	var home = load("res://pages/home/home.tscn").instantiate()
	root.add_child(home)
	var menu := home.get_node("Menu") as Control
	_key(KEY_L)
	_check(not home.sheet.visible and not menu.has_node("Online"), "No lobby shortcut or menu entry")
	menu.get_node("Editor").grab_focus()
	_key(KEY_DOWN)
	_check(menu.selected_entry == menu.get_node("Download"), "Download follows Editor")
	var starts := []
	home.play_requested.connect(func() -> void: starts.append(true))
	_key(KEY_P)
	_check(starts.is_empty(), "First P selects Play")
	_key(KEY_P)
	_check(starts.size() == 1, "Second P opens solo selection")
	home.queue_free()
	await process_frame
	print("Shortcuts: %d errors" % errors)
	quit(1 if errors else 0)
