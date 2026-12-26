extends ColorRect

const SkinList := preload("res://pages/skins/skin_list.gd")

@onready var library := $Library
@onready var preview := %Preview
@onready var list: ItemList = %List
@onready var cut: HSlider = %Cut
@onready var status: Label = %Status
@onready var display := $Panel/Display
@onready var configurations: ItemList = %Configurations
var _package := ""
var _stored: Dictionary = {}
var _variants: PackedStringArray
var _selected := 0
var _busy := false
var _notice := ""
var _saved_cut := 0.0
var _importing := false
var _load_error := ""
var _saving := false
var _keys := 4
var _return_to_list := false

func _ready() -> void:
	visibility_changed.connect(_update_preview)
	_update_preview()
	library.Loaded.connect(_loaded)
	library.Finished.connect(_finished)
	library.ConfigurationsFound.connect(_offer)
	library.LocalImported.connect(_local_imported)
	%Local.visible = library.CanImportLocal()
	%Local.pressed.connect(_import_local)
	configurations.item_activated.connect(_install)
	%Install.pressed.connect(_install)
	%Cancel.pressed.connect(_cancel_offer)
	%Close.pressed.connect(_close)
	%Four.pressed.connect(_mode.bind(4))
	%Seven.pressed.connect(_mode.bind(7))
	%Pause.toggled.connect(_pause)
	%Options.toggled.connect(_options)
	for view in ["skins.lanes", "skins.full", "skins.pause_art", "skins.results_art", "skins.fail_art"]:
		%View.add_item(view)
	%View.item_selected.connect(_view)
	_view(0)
	display.adjusted.connect(_layout_changed)
	%File.pressed.connect(_browse.bind($Package, "skins.package"))
	%Folder.pressed.connect(_browse.bind($Directory, "skins.directory"))
	$Package.file_selected.connect(import_skin, CONNECT_DEFERRED)
	$Directory.dir_selected.connect(import_skin, CONNECT_DEFERRED)
	%Remove.pressed.connect(_confirm)
	$Confirm.confirmed.connect(_remove)
	list.item_selected.connect(_choose)
	cut.value_changed.connect(_adjust)
	$SaveDelay.timeout.connect(_save.bind(true))
	if get_tree().current_scene == self or get_parent() == get_tree().root:
		open()

func open() -> void:
	if _busy:
		return
	show()
	%Close.grab_focus()
	_wait()
	library.OpenLibrary()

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

func _local_imported(added: int, duplicates: int, errors: PackedStringArray) -> void:
	if added + duplicates + errors.size() == 0:
		_notice = tr("skins.local_empty")
	else:
		_notice = tr("skins.local_result") % [added, duplicates, errors.size()]
	status.tooltip_text = "\n".join(errors)

func import_files(paths: PackedStringArray) -> void:
	if paths.is_empty() or $Package.visible or $Directory.visible:
		return
	_import_paths(paths, "")

func import_skin(path: String, configuration := "") -> void:
	_import_paths(PackedStringArray([path]), configuration)

func _import_paths(paths: PackedStringArray, configuration: String) -> void:
	if _busy or $Confirm.visible or $Choices.visible:
		return
	await _flush()
	_importing = true
	if not visible:
		list.clear()
		_selected = 0
	show()
	_wait("skins.reading")
	if paths.size() == 1:
		library.ImportSkin(paths[0], configuration)
	else:
		library.ImportFiles(paths)

func _offer(path: String, ids: PackedStringArray, labels: PackedStringArray) -> void:
	_package = path
	configurations.clear()
	for index in ids.size():
		var label := labels[index].replace("/", "  /  ") if labels[index] else tr("skins.main_config")
		var i := configurations.add_item(label)
		configurations.set_item_metadata(i, ids[index])
		configurations.set_item_tooltip(i, label)
	%Source.text = path.replace("\\", "/").get_file()
	configurations.select(0)
	$Panel.hide()
	$Choices.show()
	configurations.grab_focus()
	configurations.ensure_current_is_visible()

func _dismiss_offer() -> void:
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
	if list.item_count == 0:
		open()
	else:
		_finished("")
		if %File.is_visible_in_tree():
			%File.grab_focus()
		else:
			%Options.grab_focus()

func _close() -> void:
	if _busy:
		return
	await _flush()
	if get_tree().current_scene == self:
		get_tree().quit()
		return
	hide()
	%MenuArtwork.texture = null
	preview.ClearSkin()

func _flush() -> void:
	if not $SaveDelay.is_stopped():
		$SaveDelay.stop()
		_save()
		await library.Finished

func _input(event: InputEvent) -> void:
	if visible and event.is_action_pressed("ui_cancel") and not ($Confirm.visible or $Package.visible or $Directory.visible):
		get_viewport().set_input_as_handled()
		if $Choices.visible:
			_cancel_offer()
		else:
			_close()

func _wait(message := "skins.loading") -> void:
	_busy = true
	_return_to_list = list.has_focus() or _importing
	status.text = message
	status.tooltip_text = ""
	for control in [%Close, %Four, %Seven, %File, %Folder, %Local, %Options, %Remove]:
		control.disabled = true
	cut.editable = false
	display.set_busy(true)
	%MenuArtwork.texture = null
	list.mouse_filter = Control.MOUSE_FILTER_IGNORE
	list.focus_mode = Control.FOCUS_NONE

