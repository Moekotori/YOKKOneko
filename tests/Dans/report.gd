extends SceneTree
## Result presentation only. No catalogue, device or user scores required.

var _failed := false

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		_failed = true
		push_error(message)

func _run() -> void:
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	TranslationServer.set_locale("zh_CN")
	var overlay := preload("res://pages/play/results/overlay.tscn").instantiate()
	root.add_child(overlay)
	var report: Control = overlay.get_node("DanReport")
	var slots := report.get_node("Songs")
	var result: Dictionary = preload("res://dev/ResultSample.cs").new().Play("OsuLazer")
	var songs: Array[Dictionary] = [
		{"number": 1, "title": "晨风", "accuracy": 99.123, "miss": 2},
		{"number": 2, "title": "Moonlit Garden", "accuracy": 100.0, "miss": 0},
		{"number": 3, "title": "Afterimage", "accuracy": 97.718, "miss": 3},
		{"number": 4, "title": "Morning Star", "accuracy": 97.92, "miss": 0},
	]
	result.dan = {"name": "夜行段位   ·   七段", "verdict": "Clear", "passed": true,
			"target": 96.0, "pause": "BetweenSongs", "independent": false, "songs": songs}
	overlay.present(result, "R", "", preload("res://assets/home/blue-signal.png"), false)
	await process_frame
	_check(report.is_visible_in_tree() and report.get_node("Verdict").text == tr("dan.verdict.Clear"),
			"Challenge keeps its verdict")
	var values := ["99.12%", "100.00%", "97.72%", "97.92%"]
	for i in values.size():
		var slot := slots.get_child(i)
		_check(slot.is_visible_in_tree() and slot.get_node("Metric/Accuracy").text == values[i],
				"Each song has its own accuracy at slot %d" % i)
	_check(report.get_global_rect().end.y <= overlay.size.y, "Report fits below score")
	if "--capture" in OS.get_cmdline_user_args() and DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://dan-report.png")
	root.size = Vector2i(1280, 720)
	result.erase("dan")
	songs.append({"number": 5, "title": "", "accuracy": 0.0, "miss": 2})
	songs.append({"number": 6, "title": "", "accuracy": -1.0, "miss": 0})
	result.dan_songs = songs
	overlay.get_node("Rotation").show()
	for locale in ["zh_CN", "en", "ja", "ko"]:
		TranslationServer.set_locale(locale)
		overlay.present(result, "R", "", null, false)
		await process_frame
		await process_frame
		_check(report.get_node("Verdict").text == tr("dan.song_accuracy") and report.get_node("Next").visible,
				"Ordinary launch has no verdict and offers the next page")
		var second := slots.get_child(1)
		_check(second.get_node("Metric").size.x <= second.size.x, locale + " accuracy fits its column")
		var next: Rect2 = overlay.get_node("Rotation").get_global_rect()
		_check(report.get_global_rect().end.y <= next.position.y and next.end.y <= overlay.size.y,
				"Breakdown and rotation fit together")
		report.get_node("Next").pressed.emit()
		_check(slots.get_child(0).get_node("Metric/Accuracy").text == "0.00%" and
				second.get_node("Metric/Accuracy").text == "—" and not slots.get_child(2).visible,
				"All misses, unplayed and unused slots stay distinct")
	result.erase("dan_songs")
	overlay.present(result, "R", "", null, false)
	_check(not report.visible, "No leftover breakdown on a regular song")
	print("Dan song results: ", "failed" if _failed else "passed")
	quit(1 if _failed else 0)
