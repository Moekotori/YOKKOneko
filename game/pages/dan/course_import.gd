extends MenuButton
## Accept paths only while this page owns the window. The library verifies their contents.
signal selected(paths: PackedStringArray)
signal rescan

const Bar := preload("res://pages/song_select/bar_button.gd")
const UI := preload("res://pages/song_select/palette.gd")
const Issue := preload("res://components/issue_text.gd")
var _picking := false
var _pending := PackedStringArray()
var _transferring := false

func _ready() -> void:
	add_theme_font_override("font", Bar.TYPE)
	add_theme_color_override("font_color", Bar.TOOL)
	for state in ["normal", "hover", "pressed", "disabled"]:
		var face := UI.panel(Color.TRANSPARENT if state in ["normal", "disabled"] else Color("ffffff12"), 6)
		face.content_margin_left = 38
		face.content_margin_right = 12
		add_theme_stylebox_override(state, face)
	var panel := UI.panel(Color("191b36fb"), 16, UI.PINK)
	panel.content_margin_top = 14
	panel.content_margin_bottom = 14
	panel.content_margin_left = 22
	panel.content_margin_right = 22
	$Report.add_theme_stylebox_override("normal", panel)
	$Timeout.timeout.connect($Report.hide)
	$Report.resized.connect(_place_report)
	preload("res://components/dropdown/menu.gd").attach(self, get_popup())
	get_popup().add_item("dan.course_files")
	get_popup().add_item("dan.course_folder")
	get_popup().add_separator()
	get_popup().add_item("dan.course_rescan")
	get_popup().index_pressed.connect(_choose)
	$Choose.canceled.connect(_cancel)
	$Choose.dir_selected.connect(func(path: String) -> void: _accept(PackedStringArray([path])))
	$Choose.files_selected.connect(_accept)
	visibility_changed.connect(_visibility)
	_visibility()

func _draw() -> void:
	UI.icon(self, "folder", Vector2(22, size.y * 0.5), 21, Bar.TOOL)

func _visibility() -> void:
	if not is_inside_tree():
		return
	var drop := get_window().files_dropped
	if is_visible_in_tree():
		if not drop.is_connected(_drop):
			drop.connect(_drop)
	else:
		if drop.is_connected(_drop):
			drop.disconnect(_drop)
		_pending.clear()
		_transferring = false
		$Report.hide()
		get_popup().hide()

func busy() -> bool:
	return _picking or get_popup().visible

func offer() -> void:
	if not disabled and not busy():
		show_popup()

func _choose(index: int) -> void:
	if index == 3:
		rescan.emit()
		return
	var folder := index == 1
	var dialog: FileDialog = $Choose
	dialog.file_mode = FileDialog.FILE_MODE_OPEN_DIR if folder else FileDialog.FILE_MODE_OPEN_FILES
	dialog.filters = PackedStringArray() if folder else PackedStringArray([
		"*.zip,*.rar,*.7z,*.zip.???,*.rar.???,*.7z.???,*.001,*.0??,*.r??,*.z??,*.osz,*.mcz,*.qp,*.smzip,*.osu,*.mc,*.qua,*.sm,*.ssc,*.bms,*.bme,*.bml,*.pms,*.bmson,*.pt,*.bytes,*.ojn ; ZIP / RAR / 7z / osu!mania / Malody / Quaver / Etterna / BMS / PMS / DJMAX / O2Jam"])
	dialog.title = tr("dan.course_folder" if folder else "dan.course_files")
	_picking = true
	dialog.popup_centered()

func _cancel() -> void:
	_picking = false

func _accept(paths: PackedStringArray) -> void:
	_cancel()
	if not paths or not is_visible_in_tree() or not can_process():
		return
	if disabled or _transferring:
		_pending.append_array(paths)
	else:
		selected.emit(paths)

func _drop(paths: PackedStringArray) -> void:
	if not paths or not is_visible_in_tree() or not can_process() or _picking:
		return
	get_popup().hide()
	_accept(paths)

func set_transferring(active: bool) -> void:
	_transferring = active
	if not active and _pending:
		_flush.call_deferred()

func _flush() -> void:
	if disabled or _transferring or _pending.is_empty():
		return
	var paths := _pending
	_pending = PackedStringArray()
	_accept(paths)

func set_available(available: bool, has_sources := false) -> void:
	disabled = not available
	get_popup().set_item_disabled(3, not has_sources)
	if disabled:
		$Report.hide()
	elif _pending:
		_flush.call_deferred()

func _place_report() -> void:
	$Report.position.y = 967.0 - $Report.size.y

func report(result: Dictionary, message: String, accepted: bool) -> void:
	var lines := PackedStringArray()
	if accepted and result:
		if result.improved:
			lines.append(tr("dan.course_matched") % [result.improved, result.completed])
		if result.silent:
			lines.append(tr("dan.bms_samples"))
		if not lines:
			lines.append(tr("dan.course_unchanged"))
	if not accepted and (not message or message == "select.no_supported"):
		lines.append(tr("dan.course_unsupported"))
	if message and message != "select.no_supported":
		lines.append(Issue.render(message))
	$Report.text = "\n".join(lines)
	$Report.size.y = 68
	$Report.visible = not lines.is_empty()
	$Timeout.start()
