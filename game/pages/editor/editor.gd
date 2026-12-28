extends Control

signal closed(exported: String)
const UI := preload("res://pages/song_select/palette.gd")
const FormattedLabel := preload("res://components/formatted_label.gd")
const Choice := preload("res://components/dropdown/field.tscn")
const SNAPS := [1, 2, 3, 4, 6, 8]
@onready var draft := $Draft
@onready var tools := $Workspace/Body/Paper/Scroll/Tools
@onready var grid := $Workspace/Body/Grid
@onready var top := $Workspace/Toolbar
@onready var bottom := $Workspace/Footer
@onready var status := $Workspace/Footer/Status
@onready var _notice := preload("res://components/motion/reveal.gd").new(status)
var _source := ""
var _song_title := ""
var _initial_bpm := 120.0
var _dirty := false
var _closing := false
var _ready_to_edit := false
var _updating := false
var _listening := false
var _exclusive_preview := false
var _files := ""
var _pending: Callable
var _keys := 4
var _title: LineEdit
var _artist: LineEdit
var _version: LineEdit
var _bpm: SpinBox
var _offset: SpinBox
var _snap: OptionButton
var _hold: SpinBox
var _bar: SpinBox
var _summary: FormattedLabel
var _undo: Button
var _redo: Button
var _preview: Button
var _switch: Button
var _play: Button

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_bar.prefix = tr("edit.bar")
	if what == NOTIFICATION_APPLICATION_FOCUS_OUT and _exclusive_preview and _listening:
		_stop()
	if what in [NOTIFICATION_APPLICATION_PAUSED, NOTIFICATION_WM_CLOSE_REQUEST] and is_node_ready():
		_stop()
		if _dirty or draft.Busy():
			draft.Checkpoint()

func _ready() -> void:
	set_process(false)
	draft.Completed.connect(_complete)
	$OpenAudio.file_selected.connect(_choose)
	$SaveTo.dir_selected.connect(_export)
	$Autosave.timeout.connect(_save)
	$Unsaved.confirmed.connect(_discard)
	grid.edited.connect(_edit)
	grid.turn.connect(_turn)
	_button(top,"edit.open",func() -> void: $OpenAudio.popup_centered_clamped(Vector2i(980,660)))
	_switch = _button(top,"7K",_flip)
	_undo = _button(top,"edit.undo",_history.bind(false))
	_redo = _button(top,"edit.redo",_history.bind(true))
	_button(top,"edit.save",_save)
	_button(top,"edit.export",func() -> void:
		if _ready_to_edit:
			$SaveTo.popup_centered_clamped(Vector2i(980,660))
	).add_theme_color_override("font_color", UI.PINK)
	_button(top,"studio.close",_close.bind(false))
	_summary = _text(tools,"",27,UI.PINK)
	_title = _text_input("edit.song")
	_artist = _text_input("edit.artist")
	_version = _text_input("edit.version")
	_bpm = _number(_line("BPM"),10,1000,0.001,120)
	_offset = _number(_line("edit.offset"),-1000,3600000,1,0)
	_offset.suffix = "ms"
	_snap = Choice.instantiate()
	var snap_row := _line("edit.snap")
	snap_row.add_child(_snap)
	_snap.custom_minimum_size = Vector2(193,55)
	for s: int in SNAPS:
		_snap.add_item("1 / %d" % s)
	_snap.select(3)
	_hold = _number(_line("edit.hold"),0,128,1,0)
	_hold.value_changed.connect(func(v: float) -> void: grid.span = int(v))
	var erase := CheckButton.new()
	_line("edit.erase").add_child(erase)
	erase.toggled.connect(func(on: bool) -> void: grid.erasing = on)
	_text(tools, "edit.hint", 19, UI.MUTED).autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_text(tools, "edit.format", 18, UI.MUTED).autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_play = _button(bottom,"edit.play",_close.bind(true))
	_play.hide()
	_preview = _button(bottom,"edit.preview",_listen)
	_button(bottom,"‹",_turn.bind(-1))
	_bar = _number(bottom,1,500000,1,1)
	_bar.prefix = tr("edit.bar")
	_button(bottom,"›",_turn.bind(1))
	for control: LineEdit in [_title, _artist, _version]:
		control.text_changed.connect(_changed)
	for input: SpinBox in [_bpm,_offset,_bar]:
		input.value_changed.connect(_changed)
	_snap.item_selected.connect(_changed)
	_status("select.loading")

