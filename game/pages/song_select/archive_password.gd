extends ConfirmationDialog
## Shared by song selection and the course browser, including batch drops.

const UI := preload("res://pages/song_select/palette.gd")

@onready var _entry: LineEdit = $Form/Password

func _ready() -> void:
	var face := UI.panel(Color("191b36"), 22, Color("ff82aa99"), 2)
	face.set_content_margin_all(24)
	add_theme_stylebox_override("panel", face)
	for button in [get_ok_button(), get_cancel_button()]:
		button.custom_minimum_size = Vector2(158, 46)
	get_ok_button().add_theme_stylebox_override("normal", UI.panel(UI.PINK, 14))
	get_ok_button().add_theme_color_override("font_color", UI.INK)
	$Prompt.Requested.connect(_ask)
	$Prompt.Dismissed.connect(_dismiss)
	confirmed.connect(_submit)
	canceled.connect(_cancel)
	_entry.text_submitted.connect(_submit.unbind(1))
	_entry.text_changed.connect(func(value: String) -> void: get_ok_button().disabled = value.is_empty())

func bind(catalog: Node) -> void:
	$Prompt.Bind(catalog)

func _ask(file: String, retry: bool) -> void:
	$Form/Package.text = file
	$Form/Package.tooltip_text = file
	$Form/Hint.text = "archive.retry" if retry else "archive.private"
	$Form/Hint.modulate = Color("ffbb8a") if retry else Color.WHITE
	_entry.clear()
	get_ok_button().disabled = true
	popup_centered(Vector2i(548, 296))
	_entry.grab_focus.call_deferred()

func _submit() -> void:
	if not visible or _entry.text.is_empty():
		return
	$Prompt.Answer(_entry.text)
	_dismiss()

func _cancel() -> void:
	$Prompt.Answer("")
	_dismiss()

func _dismiss() -> void:
	_entry.clear()
	hide()
