extends "res://pages/skins/picker.gd"

const IssueText := preload("res://components/issue_text.gd")

@onready var library := $Library
@onready var configurations: ItemList = %Configurations
var _package := ""
var _stored: Dictionary = {}
var _variants: PackedStringArray
var _notice := ""
var _notice_fields: Array = []
var _import_errors: PackedStringArray
var _importing := false
var _load_error := ""
var _saving := false
var _keys := 4
var _return_to_list := false
var _origin: Control

func _ready() -> void:
	super()
	direction.changed.connect(_commit_direction)
	skin_speed.changed.connect(_commit_speed)
	library.Loaded.connect(_loaded)
	library.Finished.connect(_finished)
	library.ConfigurationsFound.connect(_offer)
	library.LocalImported.connect(_local_imported)
	if library.CanExportSkin():
		%Export.requested.connect(_export_skin)
		%Export.failed.connect(_finished)
		library.Exported.connect(_exported)
		var filters: PackedStringArray = $Package.filters
		filters[0] = "*.msz,*.msp," + filters[0] + " / Malody"
		filters.append("*.msz,*.msp ; Malody / Malody V")
		$Package.filters = filters
	%Import.configure(library.CanImportLocal(), library.CanExportSkin())
	%Import.local_requested.connect(_import_local)
	configurations.item_activated.connect(_install)
	%Install.pressed.connect(_install)
	%Cancel.pressed.connect(_cancel_offer)
	%Close.pressed.connect(_close)
	%Four.pressed.connect(_mode.bind(4))
	%Seven.pressed.connect(_mode.bind(7))
	%Bms.pressed.connect(_mode.bind(0))
	display.adjusted.connect($SaveDelay.start)
	%Import.file_requested.connect(_browse.bind($Package, "skins.package"))
	%Import.folder_requested.connect(_browse.bind($Directory, "skins.directory"))
	$Package.file_selected.connect(import_skin, CONNECT_DEFERRED)
	$Directory.dir_selected.connect(import_skin, CONNECT_DEFERRED)
	%Remove.pressed.connect(_confirm)
	%Issues.pressed.connect(func() -> void: $IssuesDialog.popup_centered())
	$Confirm.confirmed.connect(_remove)
	browser.chosen.connect(_choose)
	$SaveDelay.timeout.connect(_save.bind(true))
	if get_tree().current_scene == self or get_parent() == get_tree().root:
		layout_requested.connect(func(editor: Control, keys: int, skin: String) -> void:
			editor.open(preload("res://app/play_tuning.gd").new(), preload("res://app/shortcuts.gd").new(),
				preload("res://app/play_visuals.gd").new(true), _motion, {"keys": keys}, null, library, null, skin))
		open()

func _edit_layout() -> void:
	if _busy:
		return
	await _flush()
	super()

func open() -> void:
	if _busy:
		return
	_present()
	_wait()
	library.OpenLibrary()

func _present() -> void:
	if visible:
		return
	_origin = get_viewport().gui_get_focus_owner()
	if _origin:
		_origin.release_focus()
	show()
	_start_direction()

func _browse(dialog: FileDialog, title_key: String) -> void:
	dialog.title = tr(title_key)
	dialog.popup_centered_ratio(0.76)

func _import_local() -> void:
	if _busy:
		return
	await _flush()
	_importing = true
	_wait("skins.local_reading")
	library.ImportLocal()

func _export_skin(id: String, keys: int, path: String) -> void:
	if _busy:
		return
	await _flush()
	_wait("skins.exporting")
	status.show()
	library.ExportSkin(id, keys, path)

func _exported(path: String) -> void:
	_notice = "skins.exported"
	_notice_fields = [path.get_file()]
	status.tooltip_text = path

func _local_imported(added: int, duplicates: int, errors: PackedStringArray) -> void:
	if added + duplicates + errors.size() == 0:
		_notice = "skins.local_empty"
		_notice_fields = []
	else:
		_notice = "skins.local_result"
		_notice_fields = [added, duplicates, errors.size()]
	_set_import_errors(errors)

func _set_import_errors(errors: PackedStringArray) -> void:
	_import_errors = errors
	%Issues.visible = not errors.is_empty()
	$IssuesDialog.set_reasons(errors)
	_refresh_import_errors()

func _refresh_import_errors() -> void:
	status.tooltip_text = IssueText.lines(_import_errors.slice(0, 4))

func import_files(paths: PackedStringArray) -> void:
	if paths.is_empty() or $Package.visible or $Directory.visible:
		return
	_import_paths(paths, "")

func import_skin(path: String, configuration := "") -> void:
	_import_paths(PackedStringArray([path]), configuration)

func _import_paths(paths: PackedStringArray, configuration: String) -> void:
	if _busy or hud_overlay.active() or $Confirm.visible or $Choices.visible or _menu_open():
		return
	await _flush()
	_importing = true
	_present()
	_wait("skins.reading")
	if paths.size() == 1:
		library.ImportSkin(paths[0], configuration)
	else:
		library.ImportFiles(paths)

func _offer(path: String, ids: PackedStringArray, labels: PackedStringArray) -> void:
	_package = path
	configurations.clear()
	for index in ids.size():
		var label := labels[index].replace("/", "  /  ") if labels[index] else "skins.main_config"
		var i := configurations.add_item(label)
		configurations.set_item_metadata(i, ids[index])
		if labels[index]:
			configurations.set_item_tooltip(i, label)
		else:
			configurations.set_item_auto_translate_mode(i, Node.AUTO_TRANSLATE_MODE_ALWAYS)
	%Source.text = path.replace("\\", "/").get_file()
	configurations.select(0)
	PageTurn.section(self, _motion, true)
	$Panel.hide()
	$Choices.show()
	configurations.grab_focus()
	configurations.ensure_current_is_visible()

