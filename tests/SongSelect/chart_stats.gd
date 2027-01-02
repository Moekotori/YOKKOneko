extends SceneTree
## Point APPDATA and NEKO_ISOLATED_LIBRARY at the same temporary directory.
const CHARTS := {
	"test.osu": """osu file format v14
[General]
AudioFilename: quiet.wav
Mode: 3
[Metadata]
Title: Mania
Artist: Test
Version: Four
[Difficulty]
CircleSize: 4
OverallDifficulty: 8.75
HPDrainRate: 6
[TimingPoints]
0,500,4,1,0,100,1,0
[HitObjects]
64,192,1000,1,0,0:0:0:0:
320,192,1500,1,0,0:0:0:0:
""",
	"test.bme": "#TITLE Keys\n#WAV01 quiet.wav\n#RANK 0\n#TOTAL 312.5\n#PLAYLEVEL 12\n#00111:01\n",
	"test.bmson": """{"version":"1.0.0","info":{"title":"Pulse","init_bpm":120,"level":8,"judge_rank":83,"total":115},
		"sound_channels":[{"name":"quiet.wav","notes":[{"x":1,"y":480}]}]}""",
	"test.sm": """#TITLE:Steps;#MUSIC:quiet.wav;#BPMS:0=150;
		#NOTES:dance-single::Hard:13:0:1000,0100;""",
	"test.mc": """{"meta":{"mode":0,"song":{"title":"Key"},"mode_ext":{"column":4},"audio":"quiet.wav"},
		"time":[{"beat":[0,0,1],"bpm":160}],"note":[{"beat":[2,0,1],"column":1},{"beat":[4,0,1],"column":2,"endbeat":[5,0,1]}]}""",
	"test.qua": """Mode: Keys7
Title: Seven
AudioFile: quiet.wav
TimingPoints: [{Bpm: 180}]
HitObjects: [{StartTime: 1000, Lane: 2}, {StartTime: 2000, Lane: 7}]
"""
}
const EXPECTED := {
	"osu!mania": ["OD 8.75 → 9.5", "HP 6"], "BMS": ["RANK 0", "TOTAL 312.5", "LV 12"],
	"BMSON": ["RANK 83%", "TOTAL 115%", "LV 8"], "Etterna": ["METER 13", "J7"],
	"Malody": ["JUDGE C"], "Quaver": ["JUDGE 100%"]
}
var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		errors += 1

