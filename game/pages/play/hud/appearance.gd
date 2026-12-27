extends Control
## Style and optional content are per placement. Focus changes delimit a single
## undo step for typing, including the on-screen keyboard.
signal began
signal adjusted(property: String, value: Variant)
signal ended
signal tokens_requested(open: bool)
signal duplicate_requested
signal image_requested(path: String)

const Profiles := preload("res://app/hud_profiles.gd")
const Draft := preload("res://pages/play/hud/draft.gd")
var _typing := false
var _selected := ""
var _browsing := false
@onready var _input: LineEdit = $Text/Value

func _ready() -> void:
	for i in Profiles.STYLES.size():
		var button: Button = $Looks.get_child(i)
		button.pressed.connect(_style.bind(i))
	$Duplicate.pressed.connect(duplicate_requested.emit)
	_input.max_length = Profiles.TEMPLATE_LIMIT
	_input.text_changed.connect(_type)
	_input.focus_exited.connect(_finish)
	_input.text_submitted.connect(func(_text: String) -> void: _input.release_focus())
	$Text/Insert.toggled.connect(tokens_requested.emit)
	$Image.pressed.connect(_browse)
	$File.file_selected.connect(_picked)
	$File.canceled.connect(_dismiss)

func _style(index: int) -> void:
	_finish()
	began.emit()
	adjusted.emit("style", Profiles.STYLES[index])
	ended.emit()

func _type(value: String) -> void:
	if not _typing:
		_typing = true
		began.emit()
	adjusted.emit("template", value)

func _finish() -> void:
	if _typing:
		_typing = false
		ended.emit()

func set_tokens(open: bool) -> void:
	$Text/Insert.set_pressed_no_signal(open)
	$Text/Insert.text = "hud.collapse" if open else "hud.token"

func insert(field: String) -> void:
	var from := _input.get_selection_from_column() if _input.has_selection() else _input.caret_column
	var to := _input.get_selection_to_column() if _input.has_selection() else from
	var token := "{%s}" % field
	if _input.text.length() - to + from + token.length() > Profiles.TEMPLATE_LIMIT:
		return
	_input.grab_focus()
	_input.text = _input.text.left(from) + token + _input.text.substr(to)
	_input.caret_column = from + token.length()
	_type(_input.text)
	_finish()

func _browse() -> void:
	_browsing = true
	$File.title = tr("hud.choose_image")
	$File.popup_centered_ratio(0.76)

func _picked(path: String) -> void:
	_browsing = false
	image_requested.emit(path)

func _dismiss() -> void:
	_browsing = false

func popup_open() -> bool:
	return _browsing

func sync(draft: Draft) -> int:
	var id := draft.selected
	var base := Profiles.kind(id)
	visible = id != Profiles.AREA
	if not visible:
		return 0
	var item: Dictionary = draft.current.get(id, {})
	for i in Profiles.STYLES.size():
		$Looks.get_child(i).set_pressed_no_signal(Profiles.STYLES[i] == item.get("style", ""))
	$Duplicate.disabled = not draft.can_duplicate()
	$Duplicate.tooltip_text = "hud.copy_limit" if $Duplicate.disabled else "hud.duplicate_hint"
	$Text.visible = base == "Text"
	$Image.visible = base == "Image"
	if base == "Text":
		var content: String = item.get("template", Profiles.DEFAULT_TEXT)
		if _input.text != content or _selected != id:
			_input.text = content
			_input.caret_column = 0
	elif base == "Image":
		$Image.text = "hud.change_image" if item.has("image") else "hud.choose_image"
	_selected = id
	return 120 if base in ["Text", "Image"] else 62
