extends SceneTree
## Use an isolated APPDATA. Read real .qua files without starting playback.

const SOURCE := """Mode: Keys4
Title: Glass Current
Artist: Neko
Creator: YOKKO
AudioFile: silent.ogg
DifficultyName: %s
TimingPoints: [{Bpm: 120}]
BPMDoesNotAffectScrollVelocity: true
InitialScrollVelocity: 1
%s
HitObjects:
- {Lane: 1, StartTime: 200, EndTime: 2100}
- {Lane: 2, StartTime: 750, TimingGroup: Back}
- {Lane: 3, StartTime: 950}
- {Lane: 4, StartTime: 1250}
- {Lane: 2, StartTime: 1400}
- {Lane: 4, StartTime: 1700, EndTime: 2500}
- {Lane: 3, StartTime: 3000}
"""
const EFFECT := """TimingGroups:
  Back: !ScrollGroup
    InitialScrollVelocity: -1
ScrollSpeedFactors: [{Multiplier: 1}, {StartTime: 1800, Multiplier: -1}, {StartTime: 2200, Multiplier: 2}]
SliderVelocities: [{StartTime: 1000, Multiplier: -1}, {StartTime: 1600, Multiplier: 2}]"""

var _errors := 0
var _page: Control
var _catalog: Node
var _deadline: int
var _loaded := false

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, reason: String) -> void:
	if not ok:
		push_error(reason)
		_errors += 1

func _settle() -> void:
	while _page._busy() and Time.get_ticks_msec() < _deadline:
		await process_frame
	_check(not _page._busy(), "catalog timeout")

func _capture(name: String) -> void:
	if DisplayServer.get_name() == "headless":
		return
	await create_timer(0.29).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("user://" + name + ".png")

func _mark(key: String) -> void:
	_page._options()
	var sheet := _page.get_node("Tools")
	for row in sheet.items.get_children():
		for button in row.get_children():
			if button is Button and button.text == key:
				button.pressed.emit()
				return
	_check(false, "Missing " + key)
	sheet.close()