func _check_names(page: Node, fixture: Node, row: Control) -> void:
	var data: Dictionary = page._chart.duplicate()
	var title: Label = row.get_node("../Title")
	var version: Label = row.get_node("Version")
	var love: Control = row.get_node("../Love")
	var params: Label = row.get_node("Parameters")
	data.title = "When the Last Train Leaves the City and Every Light Goes Out Across the Bay"
	data.version = "Sky is the Limit (Extended Mix)"
	data.has_sv = true
	page.info.present(fixture, page._group, data, 1.0, false)
	_check(title.get_line_count() == 2 and title.get_visible_line_count() == 2 and
			title.get_global_rect().end.x < love.get_global_rect().position.x, "Wrapped song title beside favourite")
	_check(version.get_visible_line_count() == 1 and version.tooltip_text.is_empty() and
			version.size.x * version.scale.x > 300, "Name uses the space above the metrics")
	data.version = "星空下的旅人和那场一直没有结束的雨".repeat(4)
	page.info.update_stars(data)
	_check(version.get_line_count() == 2 and version.get_visible_line_count() == 2 and
			version.get_global_rect().end.y <= params.get_global_rect().position.y and
			version.get_global_rect().end.x <= row.get_global_rect().end.x, "Two lines with SV and chart parameters")
	data.version = "Another difficulty ".repeat(16)
	page.info.update_stars(data)
	var lines := version.get_line_count()
	_check(lines > 2 and version.tooltip_text == version.text, "Full difficulty tooltip")
	var click := InputEventMouseButton.new()
	click.position = version.get_global_rect().get_center()
	click.button_index = MOUSE_BUTTON_LEFT
	for i in range(1, lines):
		click.pressed = true
		root.push_input(click, true)
		click.pressed = false
		root.push_input(click, true)
		_check(version.lines_skipped == i % (lines - 1), "Read all lines and return to the start")
	page.info.present(fixture, page._group, page._chart, 1.0, false)
	_check(title.get_visible_line_count() == 1 and version.get_visible_line_count() == 1 and
			version.tooltip_text.is_empty(), "Restore short names")

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if profile.is_empty() or not OS.get_user_data_dir().simplify_path().begins_with(profile + "/"):
		push_error("Set APPDATA and NEKO_ISOLATED_LIBRARY to the same temporary directory")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	var fixture := preload("res://dev/song_select_preview.tscn").instantiate()
	root.add_child(fixture)
	await process_frame
	var page := fixture.get_node("Select")
	var model := fixture.get_node("Judgement/Model")
	var row := page.get_node("Surface/Details/Info/Stats")
	var params: Label = row.get_node("Parameters")
	page.configure({"gain": 0.0, "muted": true, "motion": false})
	_check(params.is_visible_in_tree() and params.text == "OD 9   HP 6", "Initial difficulty " + params.text)
	page._difficulty(0)
	_check(params.text == "OD 4   HP 3", "Switch difficulty " + params.text)
	page._difficulty(1)
	if DisplayServer.get_name() != "headless":
		await create_timer(0.35).timeout
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://song-select.png")
	_check_names(page, fixture, row)
	var folder := profile.path_join("charts-%d" % OS.get_process_id())
	DirAccess.make_dir_recursive_absolute(folder)
	FileAccess.open(folder.path_join("quiet.wav"), FileAccess.WRITE).close()
	for name in CHARTS:
		var file := FileAccess.open(folder.path_join(name), FileAccess.WRITE)
		file.store_string(CHARTS[name])
		file.close()
	var catalog := preload("res://bridge/SongCatalog.cs").new()
	root.add_child(catalog)
	catalog.Scan(folder, "")
	await catalog.Scanned
	catalog.Scan("@restore", "")
	await catalog.Scanned
	catalog.Filter("", 0, 0, 0, -1, -1, 0, -1, false)
	await catalog.Listed
	var seen := {}
	for i in CHARTS.size():
		var slot: Vector2i = catalog.LocateChart(i)
		if slot.x < 0:
			break
		var chart: Dictionary = catalog.Level(slot.x, slot.y)
		var format: String = chart.format
		# Select the chart's preference group before editing its rule.
		page.chart_changed.emit(chart)
		model.SelectStyle("OsuLazer")
		match format:
			"osu!mania":
				model.SetOd(95)
			"Etterna":
				model.SelectStyle("Etterna")
				model.SetLevel(7)
			"Quaver", "Malody":
				model.SelectFamily(format)
		page.set_judgement(model.Selection())
		chart.version = "Long difficulty name ".repeat(4)
		page.info.update_stars(chart)
		await process_frame
		print(format, " ", params.text)
		_check(params.is_visible_in_tree() and Array(params.text.split("   ")) == EXPECTED[format], format)
		var version: Label = row.get_node("Version")
		_check(version.get_visible_line_count() == version.get_line_count() and
				version.get_global_rect().end.y <= params.get_global_rect().position.y and
				params.get_rect().end.x < row._metrics_x and
				row._metrics_x + row._metrics_width * row._metrics_scale <= row.size.x, "Layout " + format)
		if format == "osu!mania":
			model.ClearOd()
			page.set_judgement(model.Selection())
			_check(params.text == "OD 8.75   HP 6", "OD reset leaves chart values intact")
		if format in ["Quaver", "Malody"]:
			model.SelectStyle("OsuLazer")
			page.set_judgement(model.Selection())
			_check(params.text == ("LN 50.0%" if format == "Malody" else "LN 0.0%"), "Fallback " + format)
			if chart.unit == "pending":
				catalog.RequestStars(PackedInt32Array([i]), 0)
				await catalog.StarsLoaded
			page.info.update_stars(catalog.Level(slot.x, slot.y))
			_check(params.text.begins_with("NPS "), "Rated " + format + " " + params.text)
		seen[format] = true
	_check(seen.size() == EXPECTED.size(), "Catalog formats")
	quit(0 if errors == 0 else 1)
