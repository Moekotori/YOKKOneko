extends SceneTree
## Exercise the real selection surface without scanning or opening an audio device.
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, description: String) -> void:
	if not ok:
		_errors += 1
		push_error(description)

func _run() -> void:
	TranslationServer.set_locale("zh_CN")
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	await process_frame
	var preview := preload("res://dev/song_select_preview.tscn").instantiate()
	root.add_child(preview)
	var stack := preview.get_node("Select").status as Control
	var scan := stack.get_node("Scan") as Control
	var replay := stack.get_node("Replay") as Control
	var rating := stack.get_node("Rating") as Control
	var catalog := stack.get_node("Catalog") as Control
	stack.begin(false)
	stack.catalog("", [])
	stack.rating(1, 12)
	stack.rating(0, 0)
	_check(not scan.visible and not rating.visible, "Flash on fast task")
	stack.catalog("library.partial", [120])
	stack.rating(2, 12)
	stack.notice("replays.result", [4, 2, 0])
	await create_timer(0.36).timeout
	stack.catalog("library.partial", [240])
	stack.rating(9, 12)
	await create_timer(0.2).timeout
	_check(scan.visible and scan.message.text.contains("240") and rating.visible and replay.visible,
		"Independent progress and import result")
	_check(not scan.get_global_rect().intersects(rating.get_global_rect()) and
		not rating.get_global_rect().intersects(replay.get_global_rect()), "Cards overlap")
	var selection := preview.get_node("Select")
	_check(not stack.get_global_rect().intersects(selection.info.get_node("Scores").get_global_rect()) and
		not stack.get_global_rect().intersects(selection.carousel.get_global_rect()), "Stack blocks the lists")
	var capture := OS.get_environment("NEKO_NOTICE_PREVIEW")
	if capture:
		await RenderingServer.frame_post_draw
		_check(root.get_texture().get_image().save_png(capture) == OK, "Preview capture")
	scan.get_node("Row/Close").pressed.emit()
	stack.catalog("library.partial", [345])
	_check(not scan.visible and scan.get_node("Delay").is_stopped(), "Dismissed progress reopened")
	stack.catalog(JSON.stringify(["issue.file", "Test.osu", "issue.system.folder"]), [])
	stack.rating(0, 0)
	stack.notice("replays.partial", [])
	_check(catalog.visible and not rating.visible and replay.visible, "Replay hid catalog error")
	for locale in ["en", "ko", "ja", "zh_CN"]:
		TranslationServer.set_locale(locale)
		await process_frame
		await process_frame
		_check(catalog.message.text.contains("Test.osu") and catalog.message.text.contains(tr("issue.system.folder")),
			"Error translation " + locale)
		_check(root.get_visible_rect().encloses(stack.get_global_rect()), "Outside viewport " + locale)
	stack.catalog("library.synced", [12, 40])
	_check(catalog.message.text == tr("library.synced") % [12, 40], "Final totals")
	var action := stack.get_node("Action") as Control
	action.post("select.demo_only", [], action.Kind.INFO, 0.04)
	action.mouse_entered.emit()
	await create_timer(0.08).timeout
	_check(action.visible, "Hover did not pause timeout")
	action.mouse_exited.emit()
	await create_timer(0.08).timeout
	_check(not action.visible and catalog.visible, "Timeout affected another task")
	stack.reset()
	_check(not replay.visible and not catalog.visible and not scan.visible, "Reset on park")
	preview.free()
	print("Selection notifications: %d errors" % _errors)
	quit(int(_errors != 0))
