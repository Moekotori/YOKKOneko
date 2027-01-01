extends VBoxContainer

signal selected(index: int, rate: float)
const Names := preload("res://components/difficulty/pattern_names.gd")
const UI := preload("res://pages/song_select/palette.gd")
const REASONS := {"weak": "suggest.weak", "level": "suggest.level", "discover": "suggest.discover", "revisit": "suggest.revisit"}
var _sheet: Control
var _catalog: Node
var _current: int

func open(sheet: Control, catalog: Node, current: int, motion: bool) -> void:
	_sheet = sheet
	_catalog = catalog
	_current = current
	sheet.present("suggest.title", "suggest.hint", Vector2(1180, 748), motion)
	sheet.items.add_child(self)
	sheet.dismissed.connect(_dismiss, CONNECT_ONE_SHOT)
	$Source.Loaded.connect(_loaded)
	sheet.action("suggest.refresh", _refresh)
	_refresh()

func _dismiss() -> void:
	$Source.Cancel()
	queue_free()

func _refresh() -> void:
	for child in get_children():
		if child is HBoxContainer:
			remove_child(child)
			child.queue_free()
	$Wait.text = "…"
	$Wait.show()
	$Source.Read(_catalog, _current)

func _loaded(rows: Array, error: String) -> void:
	_sheet.fit_height(534 if rows.is_empty() else 280 + 78 * rows.size())
	$Wait.visible = rows.is_empty()
	$Wait.text = error
	for pick: Dictionary in rows:
		var line := HBoxContainer.new()
		line.add_theme_constant_override("separation", 20)
		line.custom_minimum_size.y = 66
		add_child(line)
		var reason: String = REASONS[pick.reason]
		var args := [Names.key(pick.pattern)] if pick.pattern else []
		var label: Label = _sheet.label(line, reason, UI.PINK if pick.pattern else UI.MUTED, 19, args)
		label.size_flags_horizontal = Control.SIZE_FILL
		label.custom_minimum_size.x = 235
		label.tooltip_text = label.text
		var info := VBoxContainer.new()
		info.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		line.add_child(info)
		var title: Label = _sheet.label(info, pick.title)
		title.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
		title.tooltip_text = pick.title
		var detail: Label = _sheet.label(info, pick.version, UI.MUTED, 17)
		detail.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
		detail.tooltip_text = pick.version
		if pick.accuracy >= 0:
			var score: Label = _sheet.label(line, "suggest.last", UI.MUTED, 17, [_rate(pick.previous), pick.accuracy])
			score.custom_minimum_size.x = 232
			score.size_flags_horizontal = Control.SIZE_FILL
		var apply: Button = _sheet.button(line, "suggest.choose", _pick.bind(pick), true, [_rate(pick.rate)])
		apply.custom_minimum_size.x = 182

func _rate(rate: float) -> String:
	return String.num(rate, 5).pad_decimals(2)

func _pick(pick: Dictionary) -> void:
	if not $Source.Valid(_catalog):
		_sheet.status("goals.missing")
		return
	_sheet.close()
	selected.emit(pick.index, pick.rate)
