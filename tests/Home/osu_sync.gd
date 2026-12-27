extends SceneTree
## Use a temporary APPDATA. Set NEKO_OSU_PROFILE for a read-only local smoke check.
const Keys := preload("res://app/shortcuts.gd")
const Sync := preload("res://app/osu_sync.gd")
var errors := 0
var safe := true

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, label: String) -> void:
	if not ok:
		errors += 1
		printerr(label)

func _write(path: String, body: String) -> void:
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string(body)
	file.close()

func _capture(label: String) -> void:
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://" + label + ".png")

func _run() -> void:
	var isolated := OS.get_environment("NEKO_ISOLATED_SETTINGS").replace("\\", "/")
	if isolated.is_empty() or not OS.get_user_data_dir().replace("\\", "/").begins_with(isolated + "/"):
		printerr("Set NEKO_ISOLATED_SETTINGS and APPDATA to the same temporary directory")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	var external := OS.get_environment("NEKO_OSU_PROFILE")
	var path := external
	var cfg := "ManiaLayouts4K = Z X OemPeriod OemQuestion\nManiaLayouts7K = A S D Space L Oem1 Oem7\nkeyQuickRetry = Ctrl+Shift+R\nkeyToggleMods = Ctrl+G\nkeyIncreaseSpeed = F9\nDimLevel = 82\nVideo = 0\nStoryboard = 1\nVolumeMusic = 32\nVolumeEffect = 16\nManiaSpeed = 27\nUniversalOffset = 12\nSkin = Test\n"
	if not external:
		cfg = cfg.replace("Z X", "Z|MouseLeft|Q X").replace("Ctrl+G", "Ctrl+G|XButton1|Ctrl+WheelUp")
		path = ProjectSettings.globalize_path("user://stable/osu!.fixture.cfg")
		var skin := path.get_base_dir().path_join("Skins/Test")
		DirAccess.make_dir_recursive_absolute(skin)
		DirAccess.make_dir_recursive_absolute(path.get_base_dir().path_join("Songs"))
		_write(path.get_base_dir().path_join("osu!.db"), "")
		_write(path, cfg)
		_write(skin.path_join("skin.ini"), "[General]\nName: Test\n[Mania]\nKeys: 4\nColumnWidth: 42\n[Mania]\nKeys: 7\nColumnWidth: 38\n")
		_write(skin.path_join("skin-alt.ini"), "[Mania]\nKeys: 4\nColumnWidth: 46")
		var tap := Image.create(4, 4, false, Image.FORMAT_RGBA8)
		tap.fill(Color.WHITE)
		tap.save_png(skin.path_join("mania-note1.png"))
	var drawer = load("res://pages/settings/drawer.tscn").instantiate()
	drawer.hide()
	root.add_child(drawer)
	drawer.shortcuts.source = path
	drawer.visuals = preload("res://app/play_visuals.gd").new(true)
	drawer.tuning = preload("res://app/play_tuning.gd").new()
	var skins := preload("res://app/SkinLibrary.cs").new()
	root.add_child(skins)
	var speed := preload("res://app/play_speed.gd").new()
	root.add_child(speed)
	var scroll := preload("res://bridge/ScrollSpeedBridge.cs").new()
	speed.bind(scroll, [])
	var model := Sync.new()
	root.add_child(model)
	drawer.osu_sync = model
	model.changed.connect(drawer.synced)
	model.bind(drawer.shortcuts, drawer.visuals, drawer.tuning, skins, speed, func(): return safe)
	drawer.open(0.55, false, false, true, 0.68, 0.68, 0.55)
	await process_frame
	await _capture("drawer")
	drawer.get_node("%OsuSync").pressed.emit()
	var panel = drawer._editor
	var reply: Array = await model.source.Inspected
	await process_frame
	_check(not reply[1] and not panel.get_node("%Apply").disabled, "read profile " + str(reply[1]))
	if reply[1]:
		quit(1)
		return
	var data: Dictionary = reply[0]
	_check(data.file.replace("\\", "/") == path.replace("\\", "/"), "preferred source")
	_check(data.bindings.has("4K") and data.bindings.has("7K"), "complete layouts")
	_check(not data.skin.is_empty(), "active skin " + data.skin_error)
	_check(data.speed > 0, "mania speed")
	_check(drawer.shortcuts.values == Keys.DEFAULTS, "read only until confirmation")
	await _capture("osu")
	for id in ["library", "mix", "offset"]:
		panel._rows[id].get_node("Toggle").button_pressed = id != "library"
	panel.get_node("%Apply").pressed.emit()
	var done: Array = await model.completed
	print("groups ", model.selected, " errors ", done[0], " skipped ", done[1])
	_check(done[0].is_empty() and done[1].is_empty(), "sync all")
	var files := DirAccess.get_files_at("user://skins")
	print("catalog ", data.catalog.size(), " imported ", model.catalog_report.get("added", 0),
		" failed ", model.catalog_report.get("errors", []).size(), " files ", files.size())
	_check("catalog" in model.selected and model.catalog_report.get("added", 0) >= 1, "full catalog selected")
	_check(files.size() == model.catalog_report.added + 1, "active skin reuses imported package")
	_check(drawer.shortcuts.lanes(4) == data.bindings["4K"] and scroll.ScrollSpeed() == data.speed, "active values")
	var restored := Keys.new()
	restored.restore()
	_check(restored.values == drawer.shortcuts.values, "restore keys and modifiers")
	if external:
		print("shortcut groups ", panel._profile.bindings.size(), " / multi-actions ", restored.values.keys().filter(
			func(id): return id not in Keys.BANKS and restored.values[id].size() > 1).size())
	if not external:
		_check(files.size() == 3, "all presets, including inactive skin-alt.ini")
		_check(restored.additional(4).size() == 4, "extra lane keys persisted")
		var mouse := InputEventMouseButton.new()
		mouse.button_index = MOUSE_BUTTON_XBUTTON1
		_check(restored.selection_action(mouse) == "mods", "additional mouse binding")
		mouse.button_index = MOUSE_BUTTON_WHEEL_UP
		mouse.ctrl_pressed = true
		_check(restored.selection_action(mouse) == "mods", "wheel and keyboard modifier")
		mouse.ctrl_pressed = false
		_check(restored.selection_action(mouse).is_empty(), "wheel without modifier unaffected")
		var e := InputEventKey.new()
		e.keycode = KEY_G
		e.ctrl_pressed = true
		_check(restored.selection_action(e) == "mods", "exact chord")
		e.ctrl_pressed = false
		_check(restored.selection_action(e).is_empty(), "plain letter reserved for search")
		_check(drawer.tuning.value("global") == 12 and drawer.tuning.value("music") == 32, "offset and volume")
		_check(drawer.visuals.dim == 82 and not drawer.visuals.video, "visual preferences")
		var selection = JSON.parse_string(FileAccess.get_file_as_string("user://skins/selection.json"))
		_check(selection.Four == selection.Seven and selection.Four != "00000000-0000-0000-0000-000000000000", "both modes")
		panel.get_node("%Apply").pressed.emit()
		await model.completed
		_check(DirAccess.get_files_at("user://skins") == files, "no duplicate package")
		panel.get_node("%Cancel").pressed.emit()
		await process_frame
		var resumed := Sync.new()
		root.add_child(resumed)
		resumed.bind(restored, drawer.visuals, drawer.tuning, skins, speed, func(): return false)
		_check(resumed.automatic and "catalog" in resumed.selected and resumed._previous.catalog.entries == data.catalog,
			"restart restores library sync and source revisions")
		resumed.queue_free()
		await process_frame
		_write(path, cfg.replace("27", "31").replace("F9", "F8"))
		safe = false
		await model.check()
		_check(scroll.ScrollSpeed() == 27, "defer in gameplay")
		safe = true
		await model.check()
		_check(scroll.ScrollSpeed() == 31 and drawer.shortcuts.values.faster == [KEY_F8], "follow source changes")
		speed.import_mania(29)
		await model.check()
		_check(scroll.ScrollSpeed() == 29, "unchanged source preserves local edits")
		var changed := path.get_base_dir().path_join("Skins/Second")
		DirAccess.make_dir_recursive_absolute(changed)
		_write(changed.path_join("skin.ini"), "[General]\nName: Second\n[Mania]\nKeys: 4\nColumnWidth: 56\n")
		DirAccess.copy_absolute(path.get_base_dir().path_join("Skins/Test/mania-note1.png"), changed.path_join("mania-note1.png"))
		await model.check()
		_check(model.catalog_report.added == 1 and model.catalog_report.duplicates == 0 and DirAccess.get_files_at("user://skins").size() == 4,
			"automatically add only the new inactive skin")
		_check(JSON.parse_string(FileAccess.get_file_as_string("user://skins/selection.json")) == selection, "library import preserves selection")
		_write(path, cfg.replace("Test", "Second").replace("F9", "F8"))
		await model.check()
		var swapped = JSON.parse_string(FileAccess.get_file_as_string("user://skins/selection.json"))
		_check(swapped.Four != selection.Four and swapped.Seven == selection.Seven, "auto-change only the supported mode")
		_write(path, cfg.replace("Test", "../invalid").replace("F9", "F8"))
		await model.check()
		_check(model.last_problem != "" and JSON.parse_string(FileAccess.get_file_as_string("user://skins/selection.json")) == swapped,
			"invalid skin leaves the current selection intact")
		_write(path, cfg.replace("F9", "Space").replace("Z|MouseLeft|Q X", "D F"))
		await model.check()
		_check(drawer.shortcuts.values.faster == [KEY_F8] and drawer.shortcuts.lanes(4)[0] == KEY_D and drawer.shortcuts.additional(4).is_empty(), "isolate a conflict, remove stale bindings")
		var broken := path.get_base_dir().path_join("Skins/Broken")
		DirAccess.make_dir_recursive_absolute(broken)
		_write(broken.path_join("skin.ini"), "invalid")
		_write(changed.path_join("skin-alt.ini"), "[Mania]\nKeys: 4\nColumnWidth: 55\n")
		await model.check()
		_check(model.catalog_report.added == 1 and model.catalog_report.errors.size() == 1,
			"one failed package does not block updates to another")
		var updated := DirAccess.get_files_at("user://skins")
		DirAccess.remove_absolute(changed.path_join("skin-alt.ini"))
		await model.check()
		_check(DirAccess.get_files_at("user://skins") == updated, "source deletion preserves local presets")
		model.stop()
		_write(path, cfg)
		await model.check()
		_check(drawer.shortcuts.lanes(4)[0] == KEY_D, "disconnect")
	print("osu sync errors: ", errors)
	quit(int(errors > 0))
