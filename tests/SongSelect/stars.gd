extends SceneTree
## Isolated bundled maps, real catalog and Mod picker, no audio device.

var _page: Control
var _select: Control
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, label: String) -> void:
	if not ok:
		push_error(label)
		_errors += 1

func _wait_for(system: String) -> void:
	var end := Time.get_ticks_msec() + 2200
	while Time.get_ticks_msec() < end:
		if not _select._busy() and not _select._browser._rating and _select._chart.get("star_system", "") == system:
			return
		await process_frame
	_check(false, "Missing rating " + system)

func _capture(name: String) -> void:
	if DisplayServer.get_name() == "headless":
		return
	await create_timer(0.25).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("user://" + name + ".png")

func _run() -> void:
	if not OS.has_environment("NEKO_ISOLATED_ROUND"):
		push_error("Run with temporary APPDATA and NEKO_ISOLATED_ROUND=1")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	var tuning := preload("res://app/play_tuning.gd")
	_check(tuning.new().value("stars") == tuning.MANIA, "default rating")
	_check(tuning.new().write({"stars": 1}, "") == OK, "seed retired rating preference")
	_page = preload("res://pages/play/play.tscn").instantiate()
	root.add_child(_page)
	_select = _page.get_node("Select")
	var catalog := _page.get_node("Catalog")
	var picker := _select.get_node("Popovers/Stars/Rows")
	var header := _select.get_node("Surface/Bars/Header/Rating")
	_page._sync_stars()
	_select.bind(catalog, null, "@builtin")
	await _wait_for("osu!mania")
	_check(header.glyph == "star" and header.caption == "osu" and header.tooltip_text.contains("osu!mania  %.2f" % _select._chart.level)
			and _select._chart.level > 0, "Show only the star and osu, with the rating in the tooltip")
	_select.bars.query.text = "Blue"
	_select.navigation.mode = 4
	_select._star_range_changed(Vector2i(1, 101))
	_select._browser.commit_range()
	await _wait_for("osu!mania")
	_check(_select.navigation.search_text() == "sr>=0.1 Blue", "Active range before changing algorithms")
	var batches: Array[int] = []
	var track_batch := func(_done: int, total: int) -> void:
		if total > 0:
			batches.append(total)
	catalog.StarProgress.connect(track_batch)
	header.pressed.emit()
	await process_frame
	_check(picker.is_visible_in_tree() and picker.get_node("Mania").button_pressed and not _page.get_node("Sheet").visible, "default picker")
	_check(not picker.has_node("Neko") and picker.get_child_count() == 3, "no retired rating option")
	var last := picker.get_node("Etterna" if OS.has_feature("windows") else "Sunny") as Control
	_check(last.visible and picker.size.y == last.get_rect().end.y, "no empty rating row")
	picker.get_node("Sunny").pressed.emit()
	_check(not picker.is_visible_in_tree() and _select.can_process(), "single choice returns to selection")
	await _wait_for("Sunny")
	catalog.StarProgress.disconnect(track_batch)
	_check(batches.is_empty() and _select.bars.search.stars.get_node("Reset").disabled,
		"Switching from osu!mania to Sunny must not launch a range analysis")
	_check(_select.navigation.search_text() == "Blue" and _select.navigation.mode == 4,
		"Changing algorithms keeps the search and key count")
	if _errors:
		quit(1)
		return
	_check(_select._chart.unit == "star" and is_equal_approx(_select._chart.level, 0.67), "Blue Signal 4K")
	_check(header.visible and header.caption == "Sunny" and header.tooltip_text.contains("Sunny  0.67"), "Sunny label")
	_select.navigation.reset()
	await _wait_for("Sunny")
	await _capture("stars")
	_select._difficulty(1)
	await _wait_for("Sunny")
	_check(is_equal_approx(_select._chart.level, 0.88), "Blue Signal 7K")
	_select._difficulty(0)
	_select.bars.query.text = "key=4"
	_select._star_range_changed(Vector2i(6, 7))
	_select._browser.commit_range()
	await _wait_for("Sunny")
	var original: int = _select._chart.index
	var count: int = _select._count
	catalog.StarProgress.connect(track_batch)
	_page.get_node("Mods").set_playback_rate(1.3)
	_page.get_node("Mods").set_playback_rate(1.5)
	await _wait_for("Sunny")
	_check(batches.is_empty() and _select._count == count and _select._chart.get("index") == original,
		"Speed edits keep the filtered rows and selected difficulty without a new rating batch")
	_check(_select.navigation.search_text() == "sr>=0.6 sr<=0.7 key=4", "Rate changes keep the range and search")
	_check(header.caption == "Sunny" and header.tooltip_text.contains("Sunny  0.87"), "DT refresh")
	if _errors:
		quit(1)
		return
	_select.suspend()
	_select.resume()
	await _wait_for("Sunny")
	catalog.StarProgress.disconnect(track_batch)
	_check(batches.is_empty() and _select._chart.get("index") == original, "Returning keeps the original filtered list")
	_select._star_range_changed(Vector2i(8, 9))
	_select._browser.commit_range()
	await _wait_for("Sunny")
	_check(_select._chart.get("index") == original, "Editing the range searches again at DT")
	_select.bars.query.text = ""
	_select._star_range_changed(Vector2i(1, 101))
	_select._browser.commit_range()
	await _wait_for("Sunny")
	_check(_select._count == 2, "Clearing the key restriction and widening the range restores both songs")
	header.pressed.emit()
	_check(picker.get_node("Sunny").button_pressed, "Sunny picker")
	await _capture("star-picker")
	_check(tuning.new().value("stars") == tuning.SUNNY, "persisted Sunny choice")
	if OS.has_feature("windows"):
		picker.get_node("Etterna").pressed.emit()
		await _wait_for("Etterna MSD")
		if _errors:
			quit(1)
			return
		var msd: float = _select._chart.level
		_check(msd > 0 and _select._chart.unit == "msd" and header.caption == "Etterna MSD"
				and header.tooltip_text.contains("Etterna MSD  %.2f" % msd),
			"MSD displayed in native units")
		_check(tuning.new().value("stars") == tuning.ETTERNA and picker.get_node("Etterna").button_pressed,
			"persisted Etterna choice")
		var slider := _select.bars.search.stars as Control
		_check(slider.get_node("Reset").text == "MSD", "MSD range label")
		await _capture("stars-msd")
		_select._star_range_changed(Vector2i(30, 50))
		_check(_select.navigation.search_text().strip_edges() == "sr>=15.0 sr<=25.0", "MSD range in native units")
		await _wait_for("")
		_check(_select._count == 0, "MSD range excludes low ratings")
		header.pressed.emit()
	picker.get_node("Mania").pressed.emit()
	await _wait_for("osu!mania")
	_check(_select.navigation.star_limits == Vector2i(0, 101) and _select.navigation.star_step == 0.1,
		"clear incompatible slider limits on leaving MSD")
	_check(tuning.new().value("stars") == 2, "reset to osu!mania")
	header.pressed.emit()
	catalog.StarProgress.connect(track_batch)
	picker.get_node("Sunny").pressed.emit()
	await _wait_for("Sunny")
	_select.bars.query.text = "keys=4 sr=0.87"
	_select._filter()
	await _wait_for("Sunny")
	catalog.StarProgress.disconnect(track_batch)
	_check(batches.is_empty(), "Returning to a rated Sunny DT range needs no new batch")
	_check(_select._count == 1 and _select._chart.keys == 4, "star filter uses active Mods")
	_select._star_range_changed(Vector2i(8, 9))
	await _wait_for("Sunny")
	_check(_select._count == 1 and is_equal_approx(_select._chart.level, 0.87), "Slider includes the active DT rating")
	_select._star_range_changed(Vector2i(7, 8))
	await _wait_for("")
	_check(_select._count == 0 and _select.bars.query.text == "keys=4 sr=0.87",
		"Range and typed rating must both match")
	_select.bars.search.stars.get_node("Reset").pressed.emit()
	await _wait_for("Sunny")
	_check(_select._count == 1 and _select.bars.query.text == "keys=4 sr=0.87",
		"Resetting the slider preserves the search")
	_select.bars.query.text = ""
	_select._filter()
	await _wait_for("Sunny")
	_page.get_node("Mods").set_playback_rate(0.75)
	_page.get_node("Mods").set_playback_rate(1.0)
	await _wait_for("Sunny")
	_select._difficulty(1)
	_select._difficulty(0)
	await _wait_for("Sunny")
	_check(header.caption == "Sunny" and header.tooltip_text.contains("Sunny  0.67"), "discard stale speed and difficulty changes")
	_select._star_range_changed(Vector2i(5, 10))
	catalog.StarProgress.connect(track_batch)
	header.pressed.emit()
	picker.get_node("Mania").pressed.emit()
	await _wait_for("osu!mania")
	catalog.StarProgress.disconnect(track_batch)
	_check(batches.is_empty() and not _select._browser.has_queued_filter() and _select.navigation.search_text().is_empty(),
		"Switching back to osu!mania discards a queued Sunny range")
	_select.bars.query.text = "KEY=4"
	_select._star_range_changed(Vector2i(1, 101))
	_select._browser.commit_range()
	await _wait_for("osu!mania")
	var base: float = _select._chart.level
	catalog.StarProgress.connect(track_batch)
	_select.rate_requested.emit(1.3)
	await _wait_for("osu!mania")
	_check(batches.is_empty() and _select._chart.level > base and _select._count == 2,
		"1.3x refreshes osu!mania stars without restarting the 4K lower-bound search")
	_select.rate_requested.emit(0.75)
	await _wait_for("osu!mania")
	_check(batches.is_empty() and _select._chart.level < base, "Slowing down also updates only visible ratings")
	catalog.StarProgress.disconnect(track_batch)
	_page.queue_free()
	await process_frame
	print("Star selection checks: ", _errors, " errors")
	quit(int(_errors != 0))
