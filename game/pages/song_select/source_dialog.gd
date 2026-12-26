extends FileDialog

signal folder_selected(path: String, add: bool)
var _adding_folder := false

func _ready() -> void:
	dir_selected.connect(func(path: String) -> void: folder_selected.emit(path, _adding_folder))

func choose(source: int) -> void:
	_adding_folder = source == 6
	var folder := source == 1 or _adding_folder
	file_mode = FileDialog.FILE_MODE_OPEN_DIR if folder else FileDialog.FILE_MODE_OPEN_FILE
	filters = PackedStringArray() if folder else PackedStringArray([
		"*.osu,*.osz,*.osb,*.mc,*.mcz,*.qua,*.qp,*.sm,*.ssc,*.bms,*.bme,*.bml,*.bmson,*.smzip,*.zip,client.realm,client_*.realm,storage.ini,osu!.db,collection.db,osu!.exe ; osu!mania / Malody / Quaver / Etterna / BMS",
		"*.osu,*.osz,*.osb,client.realm,client_*.realm,storage.ini,osu!.db,collection.db,osu!.exe ; osu!mania",
		"*.mc,*.mcz ; Malody Key",
		"*.qua,*.qp ; Quaver",
		"*.bms,*.bme,*.bml,*.bmson,*.zip ; BMS",
		"*.sm,*.ssc,*.smzip,*.zip ; Etterna / StepMania"
	])
	title = tr("select.browse") if folder else tr("select.file")
	if source == 3:
		filters = PackedStringArray(["*.osr,*.mr,*.qr,S*z,*.gz,*.ettr ; osu!mania / Malody / Quaver / Etterna",
			"*.osr ; osu!mania", "*.mr ; Malody Key", "*.qr ; Quaver", "S*,*.gz,*.ettr ; Etterna InputData"])
		title = tr("select.replay")
	popup_centered()
