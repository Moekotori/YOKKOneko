extends SceneTree

var errors := 0
func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, context: String) -> void:
	if not ok:
		push_error(context)
		errors += 1

func _capture(name: String) -> void:
	if DisplayServer.get_name() == "headless":
		return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("user://" + name + ".png")

func _run() -> void:
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560,1440)
	var page := preload("res://pages/play/play.tscn").instantiate()
	root.add_child(page)
	await process_frame
	var data := {"index": 0, "identity": "studio-test", "title": "Test", "version": "4K",
		"stable_ms": -8, "end_ms": 22640, "length": 23, "rating": "Neko 3.25   /   8 NPS"}
	var studio := page.get_node("Studio")
	var sheet := page.get_node("Sheet")
	page.fit_safe_area(Vector2(136,0), Vector2(0,28))
	_check(page.get_node("Select/Cover").size == page.size and page.get_node("Select/Surface").position.x == 136,
		"notch inset must not leave an empty strip beside cover art")
	_check(sheet.z_index > 1 and page.get_node("Select/Popovers").z_index > 1, "dialogs must cover the active card")
	page.fit_safe_area(Vector2.ZERO, Vector2.ZERO)
	studio.open(data, false)
	await process_frame
	await process_frame
	_check(sheet.visible and sheet.items.get_child_count() >= 8, "setup inputs")
	await _capture("setup")
	studio._apply(true)
	await process_frame
	_check(studio._stop.value > 22.6, "practice bounds")
	studio._preset(1000, 1000)
	studio._start_practice()
	_check(sheet.visible, "empty range rejected")
	sheet.close()
	studio.paused({"watch": true, "speed": 1.0}, false)
	_check(sheet.actions.get_child_count() == 6, "replay speeds")
	sheet.close()
	var bins := PackedInt32Array()
	var points := PackedFloat64Array()
	for i in 41:
		bins.append(roundi(38.0 * exp(-pow((i - 21) / 5.5, 2))))
		points.append(0.94 + 0.015 * sin(i * 0.3) + i * 0.001)
	studio.report({"previous": 820000, "score": 853321, "personal": 92.0, "accuracy": 97.3,
		"practice": false, "watched": false, "early": 102, "late": 124, "median": 6, "mean": 3.8,
		"hits": 234, "spread": 24.0, "histogram": bins, "curve": points, "stars": 3.25,
		"warning": "", "replay": "test", "index": 0, "chart": "studio-test"}, false)
	await process_frame
	await process_frame
	_check(sheet.visible and sheet.actions.get_child_count() == 2, "analysis actions")
	await _capture("analysis")
	sheet.close()
	page.queue_free()
	await process_frame
	print("Play setup and analysis UI checks: ", errors, " errors")
	quit(int(errors != 0))
