extends SceneTree
## Isolated profile only. Uses actual offline judgement snapshots and the
## complete overlay, including keyboard, pointer and touch interactions.
const Sample := preload("res://dev/ResultSample.cs")
const Overlay := preload("res://pages/play/results/overlay.tscn")
const ART := preload("res://assets/home/blue-signal.png")
var _issues := 0
var _actions: Array = []

class Estimate:
	signal Loaded(levels: Dictionary)
	var requested := false
	var cancelled := false
	func Request() -> void:
		requested = true
	func Cancel() -> void:
		cancelled = true

func _initialize() -> void:
	_run.call_deferred()

func _check(value: bool, why: String) -> void:
	if not value:
		push_error(why)
		_issues += 1

func _shot(label: String) -> void:
	await process_frame
	await process_frame
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		_check(root.get_texture().get_image().save_png("user://" + label + ".png") == OK, "capture " + label)

func _check_entrance(overlay: Control, data: Dictionary) -> void:
	var player: AnimationPlayer = overlay.get_node("Entrance")
	var board := overlay.get_node("Card/Board")
	var score := board.get_node("Canvas/Score")
	var history := board.get_node("Canvas/History")
	var bars := board.get_node("Canvas/Timing/Bars")
	var retry := overlay.get_node("Card/Continue")
	var target: Rect2 = retry.get_global_rect()
	var saved: Rect2 = score.get_global_rect()
	var width: float = history.get_node("Trace").size.x
	overlay.present(data, "", ART, true)
	player.advance(0.1)
	_check(score.modulate.a > history.modulate.a and score.get_global_rect() == saved and
		retry.get_global_rect() == target, "score leads without moving saved tiles or actions")
	player.advance(0.13)
	_check(bars.scale.y > 0 and bars.scale.y < 1 and history.trace > 0 and history.get_node("Trace").size.x < width,
		"bars and curve reveal progressively")
	board.edit()
	_check(not player.is_playing() and history.get_node("Trace").size.x == width and bars.scale.y == 1 and
		score.get_global_rect() == saved, "editing finishes the reveal without changing the layout")
	board.cancel()
	overlay.present(data, "", ART, true)
	player.advance(0.12)
	preload("res://components/motion/preference.gd").apply(overlay, false)
	_check(not player.is_playing() and board.reveal == 1 and history.modulate.a == 1 and
		overlay.get_node("Art").material.get_shader_parameter("approach") == 0, "motion off restores the full sheet")

func _check_sections(overlay: Control, data: Dictionary) -> void:
	if DisplayServer.get_name() == "headless":
		return
	const Turn := preload("res://components/transitions/page_turn.gd")
	const Motion := preload("res://components/motion/preference.gd")
	_check(not Turn._active(root), "disabled motion leaves no overlay")
	overlay.present(data, "", ART, true)
	await RenderingServer.frame_post_draw
	var button := overlay.card.get_node("BoardSwitch") as Button
	var bounds := button.get_global_rect()
	button.button_down.emit()
	await process_frame
	await process_frame
	var held: float = button._motion.pressure
	button.button_up.emit()
	_check(held > 0 and button._motion.pressure == held and button.get_global_rect() == bounds,
		"release continues from the pressed icon without moving its hit target")
	overlay.card.get_node("BoardSwitch").pressed.emit()
	_check(not overlay.get_node("Entrance").is_playing() and overlay.card.get_node("Board/Canvas/History").trace == 1,
		"switching views cuts the entrance short and restores the complete curve")
	var layer := Turn._active(root)
	_check(layer != null and layer.visible, "board transition starts")
	if not layer:
		return
	var ink: ShaderMaterial = layer.get_node("Picture").material
	_check(ink.get_shader_parameter("in_place") and ink.get_shader_parameter("direction") == 1.0,
		"detail view keeps the footer in place")
	var guide := overlay.card.get_node("Board/Canvas/History/Guide") as Control
	var box := Rect2(Vector2.ZERO, guide.size)
	guide.show_at(box, box.get_center(), "test")
	await process_frame
	await process_frame
	var opacity := guide.modulate.a
	guide.dismiss()
	guide.show_at(box, box.get_center(), "updated")
	_check(opacity > 0 and guide.modulate.a == opacity and guide._caption == "updated",
		"quick re-entry preserves guide opacity and picks up the new reading")
	overlay.report.present(data, true)
	_check(guide.modulate.a == 0 and guide._caption.is_empty(), "page switch clears the guide")
	await process_frame
	overlay.report.back()
	_check(overlay.card.visible and Turn._active(root) == layer and ink.get_shader_parameter("direction") == -1.0,
		"rapid return reuses the frame and restores input immediately")
	Turn.back(overlay, true)
	_check(not ink.get_shader_parameter("in_place"), "regular navigation restores full page motion")
	button.button_down.emit()
	Motion.apply(overlay, false)
	_check(button._motion.pressure == 1, "motion off finishes the current press")
	button.button_up.emit()
	_check(button._motion.pressure == 0, "release is instant with motion off")
	_check(not Turn._active(root), "disabling motion clears an unfinished turn")

