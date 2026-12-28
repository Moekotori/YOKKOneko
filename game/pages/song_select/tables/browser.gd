extends Node
## One table at a time. Only the current page crosses the language boundary.
signal selected(index: int)

const UI := preload("res://pages/song_select/palette.gd")
const FormattedLabel := preload("res://components/formatted_label.gd")
const Choice := preload("res://components/dropdown/field.tscn")
const PAGE := 7
var _sheet: Control
var _catalog: Node
var _source := 0
var _level := 0
var _missing := false
var _offset := 0
var _levels: OptionButton
var _summary: FormattedLabel
var _filter: Button
const Reveal := preload("res://components/motion/reveal.gd")
var _songs: VBoxContainer
var _songs_in: Reveal
var _before: Button
var _after: Button
var _pages: Label
var _choices: Array[Button] = []

func _ready() -> void:
	$Source.ReadyTable.connect(_loaded)
	$Browse.file_selected.connect(_import_file)

func open(sheet: Control, catalog: Node, motion: bool) -> void:
	_sheet = sheet
	_catalog = catalog
	sheet.present("tables.title", "tables.hint", Vector2(1060, 866), motion)
	sheet.dismissed.connect(_closed, CONNECT_ONE_SHOT)
	var choices := HFlowContainer.new()
	choices.add_theme_constant_override("h_separation", 12)
	sheet.items.add_child(choices)
	var primary: Button = sheet.button(choices, "tables.genocide", _load.bind(1))
	var secondary: Button = sheet.button(choices, "tables.second", _load.bind(2))
	sheet.button(choices, "tables.load", $Browse.popup_centered)
	var local: Button = sheet.button(choices, "tables.last", _load.bind(0))
	_choices = [local, primary, secondary]
	_summary = sheet.paragraph(sheet.items, "tables.choose", UI.MUTED, 21)
	_summary.name = "TableSummary"
	var line: HBoxContainer = sheet.row()
	_levels = Choice.instantiate()
	_levels.name = "Levels"
	_levels.fit_to_longest_item = false
	_levels.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_levels.item_selected.connect(_choose)
	line.add_child(_levels)
	_filter = sheet.button(line, "tables.only_missing", _toggle)
	_songs = VBoxContainer.new()
	_songs_in = Reveal.new(_songs)
	_songs.name = "Songs"
	_songs.add_theme_constant_override("separation", 6)
	sheet.items.add_child(_songs)
	_before = sheet.action("tables.back", _turn.bind(-1))
	_pages = sheet.label(sheet.actions, "", UI.MUTED, 20)
	_pages.custom_minimum_size.x = 100
	_pages.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_after = sheet.action("tables.next", _turn.bind(1))
	_clear()

func _clear() -> void:
	_levels.clear()
	_levels.get_parent().hide()
	_before.hide()
	_after.hide()
	_pages.hide()
	_clear_songs()
	_missing = false
	_filter.text = "tables.only_missing"
	_sheet.status("")

func _clear_songs() -> void:
	for child in _songs.get_children():
		_songs.remove_child(child)
		child.queue_free()

func _import_file(path: String) -> void:
	if _sheet:
		_load(0, path)

func _load(source: int, path := "", refresh := false) -> void:
	_clear()
	_source = source
	for i in _choices.size():
		_choices[i].remove_theme_color_override("font_color")
	_summary.mirror_tooltip = false
	_summary.tooltip_text = ""
	_summary.display("tables.loading")
	$Source.OpenTable(_catalog, source, path, refresh)

func _refresh() -> void:
	_load(_source, "", true)

func _loaded(data: Dictionary, error: String) -> void:
	if not _sheet:
		return
	if not error.is_empty():
		_summary.display(error)
		if _source:
			_sheet.button(_songs, "tables.refresh", _refresh)
		return
	_choices[_source].add_theme_color_override("font_color", UI.PINK)
	_summary.mirror_tooltip = true
	_summary.display("tables.summary", [data.name, data.total, data.missing])
	for title in data.levels:
		_levels.add_item(title)
	_levels.get_parent().show()
	_choose(0)

func _choose(level: int) -> void:
	_level = level
	_offset = 0
	_list()

func _toggle() -> void:
	_missing = not _missing
	_filter.text = "tables.all" if _missing else "tables.only_missing"
	_choose(_level)

func _turn(direction: int) -> void:
	_offset = maxi(0, _offset + direction * PAGE)
	_list()

func _list() -> void:
	_clear_songs()
	var data: Dictionary = $Source.ReadPage(_level, _missing, _offset, PAGE)
	if data.is_empty():
		return
	_songs_in.play(0.40, 0.145)
	var line := HBoxContainer.new()
	_songs.add_child(line)
	_sheet.label(line, "tables.level", UI.MUTED, 20, [data.total - data.missing, data.missing])
	if _source:
		_sheet.button(line, "tables.refresh", _refresh)
	for entry in data.rows:
		var row := HBoxContainer.new()
		row.custom_minimum_size.y = 54
		row.add_theme_constant_override("separation", 12)
		_songs.add_child(row)
		var title: Label = _sheet.label(row, entry.title)
		title.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
		title.size_flags_stretch_ratio = 2.4
		var artist: Label = _sheet.label(row, entry.artist, UI.MUTED, 19)
		artist.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
		title.tooltip_text = entry.title + "  ·  " + entry.artist
		title.mouse_filter = Control.MOUSE_FILTER_PASS
		if entry.index >= 0:
			var go: Button = _sheet.button(row, "tables.go", _jump.bind(entry.index), true)
			go.custom_minimum_size.x = 124
		else:
			var absent: Label = _sheet.label(row, "tables.missing", UI.MUTED, 20)
			absent.custom_minimum_size.x = 124
			absent.size_flags_horizontal = Control.SIZE_SHRINK_END
			absent.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	if not data.size:
		_sheet.label(_songs, "tables.complete", UI.PINK)
	_before.visible = data.size > PAGE
	_pages.visible = _before.visible
	_after.visible = _before.visible
	_before.disabled = _offset == 0
	_after.disabled = _offset + PAGE >= data.size
	_pages.text = "%d / %d" % [1 + floori(float(_offset) / PAGE), ceili(float(data.size) / PAGE)]

func _jump(index: int) -> void:
	if not $Source.IsCurrent(_catalog):
		_load(_source)
		return
	_sheet.close()
	selected.emit(index)

func _closed() -> void:
	$Source.CloseTable()
	_choices.clear()
	_sheet.clear_rows()
	_sheet = null
	_catalog = null