func _mode(keys: int) -> void:
	await _flush()
	_wait()
	library.SwitchMode(keys)

func _choose(index: int) -> void:
	if _busy or _selected == index:
		return
	await _flush()
	_wait()
	library.SelectSkin(list.get_item_metadata(index).id)

func _confirm() -> void:
	$Confirm.dialog_text = tr("skins.confirm") % list.get_item_text(_selected)
	$Confirm.popup_centered()

func _remove() -> void:
	await _flush()
	_wait()
	library.RemoveSkin()

func _loaded(items: Array, keys: int, id: String, amount: float, notice: String,
		settings: Dictionary, variants: PackedStringArray) -> void:
	_stored = settings
	_variants = variants
	display.configure(settings, variants)
	_keys = keys
	%Four.set_pressed_no_signal(keys == 4)
	%Seven.set_pressed_no_signal(keys == 7)
	list.clear()
	_selected = 0
	list.add_item("YOKKO Neko")
	list.set_item_metadata(0, {"id":"", "name":"YOKKO Neko", "format":"skins.default", "author":""})
	var counts := {}
	for item in items:
		if not keys in item.keys:
			continue
		var index := SkinList.add(list, item, counts)
		if item.id == id:
			_selected = index
	var active: Dictionary = list.get_item_metadata(_selected)
	%Credit.text = active.format + ("   /   " + active.author if active.author else "")
	_notice = _load_error if _load_error else notice
	_load_error = ""
	_saved_cut = amount
	if $SaveDelay.is_stopped():
		cut.set_value_no_signal(amount)
	else:
		preview.SetCut(cut.value)
	_cut_label(cut.value)

func _finished(error: String) -> void:
	_busy = false
	var retry_open := _importing and not error.is_empty() and list.item_count == 0
	_importing = false
	if $Choices.visible:
		return
	if _saving and not error:
		_saved_cut = cut.value
		_stored = display.values()
	_saving = false
	if list.item_count:
		list.select(_selected)
		list.ensure_current_is_visible()
	for control in [%Close, %Four, %Seven, %File, %Folder, %Local, %Options]:
		control.disabled = false
	%Remove.disabled = _selected == 0
	cut.editable = true
	display.set_busy(false)
	list.mouse_filter = Control.MOUSE_FILTER_STOP
	list.focus_mode = Control.FOCUS_ALL
	if _return_to_list and list.is_visible_in_tree():
		list.grab_focus()
	if error:
		if not _stored.is_empty():
			display.configure(_stored, _variants)
			_show_display()
		%Options.set_pressed_no_signal(false)
		_options(false)
		%Four.set_pressed_no_signal(_keys == 4)
		%Seven.set_pressed_no_signal(_keys == 7)
		status.text = error
		status.tooltip_text = error
		if $SaveDelay.is_stopped():
			cut.set_value_no_signal(_saved_cut)
			_cut_label(_saved_cut)
			preview.SetCut(_saved_cut)
	else:
		status.text = _notice if _notice else "skins.drop"
	_view(%View.selected)
	if retry_open:
		_load_error = error
		_wait()
		library.OpenLibrary.call_deferred()

func _pause(paused: bool) -> void:
	preview.PauseDemo(paused)
	%Pause.text = "skins.resume" if paused else "skins.pause"

func _update_preview() -> void:
	preview.set_process(preview.is_visible_in_tree())

func _options(active: bool) -> void:
	%Local.visible = not active and library.CanImportLocal()
	for item in [%List, %Credit, %File, %Folder, %Status]:
		item.visible = not active
	display.visible = active
	%Options.text = "skins.back" if active else "skins.options"
	%View.select(1 if active else 0)
	_view(%View.selected)

func _view(index: int) -> void:
	preview.visible = index < 2
	%Pause.disabled = index >= 2
	preview.FocusStage(index == 0)
	preview.position.y = 162 if index == 0 else 300
	preview.size.y = 692 if index == 0 else 416
	%MenuArtwork.texture = preview.InterfaceTexture(["pause", "results", "fail"][index - 2]) if index >= 2 else null
	%MenuArtwork.visible = %MenuArtwork.texture != null
	%Fallback.visible = index >= 2 and not %MenuArtwork.visible
	_update_preview()

func _show_display() -> void:
	var d: Dictionary = display.values()
	preview.SetLayout(d.top, d.bottom, d.center, d.plain, d.variant)
	_view(%View.selected)

func _layout_changed() -> void:
	_show_display()
	$SaveDelay.start()

func _cut_label(value: float) -> void:
	%Amount.text = tr("skins.amount") % value if value > 0 else "skins.original"

func _adjust(value: float) -> void:
	_cut_label(value)
	preview.SetCut(value)
	$SaveDelay.start()

func _save(debounced := false) -> void:
	if _busy or (debounced and Input.is_mouse_button_pressed(MOUSE_BUTTON_LEFT)):
		$SaveDelay.start()
		return
	_saving = true
	var d: Dictionary = display.values()
	_wait("skins.saving")
	library.SaveDisplay(cut.value, d.top, d.bottom, d.center, d.plain, d.variant, d.mute)
