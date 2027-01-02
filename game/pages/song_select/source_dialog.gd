extends FileDialog

const ARCHIVES := "*.zip,*.rar,*.7z,*.7z.???,*.zip.???,*.rar.???,*.001,*.0??,*.r??,*.z??"

signal folder_selected(path: String, add: bool)
signal replays_selected(paths: PackedStringArray)
var _adding_folder := false
var _replay_folder := false

func _ready() -> void:
	files_selected.connect(replays_selected.emit)
	dir_selected.connect(func(path: String) -> void:
		if _replay_folder:
			replays_selected.emit(PackedStringArray([path]))
		else:
			folder_selected.emit(path, _adding_folder)
	)

func choose_replays(folder: bool) -> void:
	_replay_folder = folder
	_adding_folder = false
	file_mode = FileDialog.FILE_MODE_OPEN_DIR if folder else FileDialog.FILE_MODE_OPEN_FILES
	title = tr("replays.folder" if folder else "select.replay")
	filters = PackedStringArray() if folder else PackedStringArray([
		"*.osr,*.mr,*.qr,S*,*.gz,*.ettr,*.brd,*.ynr,*.ykr,client.realm,client_*.realm ; osu!mania / Malody / Quaver / Etterna / beatoraja / YOKKO",
		"*.osr,client.realm,client_*.realm ; osu!mania", "*.mr ; Malody Key", "*.qr ; Quaver",
		"S*,*.gz,*.ettr ; Etterna InputData", "*.brd ; beatoraja", "*.ynr,*.ykr ; YOKKO"
	])
	popup_centered()

func choose(source: int) -> void:
	_replay_folder = false
	_adding_folder = source == 6
	var folder := source == 1 or _adding_folder
	file_mode = FileDialog.FILE_MODE_OPEN_DIR if folder else FileDialog.FILE_MODE_OPEN_FILE
	filters = PackedStringArray() if folder else PackedStringArray([
		"*.osu,*.osz,*.osb,*.mc,*.mcz,*.qua,*.qp,*.sm,*.ssc,*.bms,*.bme,*.bml,*.bmson,*.pms,*.pt,*.bytes,*.ojn,*.smzip," + ARCHIVES + ",client.realm,client_*.realm,storage.ini,osu!.db,collection.db,osu!.exe ; osu!mania / Malody / Quaver / Etterna / BMS / PMS / DJMAX / O2Jam",
		"*.osu,*.osz,*.osb," + ARCHIVES + ",client.realm,client_*.realm,storage.ini,osu!.db,collection.db,osu!.exe ; osu!mania",
		"*.mc,*.mcz," + ARCHIVES + " ; Malody Key",
		"*.qua,*.qp," + ARCHIVES + " ; Quaver",
		"*.pt,*.bytes," + ARCHIVES + " ; DJMAX",
		"*.ojn," + ARCHIVES + " ; O2Jam",
		"*.bms,*.bme,*.bml,*.bmson,*.pms," + ARCHIVES + " ; BMS / PMS",
		"*.sm,*.ssc,*.smzip," + ARCHIVES + " ; Etterna / StepMania"
	])
	title = tr("select.browse") if folder else tr("select.file")
	popup_centered()