func _run() -> void:
	if not OS.has_environment("NEKO_ISOLATED_ROUND"):
		push_error("Use a temporary APPDATA and NEKO_ISOLATED_ROUND=1")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	var dir := ProjectSettings.globalize_path("user://scroll-%s" % OS.get_process_id())
	DirAccess.make_dir_recursive_absolute(dir)
	FileAccess.open(dir.path_join("silent.ogg"), FileAccess.WRITE).store_string("OggS")
	FileAccess.open(dir.path_join("a.qua"), FileAccess.WRITE).store_string(SOURCE % ["Still", ""])
	FileAccess.open(dir.path_join("b.qua"), FileAccess.WRITE).store_string(SOURCE % ["Refraction", EFFECT])
	_catalog = preload("res://bridge/SongCatalog.cs").new()
	root.add_child(_catalog)
	_page = preload("res://pages/song_select/song_select.tscn").instantiate()
	root.add_child(_page)
	_page.configure({"gain": 0.0, "muted": true, "motion": true})
	_deadline = Time.get_ticks_msec() + 4500
	_page.bind(_catalog, null, dir)
	await _settle()
	_check(_page._count == 1 and _page._group.get("count", 0) == 2, "two sibling difficulties")
	if _errors:
		quit(1)
		return
	var sv := 0 if _catalog.Level(0, 0).version == "Refraction" else 1
	while _catalog.Level(0, sv).unit == "pending" and Time.get_ticks_msec() < _deadline:
		await process_frame
	_page._select(0, sv)
	var badge: Label = _page.info.get_node("Info/Stats/SV")
	var rows: Control = _page.carousel.get_node("Rows")
	while not (badge.visible and rows.marked.get_node("SV").visible) and Time.get_ticks_msec() < _deadline:
		await process_frame
	_check(badge.visible and rows.marked.get_node("SV").visible, "selected SV and card badge")
	var nsv: BaseButton = _page.bars.get_node("Footer/NSV")
	var rail: Control = _page.bars.player.get_node("Seek")
	_check(nsv.visible, "SV reveals NSV")
	await create_timer(0.29).timeout
	_check(not nsv.disabled and nsv.get_global_rect().end.x < rail.get_global_rect().position.x, "expanded NSV fits before the player")
	_check(not rows.get_child(1 - sv).get_node("SV").visible, "ordinary sibling")
	_mark("select.sv_no")
	_check(not badge.visible and not rows.marked.get_node("SV").visible, "suppress automatic label")
	await create_timer(0.05).timeout
	var partial := nsv.size.x
	_check(nsv.disabled and partial > 0 and partial < nsv.WIDTH, "NSV dismisses smoothly without catching clicks")
	_mark("select.sv_auto")
	_check(nsv.size.x == partial, "reversing the animation keeps its current width")
	_page._set_motion(false, false)
	_check(nsv.size.x == nsv.WIDTH and not nsv.disabled, "reduced motion finishes the reveal")
	_check(badge.visible, "return to automatic")
	_page._difficulty(1 - sv)
	_check(not badge.visible and not nsv.visible and nsv.size.x == 0, "clear SV on difficulty switch")
	_mark("select.sv_yes")
	_check(badge.visible and rows.marked.get_node("SV").visible and nsv.visible, "manual mark on ordinary chart")
	_mark("select.sv_auto")
	_page._set_motion(true, false)
	_page.navigation.set_format(_page.navigation.FORMATS.find("Quaver"))
	await _settle()
	_check(_page._group.count == 2 and _page._chart.format == "Quaver", "Quaver mode includes both difficulties")
	_page.bars.query.text = "sv=yes"
	_page._filter()
	await _settle()
	_check(_page._count == 1 and _page._group.count == 1 and _page._chart.version == "Refraction",
		"filter on the effective label")
	var card: Control = _page.carousel._active
	_check(rows.marked == null and card.get_node("SV").visible and card.get_node("Artist").text.contains("[4K] Refraction"),
		"The only matching difficulty and SV badge share the song card")
	_page.bars.query.clear()
	_page.navigation.set_format(_page.navigation.FORMATS.find("SV"))
	await _settle()
	_check(_page._group.count == 1 and _page._chart.version == "Refraction", "SV mode includes Quaver charts")
	_mark("select.sv_no")
	await _settle()
	_check(_page._count == 0, "manual change refreshes SV mode with an empty search box")
	_page.navigation.set_format(0)
	await _settle()
	_page._select(0, sv)
	_mark("select.sv_auto")
	_page.get_node("Listen").stop()
	var audio := preload("res://app/WindowsAudio.cs").new()
	var mods := preload("res://bridge/ModBridge.cs").new()
	var preview := preload("res://bridge/SongPreview.cs").new()
	for node in [audio, mods, preview]:
		root.add_child(node)
	preview.Bind(audio, _catalog, mods, 0, "", 48000, 0)
	var player: Control = _page.bars.player
	player.bind(preview)
	player._chart = _page._chart.index
	player.pattern_loaded.connect(func(lanes: Array, projection: RefCounted) -> void:
		_loaded = projection != null or not lanes.is_empty())
	_page.info.enable_preview(true)
	_page.info.get_node("Scores/Keys").set_window_ms(1350)
	var field: Control = _page.info.get_node("Scores/Keys/Lanes")
	preview.RequestPattern(player._chart, 3)
	while not _loaded and Time.get_ticks_msec() < _deadline:
		await process_frame
	_check(_loaded and field._projection != null and player.get_node("Seek").readout(.15).contains("SSF"),
		"zoom-aware progress and SV painter")
	var bound: RefCounted = field._projection
	preview.InvalidateSelection()
	field.reset(4, false)
	_check(not player.prepare(player._chart) and field._projection == bound and bound != null,
		"restore the same projection after the audio session was invalidated")
	for t in [1.75, 0.9, 0.55]:
		_page.info.tick(t)
		await process_frame
	await _capture("sv-select")
	_page._options()
	await _capture("sv-options")
	_page.get_node("Tools").close()
	player.suspend()
	_check(field._projection == null and field._lanes.is_empty(), "suspend releases projection")
	mods.ToggleMod("constant-speed")
	player._chart = _page._chart.index
	preview.RequestPattern(player._chart, 3)
	while not _loaded and Time.get_ticks_msec() < _deadline:
		await process_frame
	_check(_loaded and field._projection != null and field._projection != bound and badge.visible
		and player.get_node("Seek").data.low.is_empty(),
		"CS restores straight preview while retaining label")
	_page._difficulty(1 - sv)
	_check(field._projection == null and field._lanes.is_empty() and not badge.visible, "clear preview and label on switch")
	print("SV selection: %d errors" % _errors)
	quit(int(_errors != 0))
