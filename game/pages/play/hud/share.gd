extends MenuButton
## Only the draft changes. Apply and undo stay in the existing editor.
signal transferred(status: String, success: bool)

const Pack := preload("res://app/hud_pack.gd")
const Profiles := preload("res://app/hud_profiles.gd")
const Draft := preload("res://pages/play/hud/draft.gd")
const Menu := preload("res://components/dropdown/menu.gd")
var _draft: Draft
var _pictures: RefCounted
var _widget := ""
var _picking := false

func _ready() -> void:
	Menu.attach(self, get_popup())
	get_popup().add_item("hud.import", 0)
	get_popup().add_separator()
	get_popup().add_item("hud.export", 1)
	get_popup().add_item("hud.export_item", 2)
	about_to_popup.connect(_options)
	get_popup().id_pressed.connect(_choose)
	$File.file_selected.connect(_selected)
	$File.canceled.connect(func() -> void: _picking = false)

func bind(draft: Draft, profiles: Profiles) -> void:
	_draft = draft
	_pictures = profiles.pictures

func _options() -> void:
	_draft.finish()
	get_popup().set_item_disabled(get_popup().get_item_index(2), _draft.selected == Profiles.AREA)

func picking() -> bool:
	return _picking or get_popup().visible

func _choose(id: int) -> void:
	_widget = _draft.selected if id == 2 else ""
	_picking = true
	$File.file_mode = FileDialog.FILE_MODE_OPEN_FILE if id == 0 else FileDialog.FILE_MODE_SAVE_FILE
	$File.title = "hud.import" if id == 0 else "hud.export"
	$File.current_file = "" if id == 0 else "YOKKO-" + (_widget if _widget else "HUD") + ".ynhud"
	$File.popup_centered_ratio(.7)

func _selected(path: String) -> void:
	_picking = false
	if $File.file_mode == FileDialog.FILE_MODE_SAVE_FILE:
		if path.get_extension().to_lower() != "ynhud":
			path += ".ynhud"
			if FileAccess.file_exists(path):
				transferred.emit("hud.export_error", false)
				return
		var written := Pack.write(path, _draft.current, _widget)
		transferred.emit("hud.exported" if written else "hud.export_error", written)
		return
	var pack := Pack.read(path, _pictures)
	if not pack:
		transferred.emit("hud.import_error", false)
	elif not _draft.import_pack(pack):
		transferred.emit("hud.import_full", false)
	else:
		transferred.emit("hud.imported", true)
