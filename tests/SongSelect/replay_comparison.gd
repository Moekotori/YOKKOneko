extends SceneTree
## An isolated analysis page. No library, sound device or history writes.

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	var sheet := preload("res://components/studio_sheet.tscn").instantiate()
	root.add_child(sheet)
	var studio := preload("res://pages/play/studio.gd").new()
	root.add_child(studio)
	var report := preload("res://pages/play/review/report.tscn").instantiate()
	root.add_child(report)
	studio.bind(sheet, report, null)
	var rows: Array[Dictionary] = []
	for key in ["stable ACC", "lazer ACC", "replays.max_combo", "MAX", "300", "200", "100", "50", "MISS"]:
		var accuracy: bool = key.ends_with("ACC")
		var value: float = 0.97654 if accuracy else 10000
		var correction := 0 if accuracy or key != "MAX" else 1
		rows.append({"label": key, "recorded": value, "computed": value + correction, "percent": accuracy})
	var result := {"previous": -1, "watched": true, "practice": false, "comparison": {"metrics": rows, "legacy": true},
		"early": 127, "median": 2, "late": 141, "histogram": PackedInt32Array(),
		"curve": PackedFloat64Array(), "mean": 0.3, "spread": 15.2, "hits": 269,
		"accuracy": 97.654, "stars": 4.0, "warning": "", "replay": ""}
	for locale in ["zh_CN", "ja", "ko", "en"]:
		TranslationServer.set_locale(locale)
		studio.report(result, false)
		var section: Control = report.get_node("%ReplayComparison")
		var grid: GridContainer = section.get_node("%Grid")
		# Probe the comparison component independently of the scaled 1664-wide page.
		section.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
		for width: int in [984, 456, 984]:
			section.custom_minimum_size.x = width
			for i in 5:
				await process_frame
			var vertical := width < 600
			if grid.columns != (3 if vertical else 10) or grid.get_child_count() != 30 or grid.size.x > width:
				push_error("Replay table layout %s %d %s %d" % [locale, width, grid.size, grid.columns])
				quit(1)
				return
			var original: Label = grid.get_child(13 if vertical else 14)
			var recomputed: Label = grid.get_child(14 if vertical else 24)
			if original.text != "10000" or recomputed.text != "10001" or original.get_theme_color("font_color") == recomputed.get_theme_color("font_color"):
				push_error("Wrong source or comparison highlighting")
				quit(1)
				return
		section.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		section.custom_minimum_size.x = 0
		if DisplayServer.get_name() != "headless" and locale == "zh_CN":
			await RenderingServer.frame_post_draw
			root.get_texture().get_image().save_png("user://comparison.png")
	result.comparison = {}
	studio.report(result, false)
	if report.get_node("%ReplayComparison").visible:
		push_error("Non-osu result retained the previous recording")
		quit(1)
		return
	print("Replay result comparison passed")
	quit()
