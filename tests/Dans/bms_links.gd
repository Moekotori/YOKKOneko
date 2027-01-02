extends SceneTree
## Exercise only the menu. No browser, clipboard or network access.

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var panel := preload("res://pages/dan/bms_songs.tscn").instantiate()
	root.add_child(panel)
	var song := {
		"title":"Test", "artist":"Local", "level":7, "hash":"a".repeat(32), "installed":false,
		"page":"https://bmssearch.net/bmses/test", "difference":"https://bmssearch.net/patterns/test",
		"event_page":"https://manbow.nothing.sh/event/event.cgi?action=More_def&num=17&event=103",
		"sabun_url":"https://example.org/chart.zip"
	}
	panel.present({"title":"Course", "keys":7, "total":1, "stages":[song]})
	panel.update_state({}, {})
	await process_frame
	var menu: PopupMenu = panel.get_node("Links")
	var row := panel.get_node("Scroll/Rows").get_child(0)
	row.get_node("Source").pressed.emit()
	if not menu.visible or menu.item_count != 2 or menu.get_item_metadata(1) != song.event_page:
		push_error("Missing Manbow source")
		quit(1)
		return
	menu.hide()
	await process_frame
	row.get_node("Get").pressed.emit()
	if not menu.visible or menu.get_item_id(1) != menu.COPY or menu.get_item_metadata(1) != song.sabun_url \
			or menu.item_count != 4 or menu.get_item_metadata(2) != menu.MOCHA + song.hash \
			or menu.get_item_metadata(3) != menu.LR2DB + song.hash:
		push_error("Missing chart link")
		quit(1)
		return
	menu.hide()
	await process_frame
	var grade := {"title":"DP", "keys":14, "series":"BMS · GENOSIDE 2018 DP", "total":1, "stages":[song], "built_in":true}
	song.manual = true
	song.difference = ""
	song.work_url = "https://example.org/work"
	panel.present(grade)
	panel.update_state({}, {})
	var guide: Button = panel.get_node("Guide")
	var imports := []
	panel.manual_requested.connect(func() -> void: imports.append(true))
	panel.get_node("All").pressed.emit()
	row.get_node("Get").pressed.emit()
	if not guide.visible or panel.get_node("All").disabled or row.get_node("Get").disabled or imports.size() != 2:
		push_error("Manual-only DP stage and course must both offer import")
		quit(1)
		return
	guide.pressed.emit()
	if not menu.visible or menu.item_count != 2 or menu.get_item_metadata(0) != menu.PACKAGE_2018:
		push_error("Missing GENOSIDE package guide")
		quit(1)
		return
	menu.hide()
	await process_frame
	row.get_node("Source").pressed.emit()
	if menu.item_count != 3 or menu.get_item_id(2) != menu.COPY or menu.get_item_metadata(2) != song.work_url:
		push_error("Missing copy-only original work link")
		quit(1)
		return
	grade.built_in = false
	panel.present(grade)
	if guide.visible or menu.visible:
		push_error("Local courses must not inherit a guide from their series name")
		quit(1)
		return
	panel.clear()
	print("BMS event and sabun menus passed.")
	quit(1 if menu.visible else 0)
