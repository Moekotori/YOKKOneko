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
	panel.present({"title":"Course", "total":1, "stages":[song]})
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
	if not menu.visible or menu.get_item_id(1) != menu.COPY or menu.get_item_metadata(1) != song.sabun_url:
		push_error("Missing chart link")
		quit(1)
		return
	panel.clear()
	print("BMS event and sabun menus passed.")
	quit(1 if menu.visible else 0)
