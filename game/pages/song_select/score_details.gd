extends RefCounted
## Secondary actions and the original values supplied by the recorder.
signal copy_mods(preset: String)
signal rival_requested(index: int, path: String)
const UI := preload("res://pages/song_select/palette.gd")
const Export := preload("res://components/replay_export.gd")
var _sheet: Control

func _init(sheet: Control) -> void:
	_sheet = sheet

func _copy(preset: String) -> void:
	_sheet.close()
	copy_mods.emit(preset)

func present(row: Dictionary, title: String, motion: bool, index: int, catalog: Node) -> void:
	_sheet.present("select.score_actions", "replays.tip" if row.has("file") else "", Vector2(800, 540), motion)
	_sheet.label(_sheet.row(), title)
	if row.played > 0:
		var local: int = row.played + Time.get_time_zone_from_system().bias * 60
		_sheet.label(_sheet.row(), Time.get_datetime_string_from_unix_time(local, true))
	if row.get("o2_score", -1) >= 0:
		_sheet.label(_sheet.row(), "O2Jam    %d" % row.o2_score)
	if row.has("file"):
		_recording(row, index, catalog)
		return
	_sheet.label(_sheet.row(), "%s     %d     %.2f%%     %d×" % [row.grade, row.score, row.accuracy, row.combo])
	var rating := UI.score_rating(row)
	_sheet.label(_sheet.row(), "%s   %s%s    ·    %s" % [row.get("star_system", ""), UI.rating_text(rating),
		" ★" if rating.unit == "star" else "", row.get("judgement", "YOKKO")])
	if row.mods:
		_sheet.label(_sheet.row(), row.mods)
	if row.get("preset", ""):
		_sheet.action("take.mods", _copy.bind(row.preset))
	if row.get("replay", ""):
		Export.add(_sheet, row.replay)

func _recording(row: Dictionary, index: int, catalog: Node) -> void:
	var player: String = row.player if row.player else row.name
	_sheet.label(_sheet.row(), "%s    ·    %s" % [row.game, player])
	var fields := PackedStringArray()
	if row.score >= 0:
		fields.append(str(row.score))
	if row.combo >= 0:
		fields.append(tr("replays.combo") % row.combo)
	if row.mods:
		fields.append(row.mods)
	if not fields.is_empty():
		_sheet.label(_sheet.row(), "    ·    ".join(fields))
	if row.get("failed", false):
		_sheet.label(_sheet.row(), "take.partial", UI.PINK)
	if catalog:
		Export.recording(_sheet, catalog, index, row.file, _copy)
	if not row.local and not row.get("failed", false):
		var button: Button = _sheet.action("race.selected" if row.rival else "race.choose", func() -> void:
			_sheet.close()
			rival_requested.emit(index, row.file))
		button.tooltip_text = "race.hint"
