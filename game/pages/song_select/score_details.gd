extends RefCounted
## Replay and mod actions available in the score menu.
signal copy_mods(preset: String)
signal rival_requested(index: int, path: String)
const Export := preload("res://components/replay_export.gd")
var _sheet: Control

func _init(sheet: Control) -> void:
	_sheet = sheet

func _copy(preset: String) -> void:
	_sheet.close()
	copy_mods.emit(preset)

func add_actions(row: Dictionary, index: int, catalog: Node, tuning: Export.Tuning) -> void:
	var exporter := Export.new(catalog, index, tuning)
	if not row.has("file"):
		if row.get("preset", ""):
			_sheet.action("take.mods", _copy.bind(row.preset))
		if row.get("replay", ""):
			exporter.add(_sheet, row.replay)
		return
	if catalog:
		exporter.recording(_sheet, row.file, _copy)
	if not row.local and not row.get("failed", false):
		var button: Button = _sheet.action("race.selected" if row.rival else "race.choose", func() -> void:
			_sheet.close()
			rival_requested.emit(index, row.file))
		button.tooltip_text = "race.hint"
