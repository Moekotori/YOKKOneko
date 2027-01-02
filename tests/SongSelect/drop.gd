extends SceneTree
## Exercise the real window signal and C# importers with a disposable APPDATA.

var _errors := 0
var _deadline: int

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_errors += 1

func _wait(ready: Callable, message: String) -> bool:
	while not ready.call() and Time.get_ticks_msec() < _deadline:
		await process_frame
	if ready.call():
		return true
	push_error(message)
	quit(1)
	return false

func _zip(path: String, entries: Dictionary) -> void:
	var zip := ZIPPacker.new()
	_check(zip.open(path) == OK, "Create fixture")
	for key in entries:
		zip.start_file(key)
		zip.write_file(entries[key])
		zip.close_file()
	zip.close()

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if profile.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(profile + "/"):
		push_error("Set APPDATA and NEKO_ISOLATED_LIBRARY to the same temporary directory")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	# Measure the drop from a ready window, including any in-flight menu audio open.
	_deadline = Time.get_ticks_msec() + 4500
	create_timer(5.0).timeout.connect(func() -> void:
		push_error("Missing drop completion")
		quit(1))
	var folder := profile.path_join("散谱")
	DirAccess.make_dir_recursive_absolute(folder)
	var chart := folder.path_join("waterfall.osu")
	var data := FileAccess.get_file_as_bytes("res://assets/audio/waterfall_7k.osu")
	FileAccess.open(chart, FileAccess.WRITE).store_buffer(data)
	FileAccess.open(folder.path_join("waterfall.ogg"), FileAccess.WRITE).close()
	var pack := profile.path_join("曲包.ZIP")
	_zip(pack, {"set/blue.osu": FileAccess.get_file_as_bytes("res://assets/audio/blue_signal_4k.osu"),
		"set/blue_signal.ogg": PackedByteArray()})
	var bad := profile.path_join("bad.osz")
	FileAccess.open(bad, FileAccess.WRITE).store_string("invalid archive")
	var other := profile.path_join("readme.txt")
	FileAccess.open(other, FileAccess.WRITE).close()
	root.files_dropped.emit(PackedStringArray([other]))
	if not await _wait(func(): return app.get_node("DropNotice").visible, "Unsupported drop was silent"):
		return
	# Registered after the window's handler. A menu stream still opening must
	# not defer navigation until its audio completion signal.
	app.get_node("Drop").Identified.connect(func(_files: Dictionary) -> void:
		_check(app._play != null, "Picker waited for home autoplay"), CONNECT_ONE_SHOT)
	root.files_dropped.emit(PackedStringArray([pack, folder, bad, other, pack]))
	if not await _wait(func(): return app._play != null, "Home drop did not open PLAY"):
		return
	var page := app.get_node("Play/Select")
	var catalog := app.get_node("Play/Catalog")
	page.get_node("Listen").paused = true
	if not await _wait(func(): return not page._busy(), "Batch timed out"):
		return
	_check(catalog.ActiveSource() == "@all" and catalog.Folders().size() == 2, "Invalid or duplicate source persisted")
	_check(page._count == 2 and page._chart.get("title") == "Blue Signal", "Failed to focus the first dropped song")
	var feedback := page.status.get_node("Catalog") as Control
	_check(feedback.visible and feedback.message.text.contains("2") and feedback.message.text.contains("bad.osz"),
		"Missing batch totals or failed archive")
	root.files_dropped.emit(PackedStringArray([bad]))
	await catalog.Scanned
	await catalog.Listed
	_check(not catalog.DropAccepted and page._count == 2 and catalog.Folders().size() == 2, "Bad pack replaced the library")
	root.files_dropped.emit(PackedStringArray([chart]))
	await catalog.Scanned
	await catalog.Listed
	_check(catalog.ActiveSource() == "@all" and page._count == 2 and page._chart.get("keys") == 7,
		"Single chart should focus the difficulty without hiding the other song")
	page.manage_library()
	page.get_node("LibraryPanel/%Rows").get_child(2).activated.emit()
	await catalog.Listed
	_check(catalog.ActiveSource().get_file() == chart.get_file() and page._count == 1,
		"Explicitly opening a source should still isolate it")
	var builtin: BaseButton = page.popups.get_node("Sources/BuiltIn")
	var single: String = catalog.ActiveSource()
	builtin.pressed.emit()
	await catalog.Listed
	_check(catalog.ActiveSource() == "@builtin" and builtin.caption == "select.return_library",
		"Built-in songs offer a direct return to the mounted library")
	builtin.pressed.emit()
	await catalog.Listed
	_check(catalog.ActiveSource() == single and page._count == 1 and builtin.caption == "select.demos",
		"Return to the previous source without opening a picker")
	var osz := profile.path_join("new.osz")
	var imported := FileAccess.get_file_as_string("res://assets/audio/blue_signal_4k.osu").replace("Blue Signal", "Imported")
	_zip(osz, {"new.osu": imported.to_utf8_buffer(), "blue_signal.ogg": PackedByteArray()})
	root.files_dropped.emit(PackedStringArray([osz]))
	await catalog.Scanned
	await catalog.Listed
	_check(catalog.ActiveSource() == "@all" and page._count == 3 and page._chart.get("title") == "Imported",
		"Dropping one OSZ should keep the library visible and focus the imported song")
	page.manage_library()
	root.files_dropped.emit(PackedStringArray([pack]))
	await catalog.Scanned
	await catalog.Listed
	_check(not page.get_node("LibraryPanel").visible and catalog.ActiveSource() == "@all"
		and page._count == 3 and catalog.Folders().size() == 4, "Panel drop should combine, with no repeated charts")
	var selected: String = page._chart.title
	builtin.pressed.emit()
	await catalog.Listed
	page.bars.get_node("Footer/Back").pressed.emit()
	await catalog.Listed
	_check(catalog.ActiveSource() == "@all" and page._chart.title == selected, "Back restores combined selection")
	var skin := profile.path_join("皮肤.zip")
	var pixel := Image.create(4, 4, false, Image.FORMAT_RGBA8)
	pixel.fill(Color.WHITE)
	_zip(skin, {"test/skin.ini": "[General]\nName: Drop\n[Mania]\nKeys:4\n".to_utf8_buffer(),
		"test/mania-note1.png": pixel.save_png_to_buffer()})
	var panel := app.get_node("Skins")
	root.files_dropped.emit(PackedStringArray([skin]))
	if not await _wait(func(): return panel.visible and not panel._busy, "Skin ZIP was sent to the song scanner"):
		return
	var installed_count: int = panel.list.item_count
	_check(panel.browser.active.info.name == "Drop" and not page.can_process(), "Skin did not load on top of selection")
	var copy := profile.path_join("copy.osk")
	DirAccess.copy_absolute(skin, copy)
	root.files_dropped.emit(PackedStringArray([skin, copy]))
	await panel.library.Finished
	_check(panel.list.item_count == installed_count and panel.status.text.contains("2"), "Batch skin drop failed to skip duplicates")
	panel._close()
	_check(page.can_process() and page._count == 3, "Skin dialog failed to restore selection")
	page.get_node("Browse").file_selected.emit(chart)
	await catalog.Listed
	_check(catalog.ActiveSource() == "@all" and page._count == 3 and page._chart.get("keys") == 7,
		"File picker should focus the selected chart in the combined library")
	var identity: String = page._chart.identity
	var saved: PackedStringArray = catalog.Folders()
	page.suspend()
	root.files_dropped.emit(PackedStringArray([folder]))
	await process_frame
	_check(not page._browser.loading and catalog.Folders() == saved, "A suspended page handled a drop")
	app.queue_free()
	await process_frame
	var fresh := preload("res://bridge/SongCatalog.cs").new()
	root.add_child(fresh)
	fresh.Scan("@restore", "")
	await fresh.Scanned
	_check(fresh.ActiveSource() == "@all" and fresh.Folders() == saved and fresh.LibrarySummary().charts == 3,
		"Reopening lost dropped sources or reintroduced duplicates")
	fresh.Filter("", 0, 0, 0, fresh.FocusGroup(), -1, 0, fresh.FocusChart(), false)
	var listed: Array = await fresh.Listed
	_check(listed[0] == 3 and listed[1] >= 0 and fresh.Level(listed[1], 0).identity == identity,
		"Reopening should keep the imported difficulty selected")
	fresh.queue_free()
	await process_frame
	print("Window drop checks: %d errors" % _errors)
	quit(1 if _errors else 0)
