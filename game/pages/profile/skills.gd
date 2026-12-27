extends RefCounted

const UI := preload("res://pages/song_select/palette.gd")
const Spark := preload("res://pages/profile/skill_line.gd")
const PatternNames := preload("res://components/difficulty/pattern_names.gd")
const UP := Color("70e5cf")

class SkillRow extends HBoxContainer:
	var latest := ""

	func _get_tooltip(_position: Vector2) -> String:
		return tr("skills.latest") % latest if latest else ""

static func present(sheet: Control, data: Dictionary, keys: int, filter := Callable()) -> void:
	var rows: Array = data.skills4 if keys == 4 else data.skills7
	sheet.present("skills.open", "skills.method", Vector2(1170, 878), false)
	sheet.heading.display("%dK    /    %s", [keys, &"skills.open"])
	sheet.note.display("skills.method", [data.star_system])
	if rows.is_empty():
		sheet.status("skills.empty")
		return
	var head: HBoxContainer = sheet.row()
	_cell(sheet, head, "skills.pattern", 225, UI.MUTED, 19)
	_cell(sheet, head, "skills.samples", 196, UI.MUTED, 19)
	_cell(sheet, head, "skills.accuracy", 140, UI.MUTED, 19)
	_cell(sheet, head, "skills.rating", 118, UI.MUTED, 19)
	sheet.label(head, "skills.growth", UI.MUTED, 19)
	if filter.is_valid():
		_cell(sheet, head, "skills.find", 106, UI.MUTED, 19)
	for item: Dictionary in rows:
		var row := SkillRow.new()
		row.latest = item.latest
		sheet.row(row)
		var ink := UI.LIGHT
		var name := PatternNames.key(item.name)
		if item.highlight != 0:
			ink = UP if item.highlight > 0 else UI.PINK
			_cell(sheet, row, "%s  ·  %s", 225, ink, 20, [name, &"skills.strong" if item.highlight > 0 else &"skills.weak"])
		else:
			_cell(sheet, row, name, 225, ink, 20)
		_cell(sheet, row, "skills.count", 196, UI.MUTED, 19, [item.plays, item.charts])
		_cell(sheet, row, "%.2f%%" % item.accuracy, 140, UI.LIGHT)
		_cell(sheet, row, "%.2f" % item.rating, 118, ink, 25)
		var graph := Spark.new()
		graph.values = item.trend
		graph.ink = ink if item.highlight != 0 else Color("9cb9f3")
		row.add_child(graph)
		if filter.is_valid():
			var find: Button = sheet.button(row, "skills.find", filter.bind(item.name, keys), item.highlight < 0)
			find.custom_minimum_size.x = 106
			find.add_theme_font_size_override("font_size", 18)
	sheet.paragraph(sheet.items, "skills.explain")

static func _cell(sheet: Control, row: Control, text: String, width: float, ink: Color, px := 22, fields: Array = []) -> void:
	var label: Label = sheet.label(row, text, ink, px, fields)
	label.size_flags_horizontal = Control.SIZE_FILL
	label.custom_minimum_size.x = width
