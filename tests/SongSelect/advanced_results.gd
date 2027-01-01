extends SceneTree
## Isolated profile only. Uses actual offline judgement snapshots and the
## complete overlay, including keyboard, pointer and touch interactions.
const Sample := preload("res://dev/ResultSample.cs")
const Overlay := preload("res://pages/play/results/overlay.tscn")
const ART := preload("res://assets/home/blue-signal.png")
var _issues := 0
var _actions: Array = []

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

func _click(point: Vector2) -> void:
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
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
	data.review = true
	data.can_loop = true
	card.moment_requested.connect(func(at: int, practice: bool) -> void: _actions.append([at, practice]))
	overlay.present(data, "R", "", ART, false)
	await _shot("summary")
	_check(not board.visible and card.get_node("BoardSwitch").visible, "original results remain the default")
	_click(card.get_node("BoardSwitch").get_global_rect().get_center())
	await _shot("board")
	_check(board.visible and board.layout.items.size() == 8, "eight panels")
	_check(board.get_node("Breakdown").visible and board.get_node("Header/Cover").texture == ART, "grouped details with jacket")
	var history := board.get_node("Canvas/History")
	_check(history._times.size() > 1 and history._times.size() <= 482, "bounded real samples")
	var at: int = history._times[history.selected]
	_check(absi(at - data.performance.worst) < 2, "focus worst life change")
	var box: Rect2 = history.get_global_rect()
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
	_check(report.actions.get_child_count() == 4 and not sheet.visible, "tools belong to the page")
	_check(report.get_node("Header/Cover").texture == ART, "analysis uses the same jacket")
	_click(report.get_node("Footer/Back").get_global_rect().get_center())
	_check(not report.visible and card.visible and board.visible and history.selected == chosen, "back preserves the detailed cursor")
	_click(history.get_node("Worst").get_global_rect().get_center())
	_click(history.get_node("Watch").get_global_rect().get_center())
	_click(history.get_node("Loop").get_global_rect().get_center())
	_check(_actions == [[at, false], [at, true]], "replay and practice target the same instant")
	_click(board.get_node("Header/Edit").get_global_rect().get_center())
	await _shot("layout")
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
	_check(board.get_node("Header/Cover").texture == null and report.get_node("Header/Cover").texture == null,
		"release both jackets when leaving results")
	overlay.queue_free()
	await process_frame
	overlay = Overlay.instantiate()
	root.add_child(overlay)
	card = overlay.get_node("Card")
	board = card.get_node("Board")
	overlay.present(data, "R", "", ART, false)
	_check(board.visible and board.get_node("Canvas/Score").scale.x < 1 and not board.get_node("Canvas/Accuracy").visible,
		"layout persisted on the next result")
	board.edit()
	board.get_node("%Reset").pressed.emit()
	board.save()
	for item in board.layout.items:
		_check(item.visible and item.scale == Vector2.ONE, "restore " + str(item.name))
	root.size = Vector2i(1280, 720)
	for locale in ["en", "ja", "ko", "zh_CN"]:
		TranslationServer.set_locale(locale)
		overlay.present(sample.Replay(), "F9", "", ART, false)
		await process_frame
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
	print("Advanced result layout and curve: ", _issues, " errors")
	quit(int(_issues > 0))