func _check_backdrop(overlay: Control) -> void:
	if DisplayServer.get_name() == "headless":
		return
	var image := Image.create(160, 90, false, Image.FORMAT_RGB8)
	image.fill(Color.WHITE)
	image.fill_rect(Rect2i(0, 0, 40, 90), Color("ff6622"))
	image.fill_rect(Rect2i(120, 0, 40, 90), Color("2288ff"))
	overlay.set_cover(ImageTexture.create_from_image(image))
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	var screen := root.get_texture().get_image()
	var left := screen.get_pixel(40, 720)
	var right := screen.get_pixel(2520, 720)
	_check(left.r > left.b + 0.15 and right.b > right.r + 0.15, "side margins follow the chart artwork")
	_check(screen.get_pixel(1280, 60).r < 0.32 and screen.get_pixel(1280, 1350).r < 0.32,
		"shade bright artwork behind the title and controls")
	overlay.set_cover(ART)

func _click(point: Vector2) -> void:
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		event.position = point
		root.push_input(event, true)

func _hover(point: Vector2) -> void:
	var event := InputEventMouseMotion.new()
	event.position = point
	root.push_input(event, true)

func _drag(first: Vector2, last: Vector2) -> void:
	var touch := InputEventScreenTouch.new()
	touch.index = 1
	touch.position = first
	touch.pressed = true
	root.push_input(touch, true)
	var drag := InputEventScreenDrag.new()
	drag.index = 1
	drag.position = last
	drag.relative = last - first
	root.push_input(drag, true)
	touch.position = last
	touch.pressed = false
	root.push_input(touch, true)

func _report_actions(report: Control) -> void:
	var misses := report.get_node("%Misses")
	var info: Label = misses.get_node("Row/Info")
	var selected := info.text
	_click(misses.get_node("Row/Next").get_global_rect().get_center())
	_check(info.text != selected, "next miss section")
	_click(misses.get_node("Row/Previous").get_global_rect().get_center())
	_check(info.text == selected, "previous miss section")
	var history := report.get_node("%History")
	_click(history.get_global_rect().get_center())
	var chosen: int = history.selected
	report.actions.move_child(report.action("SSR   18.32", Callable()), 1)
	report.action("studio.correct", Callable(), false, [-125])
	for locale in ["en", "ja", "ko", "zh_CN"]:
		TranslationServer.set_locale(locale)
		await process_frame
		await process_frame
		_check(history.selected == chosen and history.get_node("Worst").text == tr("board.worst") % history.stats.loss,
			locale + " translate loss without moving cursor")
		var footer: Control = report.get_node("Footer")
		for button: Button in report.actions.get_children():
			_check(footer.get_global_rect().grow(1).encloses(button.get_global_rect()),
				locale + " footer bounds " + button.text)
		for path in ["%History/Watch", "%History/Loop", "%History/Worst", "%Misses/Sections/Options/Watch", "%Misses/Sections/Options/Practice"]:
			var button: Button = report.get_node(path)
			var available := button.size.x - button.get_theme_stylebox("normal").get_minimum_size().x
			var width := button.get_theme_font("font").get_string_size(button.tr(button.text),
				HORIZONTAL_ALIGNMENT_LEFT, -1, button.get_theme_font_size("font_size")).x
			_check(width <= available + 1, locale + " clipped " + path)
		if locale == "en":
			await _shot("analysis-small")

