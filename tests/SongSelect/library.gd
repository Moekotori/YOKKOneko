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
	for row in _page.get_node("LibraryPanel/%Discovery").get_children():
		for item in row.get_children():
			if (item is Label or item is Button) and item.text == key:
				return item
	return null

func _click(tab: Control) -> void:
	for pressed in [true, false]:
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_LEFT
		click.position = tab.get_global_transform_with_canvas() * (tab.size * 0.5)
		click.pressed = pressed
		root.push_input(click, true)

func _escape() -> void:
	for pressed in [true, false]:
		var key := InputEventKey.new()
		key.keycode = KEY_ESCAPE
		key.pressed = pressed
		root.push_input(key, true)

func _picker() -> void:
	var header: Control = _page.bars.get_node("Header")
	var before := header.get_global_rect()
	_click(header.get_node("Library"))
	var sheet: Control = _page.get_node("LibraryPanel")
	_check(sheet.visible and header.get_global_rect() == before and is_equal_approx(sheet.global_position.y, before.end.y),
		"Library must start below the unchanged selection header")
	while _find_row("library.detecting") and Time.get_ticks_msec() < _deadline:
		await process_frame
	_check(not _find_row("library.detecting"), "Library discovery timed out")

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
	var sheet := _page.get_node("LibraryPanel")
	var detail := sheet.get_node("%Detail")
	while detail.get_node("%Charts").text == "—" and Time.get_ticks_msec() < _deadline:
		await process_frame
	var row := sheet.get_node("%Rows").get_child(0)
	_check(sheet.selected_index() == -1 and not row.selected and not detail.get_node("%Remove").visible and
		detail.get_node("%Title").text == tr("library.overview") and detail.get_node("%Charts").text == "4",
		"Management should start on all libraries without selecting a row")
	row.pressed.emit()
	_check(detail.get_node("%Status").text == "library.osu.live", "Mounted stable source did not report live sync")
	var keys: Label = detail.get_node("%Keys")
	_check(sheet.visible and sheet.get_node("%Rows").get_child_count() == 1 and
		detail.get_node("%Title").text == "osu!stable" and detail.get_node("%Songs").text == "2" and
		detail.get_node("%Charts").text == "4" and keys.text.contains("4K") and keys.text.contains("7K"),
		"Library panel did not show the indexed key counts")
	detail.get_node("%Remove").pressed.emit()
	_check(detail.get_node("%Question").visible, "Removal requires confirmation")
	_click(_page.bars.get_node("Header/Volume"))
	_check(_page.popups.sound_open() and sheet.visible, "Header mixer opens above management")
	_escape()
	_check(not _page.popups.visible and detail.get_node("%Question").visible, "Escape closes mixer first")
	_escape()
	_check(sheet.visible and not detail.get_node("%Question").visible, "Escape cancels removal")
	_click(_page.bars.get_node("Header/Library"))
	_check(not sheet.visible and _catalog.Folders().size() == 1, "Closing after cancellation preserves sources")
	_click(_page.bars.get_node("Header/Library"))
	_check(sheet.selected_index() == -1 and not detail.get_node("%Remove").visible, "Reopen resets source selection")
	_escape()
	_check(not sheet.visible, "Escape returns to selection after quick reopen")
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
	_check(_catalog.ActiveSource() == "@all" and _page._count == 2 and _page._chart.get("identity") == focus and not focus.is_empty(),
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
	var other := profile.path_join("extra-library")
	DirAccess.make_dir_recursive_absolute(other)
	var other_chart := original.replace("Title:Blue Signal", "Title:Other").replace(
		"[TimingPoints]", "[Events]\n0,0,\"cover.png\",0,0\n\n[TimingPoints]")
	var art := Image.create(96, 64, false, Image.FORMAT_RGB8)
	art.fill(Color.CORNFLOWER_BLUE)
	_check(art.save_png(other.path_join("cover.png")) == OK, "Temporary jacket")
	FileAccess.open(other.path_join("other.osu"), FileAccess.WRITE).store_string(other_chart)
	FileAccess.open(other.path_join("blue_signal.ogg"), FileAccess.WRITE).close()
	_page._browser.scan(other)
	await _ready_list()
	_check(_page._count == 1 and _catalog.Folders().size() == 2, "Explicit single source should remain available")
	_page.park()
	_catalog.Park()
	_page.enter("", {})
	await _ready_list()
	_check(_catalog.ActiveSource() == "@all" and _page._count == 4 and _page._chart.get("title") == "Other",
		"Re-entering Play should merge both sources while preserving the focused chart")
	_page.manage_library()
	sheet = _page.get_node("LibraryPanel")
	detail = sheet.get_node("%Detail")
	_check(sheet.selected_index() == -1 and detail.get_node("%Songs").text == "4",
		"Overview should use the merged library without selecting a source")
	var jacket: TextureRect = detail.get_node("%Jacket")
	while not jacket.texture and Time.get_ticks_msec() < _deadline:
		await process_frame
	_check(jacket.visible and jacket.texture and jacket.texture.get_size() == Vector2(96, 64)
		and not detail.get_node("%Fallback").visible and sheet.selected_index() == -1,
		"Overview should find the only available song jacket across both sources")
	detail.get_node("%Open").pressed.emit()
	_check(not jacket.texture, "Closing the overview releases its jacket")
	await _ready_list()
	_check(_catalog.ActiveSource() == "@all" and _page._count == 4, "Overview opens the combined list")
	await _close()
	print("Library bridge, panel, fast typing, restart and live update checks: %d errors" % _errors)
	quit(1 if _errors else 0)
