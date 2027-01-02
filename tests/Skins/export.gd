extends SceneTree
## Isolated Windows skin panel. Exercise the embedded save picker to avoid OS input.
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(valid: bool, message: String) -> void:
	if not valid:
		push_error(message)
		_errors += 1

func _shot(name: String) -> void:
	var folder := OS.get_environment("NEKO_SHOTS")
	if folder and DisplayServer.get_name() != "headless":
		await create_timer(0.15).timeout
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(folder.path_join(name + ".png"))

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if profile.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(profile + "/"):
		push_error("Use an isolated APPDATA profile")
		quit(1)
		return
	create_timer(8.0).timeout.connect(func() -> void: quit(1))
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	TranslationServer.set_locale("zh_CN")
	var panel := load("res://pages/skins/skins.tscn").instantiate() as Control
	root.add_child(panel)
	await panel.library.Finished
	var menu := panel.get_node("%Export") as MenuButton
	var save := menu.get_node("Save") as FileDialog
	var popup := menu.get_popup()
	save.use_native_dialog = false
	panel.list.item_selected.emit(2)
	await panel.library.Finished
	await process_frame
	_check(menu.visible and not menu.disabled and popup.item_count == 5, "Missing format picker")
	_check(not panel.get_node("%Remove").visible, "Bundled skin removable")
	var importer := panel.get_node("%Import") as MenuButton
	var sources := importer.get_popup()
	_check(sources.item_count == 3, "Missing Windows import options")
	_check(importer.local_requested.is_connected(panel._import_local), "Local import is disconnected")
	await _shot("library")
	importer.show_popup()
	await process_frame
	await _shot("import")
	sources.hide()
	for index in [0, 1]:
		var picker := panel.get_node("Package" if index == 0 else "Directory") as FileDialog
		picker.use_native_dialog = false
		sources.id_pressed.emit(index)
		await process_frame
		_check(picker.visible, "Import menu did not open the correct dialog")
		picker.hide()
		await process_frame
	menu.show_popup()
	await process_frame
	await _shot("formats")
	popup.hide()
	popup.id_pressed.emit(3)
	await process_frame
	_check(save.visible and save.current_file == "Lilac Arrow 4K.msp", "Wrong default save name")
	save.current_dir = profile
	var path := profile.path_join("Lilac Arrow 4K.msp")
	save.current_file = path.get_file()
	save.get_ok_button().pressed.emit()
	var error: String = await panel.library.Finished
	_check(error.is_empty() and FileAccess.file_exists(path), "Save failed " + error)
	_check(panel.status.visible and panel.status.text.contains(path.get_file()), "Missing confirmation")
	_check(panel.browser.active.info.format == "YOKKO", "Export changed the selection")
	var drop := preload("res://bridge/FileDrop.cs").new()
	root.add_child(drop)
	drop.Inspect(PackedStringArray([path]))
	var result: Dictionary = await drop.Identified
	_check(result.skins.size() == 1 and result.songs.is_empty(), "Malody drop routed to songs")
	panel.get_node("%Compare").button_pressed = true
	panel.import_skin(path)
	error = await panel.library.Finished
	_check(error.is_empty() and panel.browser.active.info.format == "Malody V", "Cannot reopen MSP " + error)
	await process_frame
	await _shot("roundtrip")
	var remove := panel.get_node("%Remove") as Button
	for locale in ["en", "ko", "ja", "zh_CN"]:
		TranslationServer.set_locale(locale)
		await process_frame
		_check(importer.size.x == menu.size.x and not importer.get_global_rect().intersects(menu.get_global_rect()), "Footer layout " + locale)
		_check(sources.get_item_tooltip(0).contains(".msz"), "Missing Malody hint " + locale)
		_check(remove.visible and not remove.get_global_rect().intersects(menu.get_global_rect()), "Buttons overlap " + locale)
		_check(not menu.tooltip_text.contains("skins.") and menu.tooltip_text.contains("4K"), "Untranslated tooltip " + locale)
	popup.id_pressed.emit(0)
	await process_frame
	save.canceled.emit()
	save.hide()
	_check(not menu.picking() and not panel._busy, "Cancelling Save locked the picker")
	for invalid in [path.get_basename(), path + ".txt"]:
		popup.id_pressed.emit(3)
		await process_frame
		save.hide()
		save.file_selected.emit(invalid)
		await process_frame
		var issue := "issue.skin.export_format" if invalid.ends_with(".txt") else "issue.skin.export_exists"
		_check(not panel._busy and panel.status.text == tr(issue), "Unsafe save path was accepted")
	panel.get_node("%Bms").pressed.emit()
	await panel.library.Finished
	_check(not menu.visible, "BMS should not offer conversion")
	panel.get_node("%Seven").pressed.emit()
	await panel.library.Finished
	_check(menu.visible and menu.tooltip_text.contains("7K"), "7K export missing")
	importer.configure(false, false)
	_check(sources.item_count == 2 and not sources.get_item_tooltip(0).contains(".msz"), "Unsupported import options")
	panel.queue_free()
	drop.queue_free()
	await process_frame
	print("Skin export UI errors: ", _errors)
	quit(1 if _errors else 0)
