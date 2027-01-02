extends "res://pages/skins/transfer_menu.gd"

signal file_requested
signal folder_requested
signal local_requested

@export var package_icon: Texture2D
@export var folder_icon: Texture2D
@export var local_icon: Texture2D

enum Source { PACKAGE, FOLDER, LOCAL }

func _ready() -> void:
	super()
	get_popup().id_pressed.connect(_choose)

func configure(local: bool, malody: bool) -> void:
	var popup := get_popup()
	popup.clear()
	tooltip_text = "skins.drop_pc" if malody else "skins.drop"
	popup.add_icon_item(package_icon, "skins.package", Source.PACKAGE)
	popup.add_icon_item(folder_icon, "skins.folder", Source.FOLDER)
	if local:
		popup.add_icon_item(local_icon, "skins.local", Source.LOCAL)
	for index in popup.item_count:
		popup.set_item_icon_max_width(index, 21)
	_update_hints()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_update_hints()

func _update_hints() -> void:
	var popup := get_popup()
	if popup.item_count > Source.PACKAGE:
		popup.set_item_tooltip(Source.PACKAGE, tr(tooltip_text))
	if popup.item_count > Source.LOCAL:
		popup.set_item_tooltip(Source.LOCAL, tr("skins.local_hint"))

func _choose(source: int) -> void:
	if disabled:
		return
	match source:
		Source.PACKAGE: file_requested.emit()
		Source.FOLDER: folder_requested.emit()
		Source.LOCAL: local_requested.emit()
