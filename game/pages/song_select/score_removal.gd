extends RefCounted
## Keep the confirmation bound to its original record until the sheet closes.

signal confirmed(index: int, row: Dictionary)
const UI := preload("res://pages/song_select/palette.gd")
var _sheet: Control

func ask(sheet: Control, chart: Dictionary, row: Dictionary, player: String, motion: bool) -> void:
	_sheet = sheet
	sheet.present("select.delete_question", "select.delete_hint", Vector2(700, 390), motion)
	sheet.dismissed.connect(func() -> void: _sheet = null, CONNECT_ONE_SHOT)
	sheet.label(sheet.row(), chart.title + "  ·  " + chart.version)
	var fields := PackedStringArray()
	if row.has("file") and not row.local:
		player = row.player if row.player else row.name
	if row.score >= 0:
		fields.append(str(row.score))
	if row.played > 0:
		var local: int = row.played + Time.get_time_zone_from_system().bias * 60
		fields.append(Time.get_datetime_string_from_unix_time(local, true))
	if player:
		fields.append(player)
	sheet.label(sheet.row(), "   ·   ".join(fields), UI.MUTED, 19)
	var cancel: Button = sheet.action("common.cancel", sheet.close)
	var remove: Button = sheet.action("select.delete_record", _confirm.bind(chart.index, row), true)
	cancel.custom_minimum_size.x = 145
	remove.custom_minimum_size.x = 165
	cancel.grab_focus()

func cancel() -> void:
	if _sheet:
		_sheet.close()

func _confirm(index: int, row: Dictionary) -> void:
	if _sheet:
		_sheet.close()
		confirmed.emit(index, row)