func bind(audio: Node, output: Dictionary) -> void:
	_exclusive_preview = output.mode == 1
	draft.Bind(audio, output.mode, output.id, output.hz, output.frames)

func fit_safe_area(first: Vector2, last: Vector2) -> void:
	$Workspace.offset_left = maxf(68, first.x + 16)
	$Workspace.offset_top = maxf(38, first.y + 16)
	$Workspace.offset_right = -maxf(68, last.x + 16)
	$Workspace.offset_bottom = -maxf(38, last.y + 16)

func music(path: String, title: String, bpm: float, keys := 4) -> void:
	_source = path
	_song_title = title
	_initial_bpm = bpm
	_keys = keys
	_switch.show()
	_ready_to_edit = false
	draft.LoadMusic(path,keys,bpm,title)

func chart(catalog: Node, index: int) -> void:
	_switch.hide()
	draft.LoadChart(catalog,index)

func home_chart(music_source: Node) -> void:
	_switch.hide()
	draft.LoadHomeChart(music_source)

func _choose(path: String) -> void:
	_after_save(music.bind(path, "", 120.0, _keys))

func _flip() -> void:
	if _source:
		_after_save(music.bind(_source, _song_title, _initial_bpm, 7 if _keys == 4 else 4))

func _button(parent: Control, caption: String, handler: Callable) -> Button:
	var control := Button.new()
	parent.add_child(control)
	control.text = caption
	control.custom_minimum_size = Vector2(60,56)
	control.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	control.pressed.connect(handler)
	return control

func _line(title: String) -> HBoxContainer:
	var line := HBoxContainer.new()
	tools.add_child(line)
	line.custom_minimum_size.y = 54
	_text(line, title, 21)
	return line

func _text(parent: Control, title: String, pixels: int, color := UI.LIGHT) -> FormattedLabel:
	var text := FormattedLabel.new()
	parent.add_child(text)
	text.text = title
	text.add_theme_color_override("font_color",color)
	text.add_theme_font_size_override("font_size",pixels)
	text.size_flags_horizontal = SIZE_EXPAND_FILL
	return text

func _number(parent: Control, low: float, high: float, step: float, value: float) -> SpinBox:
	var box := SpinBox.new()
	parent.add_child(box)
	box.min_value = low
	box.max_value = high
	box.step = step
	box.value = value
	box.custom_minimum_size = Vector2(194,54)
	box.get_line_edit().select_all_on_focus = true
	return box

func _text_input(title: String) -> LineEdit:
	var edit := LineEdit.new()
	_line(title).add_child(edit)
	edit.custom_minimum_size.x = 295
	edit.max_length = 100
	return edit

func _status(message: String) -> void:
	var previous: String = status.text
	status.display(message)
	if status.text != previous:
		_notice.play(0.45, 0.15)

func _refresh(init := false) -> void:
	var page: Dictionary = draft.Page()
	_updating = true
	if init:
		_title.text = page.title
		_artist.text = page.artist
		_version.text = page.version
		_bpm.value = page.bpm
		_offset.value = page.offset
		_snap.select(SNAPS.find(page.snap))
		_keys = page.keys
		_switch.text = "7K" if _keys == 4 else "4K"
	_bar.max_value = page.limit + 1
	_bar.value = page.bar + 1
	_summary.display("edit.summary", [page.keys, page.count, page.from / 1000.0])
	_undo.disabled = not page.undo
	_redo.disabled = not page.redo
	grid.present(page)
	_updating = false

func _changed(_value: Variant = null) -> void:
	if _updating or not _ready_to_edit:
		return
	draft.Configure(_title.text,_artist.text,_version.text,_bpm.value,int(_offset.value),SNAPS[_snap.selected],int(_bar.value)-1)
	_mark()