func _run() -> void:
	var isolated := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if isolated.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(isolated + "/"):
		push_error("Use isolated APPDATA plus matching NEKO_ISOLATED_LIBRARY")
		quit(1)
		return
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	TranslationServer.set_locale("zh_CN")
	var overlay := Overlay.instantiate()
	root.add_child(overlay)
	var card := overlay.get_node("Card")
	var board := card.get_node("Board")
	var sample := Sample.new()
	var data: Dictionary = sample.Play("OsuLazer")
	var estimate := Estimate.new()
	data.dan_source = estimate
	data.review = true
	data.can_loop = true
	data.rival_notice = "race.health"
	card.moment_requested.connect(func(at: int, practice: bool) -> void: _actions.append([at, practice]))
	overlay.present(data, "", ART, false)
	await _shot("summary")
	var rival: Label = card.get_node("RivalNotice")
	_check(rival.visible and rival.text.contains(tr("race.health")), "summary explains rival exclusion")
	_check(not board.visible and card.get_node("BoardSwitch").visible, "original results remain the default")
	_check(not estimate.requested, "summary skips dan analysis")
	var analysis := card.get_node("Analysis")
	var action_rect: Rect2 = analysis.get_global_rect()
	for path in ["Inspect", "InspectScore"]:
		var area := card.get_node(path)
		_hover(area.get_global_rect().get_center())
		_check(area._motion.amount == 1.0 and analysis._motion.amount == 1.0,
			"hover links the score and judgement regions to analysis even with motion off")
	_hover(Vector2(8, 8))
	_check(analysis._motion.amount == 0.0 and analysis.get_global_rect() == action_rect, "hover preserves layout")
	_click(card.get_node("BoardSwitch").get_global_rect().get_center())
	_check(estimate.requested, "detail sheet requests dan analysis")
	estimate.Loaded.emit({"regular": "Gamma", "ln_dan": "10 mid/high"})
	await _shot("board")
	_check(rival.visible and not rival.get_global_rect().intersects(card.get_node("BoardSwitch").get_global_rect()),
		"detail view keeps the same rival notice clear of actions")
	var dans := board.get_node("Header/Heading/Dans")
	_check(dans.visible and dans.get_node("CourseLabel").text == "pattern.regular" and
			dans.get_node("LongNote").text == "≈ 10 mid/high", "7K regular and LN estimates")
	_check(board.visible and board.layout.items.size() == 8, "eight panels")
	_check(board.get_node("Breakdown").visible and board.get_node("Header/Cover").texture == ART, "grouped details with jacket")
	var history := board.get_node("Canvas/History")
	_check(history._times.size() > 1 and history._times.size() <= 482, "bounded real samples")
	var at: int = history._times[history.selected]
	_check(absi(at - data.performance.worst) < 2, "focus worst life change")
	var box: Rect2 = history.get_global_rect()
	_hover(box.get_center())
	_check(not history.get_node("Guide")._caption.is_empty() and history._times[history.selected] == at,
		"previewing another sample does not move the replay target")
	_hover(Vector2(8, 8))
	_check(history.get_node("Guide")._caption.is_empty(), "leaving the graph clears its readout")
	_click(box.position + box.size * Vector2(0.23, 0.4))
	_check(history._times[history.selected] != at, "select another moment")
	var chosen: int = history.selected
	var report: Control = overlay.report
	data.sections = PackedInt32Array([12000, 13300, 2, 36000, 37000, 4, 87000, 87300, 1])
	var studio := preload("res://pages/play/studio.gd").new()
	var sheet := preload("res://components/studio_sheet.tscn").instantiate()
	root.add_child(studio)
	root.add_child(sheet)
	var source := Node.new()
	studio.add_child(source)
	studio.bind(sheet, report, null, source)
	data.has_offsets = true
	data.replay = "test"
	data.index = 0
	card.analysis_requested.connect(studio.report.bind(data, false))
	_click(card.get_node("Analysis").get_global_rect().get_center())
	await _shot("analysis")
	_check(report.visible and not card.visible and report.get_node("%Misses").is_visible_in_tree(), "independent analysis page")
	var timing := report.get_node("%Timing")
	_check(timing.stats.has("ur") and is_equal_approx(timing.stats.ur, data.spread * 10.0)
		and timing.stats.within_10 <= timing.stats.within_20 and timing.stats.within_20 <= data.hits
		and timing.stats.radius_90 > 0, "report receives round timing precision")
	_check(report.actions.get_child_count() == 4 and not sheet.visible, "tools belong to the page")
	_check(report.get_node("Header/Cover").texture == ART, "analysis uses the same jacket")
	await _check_backdrop(overlay)
	_click(report.get_node("Footer/Back").get_global_rect().get_center())
	_check(not report.visible and card.visible and board.visible and history.selected == chosen, "back preserves the detailed cursor")
	_click(history.get_node("Worst").get_global_rect().get_center())
	_click(history.get_node("Watch").get_global_rect().get_center())
	_click(history.get_node("Loop").get_global_rect().get_center())
	_check(_actions == [[at, false], [at, true]], "replay and practice target the same instant")
	root.size = Vector2i(1280, 720)
	studio.report(data, false)
	await process_frame
	await process_frame
	await _report_actions(report)
	var selected_sections: Array = []
	studio.section.connect(func(index: int, practice: bool) -> void: selected_sections.append([index, practice]))
	var misses := report.get_node("%Misses")
	misses.present(PackedInt32Array([0, 50, 1, 70, 80, 1, 120, 150, 1, 200, 230, 4, 260, 270, 2]), 300, true)
	await process_frame
	var rows: Control = misses.get_node("Sections")
	_click(rows.get_global_rect().position + rows.get_global_rect().size * Vector2(0.2, 0.76))
	_check(misses.get_node("Row/Info").text == "05 / 05", "choose the last visible miss")
	_click(rows.get_node("Options/Practice").get_global_rect().get_center())
	_check(selected_sections == [[4, true]] and not report.visible, "practice follows the selected section")
	var empty := data.duplicate()
	empty.hits = 0
	empty.sections = PackedInt32Array()
	studio.report(empty, false)
	_check(report.get_node("%Timing/Empty").visible and not report.get_node("%Timing/Bars").visible
		and not misses.visible, "empty hit sample and no miss sections")
	report.close(false)
	root.size = Vector2i(2560, 1440)
	await process_frame
	await process_frame
	_click(board.get_node("Header/Edit").get_global_rect().get_center())
	await _shot("layout")
	_check(not rival.visible, "rival notice hidden while editing")
	var tile := board.get_node("Canvas/Score")
	var old: Vector2 = tile.position
	var center: Vector2 = tile.get_global_rect().get_center()
	_drag(center, center + Vector2(100, 80))
	_check(card.editing_layout() and old != tile.position, "move with touch")
	board.layout.place(tile, Vector2(600, 0), 1)
	_check(not board.layout.fits_columns(760, 780), "moved score crosses the column gap")
	board.get_node("%Smaller").pressed.emit()
	board.get_node("%Visibility").pressed.emit()
	_check(not tile.visible and tile.scale.x < 1, "scale and hide")
	board.get_node("%Cancel").pressed.emit()
	_check(not card.editing_layout() and tile.position == old and tile.visible and tile.scale == Vector2.ONE, "cancel restores layout")
	board.edit()
	board.get_node("%Smaller").pressed.emit()
	board.get_node("%Pick").item_selected.emit(1)
	board.get_node("%Visibility").pressed.emit()
	board.save()
	overlay.hide()
	_check(estimate.cancelled and not dans.visible, "release the previous chart's estimate")
	data.erase("dan_source")
	_check(overlay.get_node("Soft/Crop").texture == null, "release blurred cover source")
	_check(board.get_node("Header/Cover").texture == null and report.get_node("Header/Cover").texture == null,
		"release both jackets when leaving results")
	data.erase("rival_notice")
	overlay.show()
	overlay.present(data, "", ART, false)
	_check(not rival.visible and rival.text.is_empty(), "next round clears rival notice")
	overlay.hide()
	overlay.queue_free()
	await process_frame
	overlay = Overlay.instantiate()
	root.add_child(overlay)
	card = overlay.get_node("Card")
	board = card.get_node("Board")
	overlay.present(data, "", ART, false)
	_check(board.visible and board.get_node("Canvas/Score").scale.x < 1 and not board.get_node("Canvas/Accuracy").visible,
		"layout persisted on the next result")
	_check_entrance(overlay, data)
	board.edit()
	board.get_node("%Reset").pressed.emit()
	board.save()
	for item in board.layout.items:
		_check(item.visible and item.scale == Vector2.ONE, "restore " + str(item.name))
	root.size = Vector2i(1280, 720)
	for locale in ["en", "ja", "ko", "zh_CN"]:
		TranslationServer.set_locale(locale)
		rival = card.get_node("RivalNotice")
		for reason in ["health", "rate", "arrangement", "chart", "incomplete", "unreadable", "failed"]:
			var key := "race." + str(reason)
			var line := tr(key)
			var font := rival.get_theme_font("font")
			_check(line != key and font.get_string_size(line, HORIZONTAL_ALIGNMENT_LEFT, -1,
				rival.get_theme_font_size("font_size")).x <= rival.size.x, "rival notice fits " + locale + key)
		var replay: Dictionary = sample.Replay()
		estimate = Estimate.new()
		replay.dan_source = estimate
		if locale != "en":
			replay.title = "Very long song title ".repeat(8)
		overlay.present(replay, "", ART, false)
		estimate.Loaded.emit({"reform": "Epsilon mid", "ln_dan": "15 mid/high" if locale == "en" else ""})
		await process_frame
		dans = board.get_node("Header/Heading/Dans")
		_check(dans.visible and dans.get_node("CourseLabel").text == "pattern.reform" and
				dans.get_node("LongNote").visible == (locale == "en"), "4K optional LN " + locale)
		_check(dans.get_global_rect().end.x <= board.get_node("Header/Notice").get_global_rect().position.x,
				"dan labels fit beside the title " + locale)
		if locale == "en":
			await _shot("board-small")
		_check(card.get_global_rect().end.x <= overlay.size.x and card.get_global_rect().end.y <= overlay.size.y,
			"safe layout " + locale)
		_check(not board.get_node("Canvas/History/Loop").visible, "no incorrect practice affordance")
	card.get_node("BoardSwitch").pressed.emit()
	_check(not board.visible and card.get_node("Score").visible, "back to summary")
	var compact := preload("res://pages/play/results/board/history.tscn").instantiate()
	root.add_child(compact)
	compact.present(data)
	compact.size.x = 400
	await process_frame
	var watch: Rect2 = compact.get_node("Watch").get_rect()
	var loop: Rect2 = compact.get_node("Loop").get_rect()
	_check(not compact.get_node("Worst").get_rect().intersects(watch) and not watch.intersects(loop)
		and loop.end.x <= compact.size.x and loop.end.y <= compact.size.y, "narrow report actions")
	compact.queue_free()
	await _check_sections(overlay, data)
	print("Advanced result layout and curve: ", _issues, " errors")
	quit(int(_issues > 0))
