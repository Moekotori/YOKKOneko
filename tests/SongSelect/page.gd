extends SceneTree
## Exercise the production scene with the local fixture and no audio device or real library.
var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		errors += 1

func _press(code: Key, shift := false, alt := false, ctrl := false) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.physical_keycode = code
	event.shift_pressed = shift
	event.alt_pressed = alt
	event.ctrl_pressed = ctrl
	if code >= KEY_A and code <= KEY_Z and not ctrl:
		event.unicode = code + 32
	elif code == KEY_SPACE:
		event.unicode = 32
	event.pressed = true
	root.push_input(event, true)
	event.pressed = false
	root.push_input(event, true)

func _click(point: Vector2) -> void:
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = point
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		root.push_input(event, true)

func _order_scores(page: Control, caption: String) -> void:
	_press(KEY_F3)
	var sheet := page.get_node("Tools")
	for button: Button in sheet.items.find_children("*", "Button", true, false):
		if button.text == caption:
			button.pressed.emit()
			_check(not sheet.visible, "Score order returns to selection")
			return
	_check(false, "Missing score order in chart options")
	sheet.close()

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var fixture := preload("res://dev/song_select_preview.tscn").instantiate()
	root.add_child(fixture)
	await process_frame
	var page := fixture.get_node("Select")
	var scores := page.get_node("Surface/Details/Scores")
	var cards := page.get_node("Surface/Carousel/Cards")
	var pool := cards.get_children()
	var play := page.get_node("Surface/Bars/Footer/Start")
	page.configure({"gain": 0.0, "muted": true, "motion": false})
	_check(page._count == 9 and page._chart.index == 31, "initial chart")
	_check(scores._total == 10 and scores._rows.size() == 8 and scores._rows[0].best, "personal scores")
	_check(not scores.has_node("Table") and scores._views[0].position.y == 0, "Scores start without a header")
	_check(not scores.has_node("Replays"), "The standings replace the separate replay button")
	scores.scroll(9)
	_check(scores._first == 2 and scores._rows.size() == 8, "end of history")
	_order_scores(page, "select.by_time")
	_check(scores._first == 0 and scores._rows[0].played > scores._rows[1].played, "newest first")
	_check(scores._rows[2].best and scores._views[2].size.y == scores._views[0].size.y and
			scores._views[2]._surface.get_shader_parameter("best") and
			not scores._views[0]._surface.get_shader_parameter("best"),
			"Personal best follows its play when sorted by time")
	_order_scores(page, "select.by_score")
	_check(scores._rows[0].best and scores._views[1].position.y == scores._views[0].get_rect().end.y,
			"Score order puts the personal best first")
	scores.score_requested.emit(scores._rows[0])
	var report := page.get_node("ScoreReport")
	var result_card := report.get_node("Overlay/Card")
	_check(report.visible and result_card.get_node("Score").text == "%07d" % scores._rows[0].score, "score opens results")
	_check(not result_card.get_node("Continue").visible and result_card.get_node("Metrics/Breaks").text == "—",
			"Old scores do not invent misses or offer an absent replay")
	_press(KEY_ESCAPE)
	_check(not report.visible and page._chart.index == 31, "escape returns to the selected difficulty")
	_press(KEY_F3)
	_check(page.get_node("Tools").visible, "F3 opens beatmap options")
	_press(KEY_ESCAPE)
	page.bars.get_node("Search/Group").pressed.emit()
	_check(page.popups.get_node("Group").is_visible_in_tree(), "group picker")
	_press(KEY_ESCAPE)
	for code in [KEY_F, KEY_M, KEY_O, KEY_P, KEY_V]:
		_press(code)
		_check(page.bars.query.text == String.chr(code + 32), "plain letters type into search")
		_press(KEY_ESCAPE)
	_press(KEY_UP, false, false, true)
	_check(is_equal_approx(page._rate, 1.05), "Ctrl+Up adds 0.05x")
	_press(KEY_BACKSPACE)
	_check(is_equal_approx(page._rate, 1.0), "Backspace clears mods")
	var launches := []
	page.chosen.connect(func(index: int, details: Dictionary) -> void: launches.append([index, details.get("autoplay", false)]))
	var row: Control = page.carousel.get_node("Rows").get_child(0)
	_press(KEY_RIGHT)
	_check(page._group.id == 4 and not row.visible, "Right selects a song without opening it")
	_press(KEY_DOWN)
	_check(page._group.id == 5 and not row.visible, "Down skips hidden difficulties")
	_press(KEY_UP)
	_check(page._group.id == 4 and not row.visible, "Up returns to the folded song")
	_press(KEY_ENTER)
	_check(row.visible and launches.is_empty(), "Enter expands without starting")
	_press(KEY_UP)
	_check(page._chart.index == 41 and row.visible, "Up selects a visible difficulty")
	_press(KEY_KP_ENTER)
	_check(launches == [[41, false]], "Enter on an expanded song starts the selected difficulty")
	launches.clear()
	_press(KEY_LEFT)
	_press(KEY_MEDIANEXT)
	_check(page._group.id == 4, "Next media key uses the current song list")
	_press(KEY_MEDIAPREVIOUS)
	_check(page._group.id == 3, "Previous media key returns to the preceding song")
	_press(KEY_KP_ENTER)
	_check(row.visible and launches.is_empty(), "Keypad Enter also expands a folded song")
	page._difficulty(1)
	_press(KEY_DOWN)
	_check(page._chart.keys == 7 and page._chart.index == 32, "down changes difficulty")
	_press(KEY_F2)
	_check(page._group.id != 3, "random excludes current song")
	page.suspend()
	page.resume()
	_press(KEY_F2, true)
	_check(page._chart.index == 32, "undo restores difficulty")
	_press(KEY_END)
	_check(page._chart.index == 82, "End selects last difficulty")
	_press(KEY_DOWN)
	_check(page._chart.index == 0 and not row.visible, "Down wraps to the first song without expanding")
	_press(KEY_LEFT)
	_check(page._position == 8, "Left wraps to last song")
	_press(KEY_HOME)
	_press(KEY_UP)
	_check(page._chart.index == 82, "Up wraps to last difficulty")
	page._select(3, 2)
	page.popups.keys_changed.emit(7)
	_check(page._chart.index == 32 and page._group.count == 1, "preserve filtered chart")
	var selected: Control = page.carousel._active
	var subtitle: Label = selected.get_node("Artist")
	var sv: Label = selected.get_node("SV")
	_check(subtitle.text.find("[7K] Another") >= 0 and subtitle.text.find("[7K] Another") < subtitle.text.find("YOKKO"),
			"Single-chart layout and difficulty precede the artist")
	_check(sv.visible and subtitle.get_rect().end.x < sv.position.x and
			sv.get_rect().end.x <= selected.get_node("Title").get_rect().end.x,
			"Single-chart subtitle, SV and playback marker have separate space")
	for card: Control in cards.get_children():
		_check(not card.visible or (card.position.y >= 0 and card.get_rect().end.y <= page.carousel.size.y),
			"single difficulty keeps every visible card within the list")
	_press(KEY_DOWN)
	_check(page._chart.keys == 7 and page._chart.title == "Waterfall", "next filtered song")
	_press(KEY_ENTER)
	_check(launches == [[42, false]], "A single matching difficulty starts on the first Enter")
	launches.clear()
	_check(scores._total == 0 and scores.get_node("Keys").visible, "unplayed song")
	var background: Vector2 = page.get_global_rect().get_center()
	page.bars.query.grab_focus()
	_click(background)
	_check(not page.artwork.viewing and not page.bars.query.has_focus(), "background only clears search focus")
	_press(KEY_V, false, true)
	_check(not page.get_node("Surface").visible and not page.carousel.is_processing_input(), "view artwork")
	_press(KEY_ESCAPE)
	_check(page.get_node("Surface").visible and page.carousel.is_processing_input(), "restore menu")
	_press(KEY_F, false, true)
	page.get_node("Surface/Bars/Header/Favourites").pressed.emit()
	_check(page._group.id != 4, "unfavourited song hidden")
	page.bars.query.text = "no such title"
	page._filter()
	_check(page._count == 0 and play.disabled and not page.info.visible, "empty result")
	page.get_node("Surface/Carousel/Reset").pressed.emit()
	_check(page._count == 9 and not play.disabled, "clear filters")
	for i in 20:
		_press(KEY_DOWN)
	_check(pool.size() == 2 * page.carousel.Scroll.MAX_SPAN + 1 and cards.get_children() == pool,
			"Selection reuses the same bounded pool of song cards")
	page.get_node("Surface/Bars/Footer/Speed").pressed.emit()
	page.get_node("Popovers/Scroll/Playback/Slider").value = 1.3
	_check(is_equal_approx(page._rate, 1.3) and not page.carousel.is_processing_input(), "rate and overlay")
	_press(KEY_ESCAPE)
	_check(not page.popups.visible and page.carousel.is_processing_input(), "dismiss overlay")
	page.popups.toggle("Display")
	var storyboard := page.get_node("Popovers/Display/Storyboard") as BaseButton
	_check(storyboard.is_visible_in_tree() and page.popups.storyboard, "storyboard enabled by default")
	storyboard.pressed.emit()
	_check(not page.popups.storyboard and not storyboard.get("active"), "storyboard can be disabled")
	storyboard.pressed.emit()
	page.get_node("Popovers/Display/Artwork").pressed.emit()
	_check(page.artwork.viewing and not page.popups.visible, "display panel opens artwork")
	_click(background)
	_check(not page.artwork.viewing and page.carousel.is_processing_input(), "click artwork to return to selection")
	page.bars.query.text = "Blue Signal"
	page._filter()
	page.carousel._active.pressed.emit()
	var folded_chart: int = page._chart.index
	_press(KEY_DOWN)
	_check(page._count == 1 and not row.visible and page._chart.index == folded_chart,
		"A lone folded song stays folded on Down")
	_press(KEY_ENTER)
	_press(KEY_DOWN)
	var old_chart: int = page._chart.index
	page.bars.query.grab_focus()
	_press(KEY_TAB)
	_check(page._chart.index == old_chart and page.info.visible and play.caption == "select.launch",
		"Tab must not replace a song and its difficulties with folders")
	page.popups.group_changed.emit(3)
	_check(page._count == 2 and page.summary.visible and page._group.kind == 3 and
		not page.bars.get_node("Search/Sort").visible, "Only osu! collections, without a storage format menu")
	page.bars.query.text = "YOKKO Originals"
	page._filter()
	_check(page._count == 0 and play.disabled, "A folder name cannot appear as a collection")
	page.bars.query.text = "Afterglow Blue"
	page._filter()
	_check(page._count == 1 and page._group.songs == 1 and page._group.four == 1, "combined collection and chart keywords")
	page.bars.query.clear()
	page._filter()
	var tracks: Control = page.summary.get_node("Tracks")
	page.summary.get_node("Next").pressed.emit()
	_check(tracks.get_child_count() == 5 and tracks.get_child(4).song == 8, "last pack songs use the same five buttons")
	tracks.get_child(4).pressed.emit()
	_check(page._chart.index == 81, "open the last song in a collection")
	_press(KEY_ESCAPE)
	_check(tracks.get_child(4).song == 8, "preserve pack page on return")
	page.summary.get_node("Prev").pressed.emit()
	_check(tracks.get_child(0).song == 2, "page back inside the same pack")
	tracks.get_child(1).pressed.emit()
	_check(page.navigation.pack == 0 and page._chart.index == 31 and page._group.count == 1, "specific song in collection")
	_check(page.info.visible and not page.summary.visible and play.caption == "select.launch", "song view in pack")
	_press(KEY_ESCAPE)
	_check(page._count == 2 and page._group.id == 0, "return to same collection")
	_press(KEY_DOWN)
	_press(KEY_ENTER)
	_check(page.navigation.pack == 6 and page._chart.keys == 7, "keyboard open pack")
	page.get_node("Surface/Bars/Header/PackBack").pressed.emit()
	_check(page._group.id == 6 and page.navigation.browsing(), "click pack breadcrumb")
	_press(KEY_UP)
	_press(KEY_ENTER)
	_check(page.navigation.pack == 0 and page._group.count == 2 and page.bars.get_node("Search/Sort").visible,
		"Opening a collection shows only its member difficulties and restores sorting")
	page.carousel._active.pressed.emit()
	_check(not page.carousel.get_node("Rows").get_child(0).visible, "collapse selected song")
	_press(KEY_DOWN)
	_check(not row.visible and page._group.id == 3, "Down skips hidden difficulties in a collection")
	_press(KEY_UP)
	_press(KEY_ENTER)
	_check(row.visible and page._group.id == 2 and page._level == 1, "Enter expands the previous collection song")
	page.bars.get_node("Header/All").pressed.emit()
	_check(page._chart.index == old_chart and page.bars.query.text == "Blue Signal", "restore library query and difficulty")
	var mods := fixture.get_node("Mods")
	var chart: int = page._chart.index
	_press(KEY_F1)
	_check(mods.preview and mods.visible and not page.can_process(), "preview opens Mods above selection")
	_check(mods._buttons.size() == 32 and mods.summary().rate_key == "double-time", "selection and Mods share speed")
	mods._buttons["double-time"].grab_focus()
	_press(KEY_PAGEDOWN)
	_check(root.gui_get_focus_owner() == mods._buttons["difficulty-adjust"], "same slot in next group")
	mods._buttons["difficulty-adjust"].pressed.emit()
	var fields: Dictionary = mods.editor.sections["difficulty-adjust"].get_node("Options")._fields
	fields.hp.grab_focus()
	fields.hp.release_focus()
	_check(not fields.set_hp.button_pressed, "focus alone leaves HP unchanged")
	fields.hp.grab_focus()
	fields.hp.text = "6.4"
	fields.hp.release_focus()
	_check(fields.set_hp.button_pressed and fields.hp.text == "6.4", "inline HP adjustment")
	for tag in mods.get_node("Body/Footer/Tags").get_children():
		if tag.code == "DT":
			tag.pressed.emit()
			break
	var rate: Control = mods.rate
	_check(mods.editor.visible and rate.is_visible_in_tree() and fields.hp.is_visible_in_tree(),
		"speed and HP are available together in the settings sheet")
	rate.slider.value = 1.0
	_check(rate.visible and mods.summary().keys == ["difficulty-adjust"], "drag across neutral speed")
	rate.slider.value = 0.8
	_check(mods._buttons["half-time"].button_pressed and is_equal_approx(mods.summary().rate, 0.8),
		"drag to Half Time")
	rate.slider.value = 0.1
	_check(rate.get_node("Minus").disabled and mods.summary().rate == 0.1, "Mod editor lower bound")
	rate.slider.value = 3.0
	_check(rate.get_node("Plus").disabled and mods.summary().rate == 3.0, "Mod editor upper bound")
	rate.get_node("Minus").pressed.emit()
	_check(is_equal_approx(mods.summary().rate, 2.95), "Mod editor steps by 0.05")
	_press(KEY_ESCAPE)
	_check(mods.visible and not mods.editor.visible and mods._buttons["wind-up"].is_visible_in_tree(),
		"closing the editor returns directly to all Mods")
	mods._buttons["wind-up"].pressed.emit()
	_check(mods._buttons["mirror"].is_visible_in_tree(), "other groups stay available alongside ramp controls")
	mods._buttons["mirror"].pressed.emit()
	_check(mods.editor.sections.has("wind-up") and not rate.visible, "keep ramp controls after mirror")
	var sliders: Dictionary = mods.editor.sections["wind-up"].get_node("Options")._sliders
	_check(sliders.start.ratio < sliders.end.ratio, "ramp sliders share one scale")
	sliders.end.value = 0.5
	_check(is_equal_approx(sliders.end.value, sliders.start.value + 0.01), "ramp endpoints never cross")
	_press(KEY_ESCAPE)
	_check(not mods.visible and page.can_process() and page._chart.index == chart, "return to the same chart")
	_press(KEY_F1)
	_press(KEY_TAB)
	_press(KEY_BACKSPACE)
	_check(mods.summary().keys.is_empty(), "Backspace outside Mod search clears selection")
	_press(KEY_TAB)
	_press(KEY_D)
	_press(KEY_T)
	await process_frame
	_check(mods.search.first == "DT" and mods._buttons["half-time"].disabled and not mods._buttons["double-time"].disabled,
		"live filter enables matching keys before Enter")
	_press(KEY_ENTER)
	_check(mods.summary().codes == "DT" and mods.visible, "search DT and toggle with Enter")
	_press(KEY_H)
	_press(KEY_D)
	_press(KEY_ENTER)
	_check(mods.summary().codes.contains("HD") and mods.summary().codes.contains("DT"), "next search replaces selected text")
	_press(KEY_UP, false, false, true)
	_check(is_equal_approx(mods.summary().rate, 1.55), "speed shortcut inside mods")
	_press(KEY_BACKSPACE)
	_press(KEY_ENTER)
	_check(not mods.visible, "Enter exits empty search")
	page._browser.scan("collection.db")
	_check(page.navigation.browsing() and page._count == 2, "Explicitly opening collection.db lists collections")
	page._browser.scan("Songs")
	_check(page.navigation.shelf == 0 and page._count == 9 and page.info.visible and play.caption == "select.launch",
		"Opening a new library from collections goes straight to playable songs")
	_press(KEY_SPACE)
	_check(launches.is_empty(), "Space must not launch a chart even without preview audio")
	page._insert_search("Blue")
	_press(KEY_SPACE)
	_check(page.bars.query.text == "Blue " and launches.is_empty(), "Space types in the search field")
	_press(KEY_ESCAPE)
	page._insert_search("Waterfall")
	_press(KEY_ENTER, false, false, true)
	_check(launches == [[40, true]], "Enter waits for pending search and starts only the matching chart")
	page.carousel.get_node("Rows").get_child(0).pressed.emit()
	_check(launches == [[40, true], [40, false]], "single click on selected difficulty plays without persistent autoplay")
	print("Song selection UI checks: %d errors" % errors)
	quit(errors)
