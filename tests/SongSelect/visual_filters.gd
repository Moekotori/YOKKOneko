extends SceneTree
## Run with temporary APPDATA and LOCALAPPDATA. No playback or real song library.

const MAP := """osu file format v14
[General]
Mode: 3
AudioFilename: quiet.ogg
[Metadata]
Artist: Test
Title: Motion Study
Creator: Test
Version: %s
[Difficulty]
CircleSize: 4
[Events]
%s
[TimingPoints]
0,500,4,1,0,100,1,0
[HitObjects]
64,192,1000,1,0,0:0:0:0:
"""
var _page: Control
var _limit: int
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, reason: String) -> void:
	if not ok:
		push_error(reason)
		_errors += 1

func _settle() -> void:
	while _page._busy() and Time.get_ticks_msec() < _limit:
		await process_frame
	_check(not _page._busy(), "media filter timeout")

func _choose(field: String, index: int, selected: int) -> void:
	_page._options()
	var tools := _page.get_node("Tools")
	var row: Control = tools.items.get_node(field)
	_check(row.get_child(selected).button_pressed, "active filter for " + field)
	if DisplayServer.get_name() != "headless" and field == "video" and index == 2:
		await process_frame
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://visual-filters.png")
	row.get_child(index).pressed.emit()
	await _settle()

func _run() -> void:
	if OS.get_environment("NEKO_ISOLATED_ROUND") != "1":
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	var dir := ProjectSettings.globalize_path("user://visuals-%d" % OS.get_process_id())
	DirAccess.make_dir_recursive_absolute(dir)
	FileAccess.open(dir.path_join("quiet.ogg"), FileAccess.WRITE).store_string("OggS")
	FileAccess.open(dir.path_join("clip.mp4"), FileAccess.WRITE).store_string("fixture")
	FileAccess.open(dir.path_join("video.osu"), FileAccess.WRITE).store_string(MAP % ["Video", "Video,0,clip.mp4"])
	FileAccess.open(dir.path_join("sprite.osu"), FileAccess.WRITE).store_string(MAP % [
			"Overlay", "Sprite,Overlay,Centre,dot.png,320,240\n F,0,0,1000,1"])
	var catalog := preload("res://bridge/SongCatalog.cs").new()
	root.add_child(catalog)
	_page = preload("res://pages/song_select/song_select.tscn").instantiate()
	root.add_child(_page)
	_page.configure({"gain": 0.0, "muted": true, "motion": false})
	_limit = Time.get_ticks_msec() + 4500
	_page.bind(catalog, null, dir)
	await _settle()
	_page.bars.query.text = '"Motion Study"'
	var filters := _page.popups.get_node("Filters") as Control
	_page.bars.search.filter_button.pressed.emit()
	var option := filters.get_node("Rows/Storyboard") as Button
	option.button_pressed = true
	option.pressed.emit()
	await _settle()
	_check(_page._chart.version == "Overlay" and _page.bars.query.text == '"Motion Study"', "one click requires storyboard")
	filters.get_node("Rows/All").pressed.emit()
	await _settle()
	_check(_page._group.count == 2 and _page.bars.query.text == '"Motion Study"', "all leaves typed query intact")
	_page.popups.close()
	await _choose("storyboard", 2, 1)
	_check(_page._group.count == 1 and _page._chart.version == "Overlay", "only storyboard")
	await _choose("video", 2, 1)
	_check(_page._count == 0, "both required on one difficulty")
	await _choose("storyboard", 3, 2)
	_check(_page._chart.version == "Video", "recover from empty search")
	await _choose("storyboard", 1, 3)
	await _choose("video", 1, 2)
	_check(_page._group.count == 2 and _page.bars.query.text == '"Motion Study"', "restore quoted query")
	_page.queue_free()
	catalog.queue_free()
	await process_frame
	print("Visual filter controls: %d errors" % _errors)
	quit(int(_errors != 0))
