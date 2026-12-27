extends Node
## Mount changes are consumed only while the selection is stable.
signal scan_requested(path: String, add: bool)
signal osu_requested(paths: PackedStringArray)
signal add_requested
signal download_requested
const UI := preload("res://pages/song_select/palette.gd")
var _catalog: Node
var _panel: Control

func bind(catalog: Node, panel: Control) -> void:
	_catalog = catalog
	_panel = panel
	_catalog.Scanned.connect(_scanned)
	$OsuLocations.Found.connect(_found)
	_panel.dismissed.connect($OsuLocations.Cancel)

func _scanned(_message: String) -> void:
	if _panel.visible:
		_discover()

func open(motion: bool) -> void:
	_panel.present("library.title", "library.hint", Vector2(1060,704), motion)
	_panel.action("library.add", _add, true)
	_panel.action("download.title", _downloads)
	_panel.action("library.all", _open.bind("@all"))
	_panel.action("library.refresh", _open.bind("@rebuild"))
	_discover()

func _discover() -> void:
	_rows([], true)
	$OsuLocations.Find(_catalog.Folders())

func _found(locations: Array) -> void:
	if _panel.visible:
		_rows(locations, false)

func _rows(locations: Array, searching: bool) -> void:
	_panel.clear_rows()
	var summary: Dictionary = _catalog.LibrarySummary()
	var extra := PackedStringArray()
	var widths := {"five": 5, "six": 6, "eight": 8, "nine": 9, "ten": 10}
	for key in widths:
		if summary.get(key, 0):
			extra.append("%dK × %d" % [widths[key], summary[key]])
	if summary.get("dp", 0):
		extra.append("DP × %d" % summary.dp)
	_panel.status("library.summary", [summary.songs, summary.charts, summary.four, summary.seven], "   ·   ".join(extra))
	var sources: PackedStringArray = _catalog.Folders()
	var current: String = _catalog.ActiveSource()
	var linked := {}
	var available: Array[Dictionary] = []
	for location: Dictionary in locations:
		if location.index >= 0:
			linked[location.index] = location.name
		else:
			available.append(location)
	if searching:
		_panel.label(_panel.row(), "library.osu.searching", UI.MUTED, 20)
	elif not available.is_empty():
		_available(available)
	elif sources.is_empty():
		_panel.label(_panel.row(), "library.empty")
	if not sources.is_empty():
		_panel.label(_panel.row(), "library.mounted", UI.MUTED, 20)
	for i in sources.size():
		var line: HBoxContainer = _panel.row()
		var path := sources[i]
		var caption := path
		if linked.has(i):
			caption = "%s    ·    %s" % [linked[i], path]
		var item: Button = _panel.button(line, caption, _open.bind(path), path == current or current == "@all")
		item.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
		item.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		item.clip_text = true
		item.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		item.alignment = HORIZONTAL_ALIGNMENT_LEFT
		item.tooltip_text = path
		if linked.has(i):
			var watching: bool = _catalog.WatchingSource(path)
			var note: Label = _panel.label(line, "library.osu.live" if watching else "library.osu.readonly",
				UI.PINK if watching else UI.MUTED, 18)
			note.size_flags_horizontal = Control.SIZE_SHRINK_END
			note.text_overrun_behavior = TextServer.OVERRUN_NO_TRIMMING
		_panel.button(line, "library.remove", _remove.bind(i))

func _available(locations: Array[Dictionary]) -> void:
	var header: HBoxContainer = _panel.row()
	_panel.label(header, "library.osu.found", UI.MUTED, 20)
	var paths := PackedStringArray()
	for entry: Dictionary in locations:
		paths.append(entry.path)
		var line: HBoxContainer = _panel.row()
		var title: Label = _panel.label(line, entry.name, UI.LIGHT, 23)
		title.custom_minimum_size.x = 145
		title.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
		var folder: Label = _panel.label(line, entry.target, UI.MUTED, 19)
		folder.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
		folder.tooltip_text = entry.target
		folder.mouse_filter = Control.MOUSE_FILTER_PASS
		_panel.button(line, "library.osu.mount", _mount.bind(PackedStringArray([entry.path])), true)
	if paths.size() > 1:
		_panel.button(header, "library.osu.all", _mount.bind(paths), true)

func _mount(paths: PackedStringArray) -> void:
	_panel.close()
	osu_requested.emit(paths)

func _remove(index: int) -> void:
	_catalog.RemoveFolder(index)
	_open("@restore")

func _open(path: String) -> void:
	_panel.close()
	scan_requested.emit(path, false)

func _add() -> void:
	_panel.close()
	add_requested.emit()

func _downloads() -> void:
	_panel.close()
	download_requested.emit()
