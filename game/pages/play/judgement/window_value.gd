extends HBoxContainer

signal changed(value: float)
var step := 1.0
var _value := 0.0
var _display := ""
var _suffix := ""

func _ready() -> void:
	$Entry.virtual_keyboard_type = LineEdit.KEYBOARD_TYPE_NUMBER_DECIMAL
	$Less.pressed.connect(_adjust.bind(-1))
	$More.pressed.connect(_adjust.bind(1))
	$Entry.text_submitted.connect(func(_text: String) -> void: $Entry.release_focus())
	$Entry.focus_exited.connect(_commit)

func display(value: float, title: String, suffix := "", enabled := true) -> void:
	_value = value
	_suffix = suffix
	_display = (String.num(value, 4).trim_suffix(".0") + suffix) if enabled else "—"
	$Entry.text = _display
	$Entry.add_theme_font_size_override("font_size", 18 if _display.length() > 6 else 22)
	$Entry.editable = enabled
	$Entry.accessibility_name = title
	$Entry.tooltip_text = title
	$Entry.focus_mode = FOCUS_ALL if enabled else FOCUS_NONE
	$Less.disabled = not enabled
	$More.disabled = not enabled
	$Less.accessibility_name = "− " + title
	$More.accessibility_name = "+ " + title
	modulate.a = 1 if enabled else 0.45

func _adjust(direction: int) -> void:
	commit()
	changed.emit(_value + direction * step)

func commit() -> void:
	if $Entry.has_focus():
		$Entry.release_focus()

func _commit() -> void:
	if $Entry.text == _display:
		return
	var text: String = $Entry.text.strip_edges().trim_suffix(_suffix).replace(",", ".")
	$Entry.text = _display
	changed.emit(text.to_float() if text.is_valid_float() else NAN)
