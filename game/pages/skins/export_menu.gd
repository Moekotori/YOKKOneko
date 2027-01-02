extends "res://pages/skins/transfer_menu.gd"
## Choose the target before opening Save As. The dialog may remain open while
## the selection changes, so always send the original skin ID and key count.

signal requested(id: String, keys: int, path: String)
signal failed(reason: String)

const FORMATS := {
	"osk": "osu!mania",
	"qs": "Quaver",
	"zip": "Etterna / StepMania",
	"msp": "Malody V",
	"msz": "Malody 4.3.7",
}

@onready var save: FileDialog = $Save
var _info: Dictionary
var _keys := 0
var _id := ""
var _count := 0
var _extension := ""
var _picking := false

func _ready() -> void:
	super()
	var popup := get_popup()
	for ext: String in FORMATS:
		popup.add_item("%s    .%s" % [FORMATS[ext], ext])
	popup.id_pressed.connect(_choose)
	save.file_selected.connect(_selected, CONNECT_DEFERRED)
	save.canceled.connect(func() -> void: _picking = false)

func configure(info: Dictionary, keys: int) -> void:
	_info = info
	_keys = keys
	visible = keys in [4, 7] and not info.get("id", "").is_empty()
	_hint()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_hint()

func _hint() -> void:
	tooltip_text = tr("skins.export_hint") % _keys

func picking() -> bool:
	return _picking or get_popup().visible

func _choose(index: int) -> void:
	if disabled or _picking or not is_visible_in_tree():
		return
	_id = _info.id
	_count = _keys
	_extension = FORMATS.keys()[index]
	_picking = true
	save.title = tr("skins.export_title") % [_count, FORMATS[_extension]]
	save.filters = PackedStringArray(["*.%s ; %s" % [_extension, FORMATS[_extension]]])
	if save.current_file.is_empty():
		save.current_dir = OS.get_system_dir(OS.SYSTEM_DIR_DOWNLOADS)
	var stem := str(_info.name).validate_filename().strip_edges().left(112)
	save.current_file = "%s %dK.%s" % [stem if stem else "YOKKO", _count, _extension]
	save.popup_centered_ratio(0.72)

func _selected(path: String) -> void:
	if not _picking:
		return
	_picking = false
	if path.get_extension().is_empty():
		path += "." + _extension
		# This name wasn't covered by the dialog's overwrite prompt.
		if FileAccess.file_exists(path):
			failed.emit("issue.skin.export_exists")
			return
	if path.get_extension().to_lower() != _extension:
		failed.emit("issue.skin.export_format")
		return
	requested.emit(_id, _count, path)