func _mark() -> void:
	_dirty = true
	_play.hide()
	_status("edit.dirty")
	$Autosave.start()
	_refresh()

func _turn(amount: int) -> void:
	if _ready_to_edit:
		_bar.value += amount

func _edit(lane: int, first: int, last: int, erase: bool) -> void:
	if not _ready_to_edit:
		return
	if draft.Place(lane, first, last, erase):
		_mark()
		grid.confirm(lane, first, last, erase)
	elif not erase:
		_status("edit.overlap")

func _history(redo: bool) -> void:
	if not _ready_to_edit:
		return
	if redo:
		draft.Redo()
	else:
		draft.Undo()
	_mark()

func _listen() -> void:
	if not _ready_to_edit:
		return
	if _listening:
		_stop()
		return
	draft.Listen()
	_listening = true
	_preview.text = "edit.stop"
	set_process(true)

func _stop() -> void:
	if _listening:
		draft.StopListening()
	_listening = false
	_preview.text = "edit.preview"
	set_process(false)
	grid.playhead(-1)

func _process(_delta: float) -> void:
	if draft.Starting():
		return
	var time: float = draft.Playhead()
	var error: String = draft.PlaybackError()
	if error or time < 0:
		_stop()
		if error:
			_status(error)
		return
	grid.playhead(time)

func _save() -> void:
	if not _ready_to_edit or draft.Busy():
		return
	$Autosave.stop()
	_dirty = false
	draft.SaveDraft("")

func _export(path: String) -> void:
	if not _ready_to_edit or draft.Busy():
		_pending = _export.bind(path)
		return
	$Autosave.stop()
	_dirty = false
	draft.SaveDraft(path)

func _after_save(handler: Callable) -> void:
	_stop()
	_pending = handler
	if draft.Busy():
		return
	if _dirty:
		_save()
	else:
		_perform()

func _perform() -> void:
	if not _pending.is_valid():
		return
	var action := _pending
	_pending = Callable()
	action.call()

func _close(play: bool) -> void:
	if not play:
		_files = ""
	_closing = true
	_after_save(_release)

func _discard() -> void:
	_files = ""
	_dirty = false
	$Autosave.stop()
	_release()

func _release() -> void:
	_ready_to_edit = false
	draft.CloseProject()

func _complete(action: String, value: String, error: String) -> void:
	if error:
		_status(error)
		if action == "save" or action == "export":
			_dirty = true
		_ready_to_edit = draft.Loaded()
		_pending = Callable()
		if _closing and _dirty and _ready_to_edit:
			$Unsaved.popup_centered_clamped(Vector2i(640, 245))
			$Unsaved.get_cancel_button().grab_focus()
		_closing = false
		return
	match action:
		"open":
			_ready_to_edit = true
			_dirty = false
			_files = ""
			_play.hide()
			_refresh(true)
			_status("edit.restored" if value == "restored" else ("edit.imported" if value == "import" else "edit.new"))
		"save":
			if not _dirty:
				_status("edit.saved")
		"export":
			_files = value
			status.display("edit.saved_to", [value])
			_notice.play()
			_play.visible = not _dirty
		"close":
			closed.emit(_files)
			return
	if _dirty and _pending.is_valid():
		_save()
	elif _dirty:
		$Autosave.start()
	else:
		_perform()

func _unhandled_key_input(event: InputEvent) -> void:
	if not event.is_pressed() or event.is_echo() or not is_visible_in_tree():
		return
	if event.keycode == KEY_ESCAPE:
		_close(false)
	elif event.is_command_or_control_pressed() and event.keycode == KEY_S:
		_save()
	elif event.is_command_or_control_pressed() and event.keycode in [KEY_Z, KEY_Y]:
		_history(event.keycode == KEY_Y or event.shift_pressed)
	elif event.keycode in [KEY_PAGEUP, KEY_PAGEDOWN]:
		_turn(-1 if event.keycode == KEY_PAGEUP else 1)
	elif event.keycode == KEY_SPACE:
		_listen()
	else:
		return
	get_viewport().set_input_as_handled()