func _dismiss_offer() -> void:
	PageTurn.section(self, _motion, false)
	$Choices.hide()
	$Panel.show()
	_package = ""
	configurations.clear()

func _install(index := -1) -> void:
	if _busy or not $Choices.visible:
		return
	if index < 0:
		var selected := configurations.get_selected_items()
		if selected.is_empty():
			return
		index = selected[0]
	var path := _package
	var config: String = configurations.get_item_metadata(index)
	_dismiss_offer()
	import_skin(path, config)

func _cancel_offer() -> void:
	_dismiss_offer()
	if browser.active.is_empty():
		open()
	else:
		_finished("")
		%Import.grab_focus()

func _close() -> void:
	if _busy:
		return
	await _flush()
	if get_tree().current_scene == self:
		get_tree().quit()
		return
	hide()
	_release()
	if is_instance_valid(_origin) and _origin.is_visible_in_tree():
		_origin.grab_focus()
	_origin = null

func _flush() -> void:
	if not $SaveDelay.is_stopped():
		$SaveDelay.stop()
		_save()
		await library.Finished

func _menu_open() -> bool:
	return %Import.get_popup().visible or %Export.picking()

func _input(event: InputEvent) -> void:
	if not visible or $Confirm.visible or $Package.visible or $Directory.visible or $IssuesDialog.visible or _menu_open():
		return
	if not $Choices.visible:
		super(event)
	elif event.is_action_pressed("ui_cancel"):
		get_viewport().set_input_as_handled()
		_cancel_offer()

func _gui_input(event: InputEvent) -> void:
	if not $Choices.visible:
		super(event)
	elif _outside(event, $Choices):
		_cancel_offer()

func _wait(message := "skins.loading") -> void:
	_return_to_list = list.has_focus() or _importing or browser.active.is_empty()
	status.display(message)
	status.visible = _importing
	_set_import_errors(PackedStringArray())
	for control in [%Four, %Seven, %Bms, %Import, %Remove, %Export]:
		control.disabled = true
	_set_locked(true)

func _mode(keys: int) -> void:
	if _busy or keys == _keys:
		return
	await _flush()
	_wait()
	_return_to_list = true
	library.SwitchMode(keys)

func _choose(id: String) -> void:
	if _busy:
		return
	await _flush()
	_wait()
	library.SelectSkin(id)

func _notification(what: int) -> void:
	if what != NOTIFICATION_TRANSLATION_CHANGED or not is_node_ready():
		return
	if not _import_errors.is_empty():
		_refresh_import_errors()
	if $Package.visible:
		$Package.title = tr("skins.package")
	if $Directory.visible:
		$Directory.title = tr("skins.directory")
	if $Confirm.visible:
		$Confirm.dialog_text = tr("skins.confirm") % browser.active.title

func _confirm() -> void:
	$Confirm.dialog_text = tr("skins.confirm") % browser.active.title
	$Confirm.popup_centered()

func _remove() -> void:
	await _flush()
	_wait()
	library.RemoveSkin()

func _loaded(items: Array, keys: int, id: String, amount: float, notice: String,
		settings: Dictionary, variants: PackedStringArray) -> void:
	_stored = settings.merged({"cut": amount})
	_variants = variants
	display.configure(_stored, variants)
	if is_instance_valid(scroll):
		scroll.refresh_skin()
	_populate(items, keys, id, _importing or browser.active.is_empty(), keys == 0)
	if library.CanExportSkin():
		%Export.configure({} if notice == "skins.interface_only" else browser.active.info, keys)
	_keys = keys
	%Four.set_pressed_no_signal(keys == 4)
	%Seven.set_pressed_no_signal(keys == 7)
	%Bms.set_pressed_no_signal(keys == 0)
	_notice = _load_error if _load_error else notice
	_notice_fields = []
	_load_error = ""

func _finished(error: String) -> void:
	_set_locked(false)
	var retry_open := _importing and not error.is_empty() and browser.active.is_empty()
	_importing = false
	if $Choices.visible:
		return
	if _saving and not error:
		_stored = display.values()
	_saving = false
	for control in [%Four, %Seven, %Bms, %Import]:
		control.disabled = false
	%Remove.disabled = browser.active.is_empty() or browser.active.info.id == "" or browser.active.info.format in ["BMS", "YOKKO"]
	%Remove.visible = not %Remove.disabled
	%Export.disabled = not %Export.visible
	if _return_to_list and list.is_visible_in_tree():
		list.grab_focus()
	if error:
		browser.restore_selection()
		if not _stored.is_empty():
			display.configure(_stored, _variants)
			_show_display()
		%Four.set_pressed_no_signal(_keys == 4)
		%Seven.set_pressed_no_signal(_keys == 7)
		%Bms.set_pressed_no_signal(_keys == 0)
		status.display(error)
		_set_import_errors(PackedStringArray([error]))
	else:
		status.display(_notice, _notice_fields)
		if IssueText.dynamic(_notice):
			_set_import_errors(PackedStringArray([_notice]))
	status.visible = not status.text.is_empty()
	if retry_open:
		_load_error = error
		_wait()
		library.OpenLibrary.call_deferred()

func _save(debounced := false) -> void:
	if _busy or (debounced and (_menu_open() or Input.is_mouse_button_pressed(MOUSE_BUTTON_LEFT))):
		$SaveDelay.start()
		return
	_saving = true
	var d: Dictionary = display.values()
	_wait("skins.saving")
	library.SaveDisplay(d.cut, d.top, d.bottom, d.center, d.plain, d.variant, d.mute, d.tilt)
