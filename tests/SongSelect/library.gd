extends SceneTree
## Real C# catalog, bundled fixture as an external source. Use a temporary APPDATA.

class PreviewProbe extends Node:
	@warning_ignore("unused_signal")
	signal PatternReady(index: int, lanes: Array, density: PackedByteArray)
	var stops := 0
	var updates := 0

	func StopPreview() -> void: stops += 1
	func InvalidateSelection() -> void: updates += 1
	func Busy() -> bool: return true
	func ExclusivePreview() -> bool: return false
	func Paused() -> bool: return true
	func Listen(_index: int) -> void: pass

var _catalog: Node
var _page: Control
var _preview: PreviewProbe
var _deadline: int
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_errors += 1

func _open(source: String) -> void:
	_catalog = preload("res://bridge/SongCatalog.cs").new()
	root.add_child(_catalog)
	_page = preload("res://pages/song_select/song_select.tscn").instantiate()
	root.add_child(_page)
	_page.configure({"gain": 0.0, "muted": true, "motion": false})
	_preview = PreviewProbe.new()
	_page.add_child(_preview)
	_page.bind(_catalog, _preview, source)
	await _ready_list()

func _ready_list() -> void:
	while _page._busy() and Time.get_ticks_msec() < _deadline:
		await process_frame
	_check(not _page._busy(), "Selection timed out")

func _close() -> void:
	_page.queue_free()
	_catalog.queue_free()
	await process_frame

func _fixture(directory: String) -> void:
	_check(DirAccess.make_dir_recursive_absolute(directory) == OK, "Temporary chart folder")
	for stem in ["blue_signal", "waterfall"]:
		for suffix in ["_4k.osu", "_7k.osu"]:
			var name: String = stem + suffix
			var asset := ProjectSettings.globalize_path("res://assets/audio/" + name)
			_check(DirAccess.copy_absolute(asset, directory.path_join(name)) == OK, "Copy chart fixture")
		# The preview probe does not decode audio.
		FileAccess.open(directory.path_join(stem + ".ogg"), FileAccess.WRITE).close()

func _find_row(key: String) -> Control:
	for row in _page.get_node("LibraryPanel").items.get_children():
		for item in row.get_children():
			if (item is Label or item is Button) and item.text == key:
				return item
	return null

func _picker() -> void:
	_page.manage_library()
	while _find_row("library.osu.searching") and Time.get_ticks_msec() < _deadline:
		await process_frame
	_check(not _find_row("library.osu.searching"), "osu! discovery timed out")

