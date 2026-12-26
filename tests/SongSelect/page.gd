extends SceneTree
## Exercise the production scene with the local fixture and no audio device or real library.
var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		errors += 1

func _press(code: Key, shift := false) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.physical_keycode = code
	event.shift_pressed = shift
	event.pressed = true
	root.push_input(event, true)
	event.pressed = false
	root.push_input(event, true)

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var fixture := preload("res://dev/song_select_preview.tscn").instantiate()
	root.add_child(fixture)
	await process_frame
	var page := fixture.get_node("Select")
	var scores := page.get_node("Surface/Details/Scores")
	var cards := page.get_node("Surface/Carousel/Cards")
	var play := page.get_node("Surface/Bars/Footer/Start")
	page.configure({"gain": 0.0, "muted": true, "motion": false})
	_check(page._count == 9 and page._chart.index == 31, "initial chart")
	_check(scores._total == 10 and scores._rows.size() == 7 and scores._rows[0].best, "personal scores")
	scores.scroll(9)
	_check(scores._first == 3 and scores._rows.size() == 7, "end of history")
	scores.get_node("Order").pressed.emit()
	_check(scores._first == 0 and scores._rows[0].played > scores._rows[1].played, "newest first")
	_press(KEY_RIGHT)
	_check(page._chart.keys == 7 and page._chart.index == 32, "right changes difficulty")
	_press(KEY_F2)
	_check(page._group.id != 3, "random excludes current song")
	_press(KEY_F2, true)
	_check(page._chart.index == 32, "undo restores difficulty")
	page.get_node("Surface/Bars/Search/Seven").pressed.emit()
	_check(page._chart.index == 32 and page._group.count == 1, "preserve filtered chart")
	for card: Control in cards.get_children():
		_check(card.visible and card.position.y >= 0 and card.get_rect().end.y <= page.carousel.size.y,
			"single difficulty keeps every visible card within the list")
	_press(KEY_DOWN)
	_check(page._chart.keys == 7 and page._chart.title == "Waterfall", "next filtered song")
	_check(scores._total == 0 and scores.get_node("Keys").visible, "unplayed song")
	_press(KEY_V)
	_check(not page.get_node("Surface").visible and not page.carousel.is_processing_input(), "view artwork")
	_press(KEY_ESCAPE)
	_check(page.get_node("Surface").visible and page.carousel.is_processing_input(), "restore menu")
	_press(KEY_F)
	page.get_node("Surface/Bars/Header/Favourites").pressed.emit()
	_check(page._group.id != 4, "unfavourited song hidden")
	page.bars.query.text = "no such title"
	page._filter()
	_check(page._count == 0 and play.disabled and not page.info.visible, "empty result")
	page.get_node("Surface/Carousel/Reset").pressed.emit()
	_check(page._count == 9 and not play.disabled, "clear filters")
	for i in 20:
		_press(KEY_DOWN)
	_check(cards.get_child_count() == 7, "recycled card count")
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
	page.popups.close()
	page.bars.query.text = "Blue Signal"
	page._filter()
	_press(KEY_RIGHT)
	var old_chart: int = page._chart.index
	page.bars.query.grab_focus()
	_press(KEY_TAB)
	_check(page._count == 8 and page.summary.visible and play.caption == "OPEN", "pack overview")
	page.bars.query.text = "Afterglow Blue"
	page._filter()
	_check(page._count == 1 and page._group.songs == 1 and page._group.four == 1, "combined pack and chart keywords")
	page.bars.query.clear()
	page._filter()
	page.get_node("Surface/Bars/Search/Sort").pressed.emit()
	page.get_node("Popovers/Sort/Length").pressed.emit()
	_check(page._count == 2 and page._group.kind == 3, "only collections")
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
	_check(page.info.visible and not page.summary.visible and play.caption == "", "song view in pack")
	_press(KEY_ESCAPE)
	_check(page._count == 2 and page._group.id == 0, "return to same collection")
	_press(KEY_DOWN)
	_press(KEY_RIGHT)
	_check(page.navigation.pack == 6 and page._chart.keys == 7, "keyboard open pack")
	page.get_node("Surface/Bars/Header/PackBack").pressed.emit()
	_check(page._group.id == 6 and page.navigation.browsing(), "click pack breadcrumb")
	page.navigation.set_sort(1)
	_press(KEY_ENTER)
	_check(page.navigation.pack == 1 and page._group.count == 3, "folder pack")
	page.carousel._active.pressed.emit()
	_check(not page.carousel.get_node("Rows").get_child(0).visible, "collapse selected song")
	_press(KEY_RIGHT)
	_check(page.carousel.get_node("Rows").get_child(0).visible and page._level == 1, "expand on key")
	_press(KEY_TAB)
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
	var fields: Dictionary = mods.detail.get_node("Options")._fields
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
	var rate := mods.get_node("Body/Rate")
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
	_check(is_equal_approx(mods.summary().rate, 2.9), "Mod editor steps by one tenth")
	mods._buttons["wind-up"].pressed.emit()
	mods.get_node("Body/Tabs").get_child(2).pressed.emit()
	mods._buttons["mirror"].pressed.emit()
	_check(mods.detail.visible and mods._editing == "wind-up", "keep ramp controls after mirror")
	var sliders: Dictionary = mods.detail.get_node("Options")._sliders
	_check(sliders.start.ratio < sliders.end.ratio, "ramp sliders share one scale")
	sliders.end.value = 0.5
	_check(is_equal_approx(sliders.end.value, sliders.start.value + 0.01), "ramp endpoints never cross")
	_press(KEY_ESCAPE)
	_check(not mods.visible and page.can_process() and page._chart.index == chart, "return to the same chart")
	print("Song selection UI checks: %d errors" % errors)
	quit(errors)
