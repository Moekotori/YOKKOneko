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
	# Let the first frame absorb scene loading before starting real-time notification timers.
	await process_frame
	var selection := preview.get_node("Select")
	var stack := selection.status as Control
	var bars: Control = selection.bars
	var header: Control = bars.get_node("Header")
	bars.set_actions(true, true, true)
	bars.set_dan(true)
	bars.show_rating({"star_system": "osu!mania"}, "")
	var scan := stack.get_node("Scan") as Control
	var replay := stack.get_node("Replay") as Control
	var rating := header.get_node("Analysis") as Control
	var track: ProgressBar = rating.get_node("%Track")
	var done: Label = rating.get_node("%Done")
	var total: Label = rating.get_node("%Total")
	var catalog := stack.get_node("Catalog") as Control
	stack.begin(false)
	stack.catalog("", [])
	bars.rating_progress(1, 12)
	bars.rating_progress(0, 0)
	_check(not scan.visible and not rating.visible, "Flash on fast task")
	stack.catalog("library.partial", [120])
	bars.rating_progress(2, 14655)
	stack.notice("replays.result", [4, 2, 0])
	await create_timer(0.36).timeout
	var start := rating.position.x
	stack.catalog("library.partial", [240])
	bars.rating_progress(2609, 14655)
	await create_timer(0.2).timeout
	_check(scan.visible and scan.message.text.contains("240") and rating.visible and replay.visible,
		"Independent progress and import result")
	_check(not scan.get_global_rect().intersects(rating.get_global_rect()) and
		not rating.get_global_rect().intersects(replay.get_global_rect()), "Cards overlap")
	_check(header.get_global_rect().encloses(rating.get_global_rect()) and rating.position.x == start and
		done.text == "2609" and total.text == "/ 14655" and track.value == 2609 and
		track.max_value == 14655, "Analysis in header")
	_check(not stack.get_global_rect().intersects(selection.info.get_node("Scores").get_global_rect()) and
		not stack.get_global_rect().intersects(selection.carousel.get_global_rect()), "Stack blocks the lists")
	scan.get_node("Row/Close").pressed.emit()
	stack.catalog("library.partial", [345])
	_check(not scan.visible and scan.get_node("Delay").is_stopped(), "Dismissed progress reopened")
	replay.get_node("Row/Close").pressed.emit()
	var capture := OS.get_environment("NEKO_NOTICE_PREVIEW")
	if capture:
		await RenderingServer.frame_post_draw
		_check(root.get_texture().get_image().save_png(capture) == OK, "Preview capture")
	stack.catalog(JSON.stringify(["issue.file", "Test.osu", "issue.system.folder"]), [])
	stack.notice("replays.partial", [])
	_check(catalog.visible and replay.visible, "Replay hid catalog error")
	bars.pack_mode(false, "Long collection name ".repeat(6))
	bars.set_player_name("Player ".repeat(10))
	bars.rating_progress(123456, 234567)
	for locale in ["en", "ko", "ja", "zh_CN"]:
		TranslationServer.set_locale(locale)
		await process_frame
		await process_frame
		_check(catalog.message.text.contains("Test.osu") and catalog.message.text.contains(tr("issue.system.folder")),
			"Error translation " + locale)
		_check(root.get_visible_rect().encloses(stack.get_global_rect()), "Outside viewport " + locale)
		var title: Label = rating.get_node("Readout/Line/Title")
		_check(title.get_line_count() == 1 and title.get_global_rect().end.x < done.global_position.x and
			done.get_visible_line_count() == 1 and done.text == "123456" and total.text == "/ 234567" and
			header.get_node("PackBack").get_rect().end.x <= rating.position.x and
			rating.get_rect().end.x <= header.get_node("Offset").position.x, "Analysis fits " + locale)
	rating.get_node("Close").pressed.emit()
	bars.rating_progress(123457, 234567)
	_check(not rating.visible and rating.get_node("Delay").is_stopped(), "Dismissed analysis reopened")
	bars.rating_progress(0, 0)
	bars.rating_progress(1, 10)
	_check(not rating.get_node("Delay").is_stopped(), "Next analysis stays muted")
	await create_timer(0.36).timeout
	_check(rating.visible, "Next analysis missing")
	bars.rating_progress(0, 0)
	_check(not rating.visible, "Completed analysis left in header")
	bars.rating_progress(1, 10)
	bars.loading()
	_check(not rating.visible and rating.get_node("Delay").is_stopped(), "Reload left analysis pending")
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
