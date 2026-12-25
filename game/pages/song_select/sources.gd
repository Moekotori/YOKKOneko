extends Node
## Mount changes are consumed only while the selection is stable.
signal scan_requested(path: String, add: bool)
signal add_requested
signal download_requested
var _catalog: Node
var _panel: Control

func bind(catalog: Node, panel: Control) -> void:
	_catalog = catalog
	_panel = panel

func open(motion: bool) -> void:
	_panel.present("library.title", "library.hint", Vector2(1060,704), motion)
	_panel.action("library.add", _add, true)
	_panel.action("download.title", _downloads)
	_panel.action("library.all", _open.bind("@all"))
	_panel.action("library.refresh", _open.bind("@restore"))
	_rows()

func _rows() -> void:
	_panel.clear_rows()
	var sources: PackedStringArray = _catalog.Folders()
	var current: String = _catalog.ActiveSource()
	if sources.is_empty():
		_panel.label(_panel.row(), "library.empty")
	for i in sources.size():
		var line: HBoxContainer = _panel.row()
		var path := sources[i]
		var item: Button = _panel.button(line, path, _open.bind(path), path == current or current == "@all")
		item.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
		item.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		item.clip_text = true
		item.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		item.alignment = HORIZONTAL_ALIGNMENT_LEFT
		item.tooltip_text = path
		_panel.button(line, "library.remove", _remove.bind(i))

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
