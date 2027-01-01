extends RefCounted
## The same seven axes in the round report and in the local player profile.
const UI := preload("res://pages/song_select/palette.gd")
const Names := preload("res://components/difficulty/pattern_names.gd")
const AQUA := Color("7ce2da")

class Meter extends Control:
	var ratio: float
	var ink: Color

	func _draw() -> void:
		var start := Vector2(5, size.y * 0.5)
		var end := Vector2(size.x - 5, start.y)
		draw_line(start, end, Color("ffffff18"), 8)
		var tip := start.lerp(end, ratio)
		draw_line(start, tip, ink, 8)
		draw_circle(tip, 4, ink, true, -1, true)

static func round_score(sheet: Control, result: Dictionary) -> void:
	var scores: PackedFloat32Array = result.ssr
	var keys: int = result.ssr_keys
	var names := Names.axes(keys)
	var rows: Array[Dictionary] = []
	for i in names.size():
		rows.append({"name": names[i], "value": scores[i + 1]})
	sheet.present("rating.round", "rating.score_hint", Vector2(890, 810), false)
	sheet.heading.display("%dK    /    %s     %.2f", [keys, &"rating.round", scores[0]])
	_table(sheet, rows, keys, false, Callable())
	if keys == 7:
		sheet.paragraph(sheet.items, "rating.seven")

static func player(sheet: Control, rating: Dictionary, keys: int, find: Callable) -> void:
	sheet.present("rating.title", "rating.summary", Vector2(1200, 954), false)
	sheet.heading.display("%dK    /    %s     %.2f", [keys, &"rating.title", rating.overall])
	sheet.note.display("rating.summary", [rating.plays, rating.charts])
	_table(sheet, rating.rows, keys, true, find)
	sheet.paragraph(sheet.items, "rating.method")
	if keys == 7:
		sheet.paragraph(sheet.items, "rating.seven")

static func _table(sheet: Control, rows: Array, keys: int, player_view: bool, find: Callable) -> void:
	var peak := 0.0
	for skill: Dictionary in rows:
		peak = maxf(peak, skill.value)
	var head: HBoxContainer = sheet.row()
	_cell(sheet, head, "skills.pattern", 156)
	_cell(sheet, head, "Rating" if player_view else "SSR", 96)
	sheet.label(head, "", UI.MUTED, 18)
	if player_view:
		_cell(sheet, head, "rating.best", 108)
		var title: Label = sheet.label(head, "rating.song", UI.MUTED, 19)
		title.size_flags_stretch_ratio = 1.6
		if find.is_valid():
			_cell(sheet, head, "", 100)
	for item: Dictionary in rows:
		var row: HBoxContainer = sheet.row()
		var ink := AQUA if item.value < peak else UI.PINK
		_cell(sheet, row, Names.key(item.name), 156, UI.LIGHT, 21)
		_cell(sheet, row, "%.2f" % item.value, 96, ink, 26)
		var meter := Meter.new()
		meter.ratio = item.value / maxf(peak, 0.01)
		meter.ink = ink
		meter.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		row.add_child(meter)
		if player_view:
			_cell(sheet, row, "%.2f" % item.peak, 108, UI.LIGHT, 22)
			var best: Label = sheet.label(row, "%s", UI.LIGHT, 20, [item.title])
			best.size_flags_stretch_ratio = 1.6
			best.tooltip_text = "%s   ·   %.2f%%" % [item.title, item.accuracy]
			best.mouse_filter = Control.MOUSE_FILTER_PASS
			if find.is_valid():
				var button: Button = sheet.button(row, "skills.find", find.bind(item.name, keys))
				button.custom_minimum_size.x = 100
				button.add_theme_font_size_override("font_size", 19)

static func _cell(sheet: Control, parent: Control, caption: String, width: float, ink := UI.MUTED, px := 19) -> void:
	var label: Label = sheet.label(parent, caption, ink, px)
	label.size_flags_horizontal = Control.SIZE_FILL
	label.custom_minimum_size.x = width