# Explicit opt-in only, on a Windows machine with both clients and a clean test profile.
func _real_osu() -> void:
	await _open("")
	_check(_catalog.Folders().is_empty(), "Use a fresh temporary profile")
	var started := Time.get_ticks_msec()
	await _picker()
	var found := Time.get_ticks_msec() - started
	var mount := _find_row("library.osu.all") as Button
	_check(mount != null and _find_row("osu!stable") != null and _find_row("osu!lazer") != null,
		"Expected both clients and a combined mount button")
	if not _errors:
		started = Time.get_ticks_msec()
		mount.pressed.emit()
		await _ready_list()
		_check(_catalog.ActiveSource() == "@all" and _catalog.Folders().size() >= 2 and _page._count > 0
			and not _page._chart.is_empty(), "No selectable songs from the combined mount")
		print("osu! discovery %d ms, mount to first selectable row %d ms, %d sources, %d rows, partial=%s" %
			[found, Time.get_ticks_msec() - started, _catalog.Folders().size(), _page._count, _catalog.LibraryPartial()])
		while (_page._count < 1000 or _page._busy()) and Time.get_ticks_msec() < _deadline and _catalog.LibraryPartial():
			await process_frame
		await _ready_list()
		print("osu! mount after %d ms, %d rows, %d charts, partial=%s" % [Time.get_ticks_msec() - started,
			_page._count, _catalog.LibrarySummary().charts, _catalog.LibraryPartial()])
		_check(_page._count > 1 and not _page._chart.is_empty(), "Further sources did not join the visible list")
	await _close()
	quit(1 if _errors else 0)

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if profile.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(profile + "/"):
		push_error("Set APPDATA and NEKO_ISOLATED_LIBRARY to the same temporary directory")
		quit(1)
		return
	_deadline = Time.get_ticks_msec() + 4000
	root.size = Vector2i(2560, 1440)
	if "--osu" in OS.get_cmdline_user_args():
		await _real_osu()
		return
	var stable := profile.path_join("library-%d-%d" % [OS.get_process_id(), Time.get_ticks_usec()])
	var directory := stable.path_join("Songs")
	_fixture(directory)
	FileAccess.open(stable.path_join("osu!.exe"), FileAccess.WRITE).close()
	await _open(directory)
	var totals: Dictionary = _catalog.LibrarySummary()
	_check(_page._count == 2 and totals.songs == 2 and totals.charts == 4 and totals.four == 2 and
		totals.seven == 2 and totals.packs == 1 and totals.get("dp", 0) == 0, "Catalog counts")
	_check(_page._group.count == 2 and _page.info.visible and not _page.summary.visible,
		"Opening Songs lists beatmap sets and their difficulties directly")
	_page.popups.group_changed.emit(3)
	await _ready_list()
	_check(_page._count == 0 and _page.carousel.get_node("Reset").caption == "select.return_songs",
		"An indexed directory does not count as an osu! collection")
	_page.carousel.get_node("Reset").pressed.emit()
	await _ready_list()
	_check(_page._count == 2 and _page.info.visible, "Return to songs from an empty collection list")
	await _picker()
	_check(_find_row("library.osu.live") != null, "Mounted stable source did not report live sync")
	var sheet := _page.get_node("LibraryPanel")
	var status: Label = sheet.get_node("Panel/Column/Status")
	_check(sheet.visible and status.visible and status.text.contains("4K") and status.text.contains("7K"),
		"Library panel did not show the indexed key counts")
	sheet.close()
	_page.bars.query.text = "blue"
	_page._filter()
	_page.bars.query.text = "waterfall 7k"
	_page.bars.query.text_changed.emit("waterfall 7k")
	await _ready_list()
	_check(_page._count == 1 and _page._chart.get("keys") == 7 and
		_page._chart.get("title") == "Waterfall", "Superseded query was displayed")
	var focus: String = _page._chart.get("identity", "")
	await _close()
	await _open("")
	_check(_page._count == 2 and _page._chart.get("identity") == focus and not focus.is_empty(),
		"Restored source or focused difficulty changed")
	while _catalog.LibraryChecking() and Time.get_ticks_msec() < _deadline:
		await process_frame
	_check(not _catalog.LibraryChecking() and not _catalog.LibraryChanged(), "Unchanged snapshot requested a reset")
	_page._browser.scan("@rebuild")
	await _ready_list()
	_check(_page._count == 2 and _page._chart.get("identity") == focus, "Manual refresh lost focus")
	var synced := _page.status.get_node("Catalog") as Control
	_check(synced.visible and synced.message.text == tr("library.synced") % [2, 4], "Manual refresh summary")
	var original := FileAccess.get_file_as_string(directory.path_join("blue_signal_4k.osu"))
	var stops := _preview.stops
	var started := Time.get_ticks_msec()
	var extra := FileAccess.open(directory.path_join("added.osu"), FileAccess.WRITE)
	extra.store_string(original.replace("Title:Blue Signal", "Title:Added"))
	extra.close()
	while _page._count != 3 and Time.get_ticks_msec() < _deadline:
		await process_frame
	_check(_page._count == 3 and _page._chart.get("identity") == focus and _page._chart.get("keys") == 7,
		"File notification did not update the list and restore the selected difficulty")
	_check(_preview.updates > 0 and _preview.stops == stops, "Live update forcibly stopped the preview")
	_check(synced.visible and synced.message.text == tr("library.synced") % [3, 5], "Live refresh summary")
	print("Stable file to updated list %d ms" % (Time.get_ticks_msec() - started))
	await _close()
	print("Library bridge, panel, fast typing, restart and live update checks: %d errors" % _errors)
	quit(1 if _errors else 0)
