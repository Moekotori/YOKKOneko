extends SceneTree
## Exercise the actual ranking hit targets without reading or exporting player files.

class Catalog extends "res://dev/song_select_preview.gd":
	func Scores(index: int, recent: bool, first: int, count: int) -> Dictionary:
		var data := super.Scores(index, recent, first, count)
		if data.rows.size() >= 8:
			data.rows[1].replay = "second"
			data.rows[1].preset = "sample"
			for i in [6, 7]:
				data.rows[i].merge({"file": "take-%d.mr" % i, "player": "Guest", "game": "Malody",
					"local": false, "rival": false, "failed": i == 6})
		return data

var _errors := 0
var _menu: Control
var _played: Array[String] = []

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_errors += 1

func _click(point: Vector2, button := MOUSE_BUTTON_RIGHT) -> void:
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = point
		event.button_index = button
		event.pressed = down
		root.push_input(event, true)

func _key(code: Key) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	for down in [true, false]:
		event.pressed = down
		root.push_input(event, true)

func _item(caption: String) -> Button:
	for button: Button in _menu.get_node("Items").get_children():
		if button.text == caption:
			return button
	return null

func _ask_delete(point: Vector2) -> void:
	_click(point)
	await process_frame
	var remove := _item("select.delete_record")
	_check(remove != null, "Delete action is available")
	if remove:
		_click(remove.get_global_rect().get_center(), MOUSE_BUTTON_LEFT)
	await process_frame

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var demo := preload("res://dev/song_select_preview.tscn").instantiate()
	demo.set_script(Catalog)
	root.add_child(demo)
	await process_frame
	var page := demo.get_node("Select")
	page.configure({"gain": 0.0, "muted": true, "motion": false})
	var scores := page.get_node("Surface/Details/Scores")
	var report := page.get_node("ScoreReport")
	_menu = page.popups.score_menu
	page.chosen.connect(func(_index: int, data: Dictionary) -> void: _played.append(data.get("replay_path", "")))
	var last: Rect2 = scores._views[7].get_global_rect()
	var play := last.end - Vector2(30, 32)
	_click(play)
	await process_frame
	_check(_menu.is_visible_in_tree() and not report.visible and _played.is_empty(), "Right click on play opens only the menu")
	_check(_item("race.choose") != null and _item("take.mods") != null and _item("take.export") != null,
		"Completed imports offer rival, mod and export actions")
	_check(page.popups.get_global_rect().encloses(_menu.get_global_rect()) and _menu.get_global_rect().end.y <= play.y,
		"Last-row menu fits above the cursor")
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://score-menu.png")
	_key(KEY_ESCAPE)
	_check(not page.popups.visible and page._chart.index == 31, "Escape only dismisses the menu")
	_click(scores._views[6].get_global_rect().get_center())
	_check(_item("race.choose") == null and _item("studio.watch") != null, "Failed plays cannot be rivals")
	_click(Vector2(900, 500), MOUSE_BUTTON_LEFT)
	_check(not page.popups.visible, "Click outside dismisses")
	var local: Vector2 = scores._views[1].get_global_rect().get_center()
	var presets: Array[String] = []
	page.score_mods_requested.connect(func(preset: String) -> void: presets.append(preset))
	_click(local)
	await process_frame
	_key(KEY_DOWN)
	_key(KEY_DOWN)
	_key(KEY_ENTER)
	_check(presets == ["sample"] and not page.popups.visible, "Keyboard applies the clicked score's preset")
	_click(local)
	await process_frame
	_check(_item("take.export").pressed.has_connections(), "Local export stays connected after menu setup")
	var watch := _item("studio.watch")
	if watch:
		_click(watch.get_global_rect().get_center(), MOUSE_BUTTON_LEFT)
	_check(_played == ["@local:second"] and not page.popups.visible, "Watch targets the clicked local recording")
	_click(play)
	scores.scroll(1)
	_check(not page.popups.visible, "Recycling a row invalidates its menu")
	_click(scores._views[0].get_global_rect().get_center())
	_check(_item("select.score_details") != null and _item("studio.watch") == null and _item("take.export") == null,
		"Old score with no replay offers details only")
	_key(KEY_ENTER)
	_check(report.visible and report._row == scores._rows[0], "Keyboard opens the clicked score after scrolling")
	var card := report.get_node("Overlay/Card")
	_check(not card.export_button.visible and not card.get_node("Analysis").visible,
		"Scores without replays have no export or action sheet")
	var notice := report.get_node("ExportNotice") as Control
	var message := notice.get_node("Row/Message")
	var path := "C:/Sample/YOKKO/Replays/take.ynr"
	report._export_finished("take.saved", [path], report._snapshot)
	await process_frame
	_check(notice.mouse_default_cursor_shape == Control.CURSOR_POINTING_HAND and notice.tooltip_text == path,
		"Export success exposes the saved file")
	var motion := InputEventMouseMotion.new()
	motion.position = message.get_global_rect().get_center()
	root.push_input(motion, true)
	_check(root.gui_get_hovered_control() == notice, "Export notice receives input above the report")
	_click(notice.get_node("Row/Close").get_global_rect().get_center(), MOUSE_BUTTON_LEFT)
	_check(not notice.visible and report.visible, "Close dismisses only the notification")
	notice.post("studio.save_error")
	_check(notice.mouse_default_cursor_shape == Control.CURSOR_ARROW and notice.tooltip_text.is_empty(),
		"Reused notification forgets the file")
	_key(KEY_ESCAPE)
	_click(play, MOUSE_BUTTON_LEFT)
	_check(_played == ["@local:second", "take-7.mr"], "Left-click play remains available")
	scores.scroll(-1)
	var sheet := page.get_node("Tools")
	var first: Vector2 = scores._views[0].get_global_rect().get_center()
	var next: int = scores._rows[1].score
	await _ask_delete(first)
	_check(sheet.visible and scores._total == 10 and root.gui_get_focus_owner() == sheet.actions.get_child(0),
		"Deletion requires confirmation and defaults to Cancel")
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://score-confirm.png")
	_key(KEY_ENTER)
	_check(not sheet.visible and scores._total == 10, "Default cancellation preserves scores")
	await _ask_delete(first)
	_key(KEY_ESCAPE)
	_check(not sheet.visible and scores._total == 10, "Escape preserves scores")
	await _ask_delete(first)
	if sheet.visible:
		_click(sheet.actions.get_child(-1).get_global_rect().get_center(), MOUSE_BUTTON_LEFT)
	_check(not sheet.visible and scores._total == 9 and scores._rows[0].score == next and scores._rows[0].best,
		"Confirmed deletion only removes the selected score and promotes the next best")
	print("Score menu checks: %d errors" % _errors)
	quit(int(_errors > 0))
