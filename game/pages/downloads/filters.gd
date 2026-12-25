extends PanelContainer

signal changed(query: String)
signal browse
const Parser := preload("res://bridge/DownloadQuery.cs")
const UI := preload("res://pages/song_select/palette.gd")
const BLUE := Color("82daf3")
var _parser := Parser.new()
var _value: Dictionary
var _bms := false
var _busy := false
var _buttons: Array[Button] = []
var _library_box := UI.panel(Color("9ea9f21a"), 13, Color("b4c1f33a"))

func _ready() -> void:
	for button: Button in %Modes.get_children():
		button.pressed.connect(_key.bind(button.get_index()))
		_buttons.append(button)
	for i in range(1, 13):
		var button := Button.new()
		button.custom_minimum_size = Vector2(0, 45)
		button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		button.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
		button.add_theme_font_size_override("font_size", 19)
		button.toggle_mode = true
		button.pressed.connect(_band.bind(i))
		%Bands.add_child(button)
		_buttons.append(button)
	for field: LineEdit in [%Minimum, %Maximum]:
		field.text_submitted.connect(func(_text: String) -> void: field.release_focus())
		field.focus_exited.connect(_commit_bounds)
	%Range.preview.connect(_bounds)
	%Range.changed.connect(_range)
	%ClearRating.pressed.connect(_range.bind(-1.0, -1.0))
	%Reset.pressed.connect(func() -> void: changed.emit(_value.word))
	%Example.pressed.connect(func() -> void: changed.emit((_value.word + " " + %Example.text).strip_edges()))
	%Library.pressed.connect(func() -> void: browse.emit())
	%Library.draw.connect(func() -> void:
		%Library.draw_style_box(_library_box, Rect2(Vector2.ZERO, %Library.size)))
	present(false, "")

func _style() -> void:
	var tint := BLUE if _bms else UI.PINK
	var normal := UI.panel(Color("242945"), 11)
	var selected := UI.panel(Color(tint, 0.19), 11, Color(tint, 0.85), 2)
	var over := UI.panel(Color(tint, 0.12), 11, Color(tint, 0.6))
	for button in _buttons:
		button.add_theme_stylebox_override("normal", normal)
		button.add_theme_stylebox_override("disabled", normal)
		button.add_theme_stylebox_override("pressed", selected)
		button.add_theme_stylebox_override("hover_pressed", selected)
		button.add_theme_stylebox_override("hover", over)
		var color := tint
		if button.get_parent() == %Bands:
			var number := button.get_index() + 1
			color = UI.level(number * (0.55 if _bms else 1.0))
			button.visible = _bms or number <= 8
			var last := 12 if _bms else 8
			button.text = str(number) + ("+" if number == last else "") + ("" if _bms else " ★")
		button.add_theme_color_override("font_color", color if button.get_parent() == %Bands else UI.LIGHT)
		for key in ["font_pressed_color", "font_hover_pressed_color", "font_hover_color"]:
			button.add_theme_color_override(key, color.lightened(0.15))
	%Modes.get_child(1).text = "5K" if _bms else "4K"
	%Rating.text = "download.level" if _bms else "download.stars"
	%Example.text = "key=7 level=6-10" if _bms else "key=4 stars>=3 stars<5"
	for button in [%Example, %ClearRating, %Reset]:
		button.add_theme_color_override("font_color", tint)
		button.add_theme_color_override("font_hover_color", tint.lightened(0.3))

func present(bms: bool, text: String) -> Dictionary:
	if _value.is_empty() or bms != _bms:
		_bms = bms
		_style()
	_value = _parser.Read(bms, text)
	var keys: Array[int] = [0, 5 if _bms else 4, 7]
	for button: Button in %Modes.get_children():
		button.set_pressed_no_signal(keys[button.get_index()] == _value.keys)
	var low: float = _value.minimum
	var high: float = _value.maximum
	%Range.present(_bms, low, high)
	_bounds(low, high)
	for button: Button in %Bands.get_children():
		var number := button.get_index() + 1
		button.set_pressed_no_signal(is_equal_approx(low, number) and is_equal_approx(high, _band_end(number)))
	_refresh()
	return _value

func _refresh() -> void:
	%Reset.disabled = _busy or not (_value.filtered or _value.problem != "")
	%ClearRating.disabled = _busy or (_value.minimum < 0 and _value.maximum < 0 and _value.problem == "")
	%ClearRating.text = "download.any" if _value.minimum < 0 and _value.maximum < 0 else "download.clear_range"

func _bounds(low: float, high: float) -> void:
	%Minimum.text = "" if low < 0 else String.num(low, 2).trim_suffix(".0")
	%Maximum.text = "" if high < 0 else String.num(high, 2).trim_suffix(".0")

func _key(index: int) -> void:
	var keys: Array[int] = [0, 5 if _bms else 4, 7]
	var selected := 0 if keys[index] == _value.keys else keys[index]
	changed.emit(_parser.Compose(_bms, _value.word, selected, _value.minimum, _value.maximum))

func _band_end(number: int) -> float:
	if number == (12 if _bms else 8):
		return -1.0
	return _parser.BandEnd(_bms, number)

func _band(number: int) -> void:
	if %Bands.get_child(number - 1).button_pressed:
		_range(number, _band_end(number))
	else:
		_range(-1, -1)

func _range(low: float, high: float) -> void:
	changed.emit(_parser.Compose(_bms, _value.word, _value.keys, low, high))

func _commit_bounds() -> void:
	if _busy or not is_visible_in_tree():
		return
	var low: String = %Minimum.text.strip_edges()
	var high: String = %Maximum.text.strip_edges()
	var query: String = _parser.Compose(_bms, _value.word, _value.keys, -1, -1)
	var field := " level" if _bms else " stars"
	if low:
		query += field + ">=" + low
	if high:
		query += field + "<=" + high
	if _parser.Read(_bms, query) != _value:
		changed.emit(query.strip_edges())

func lock(busy: bool) -> void:
	_busy = busy
	for button in _buttons:
		button.disabled = busy
	%Range.disabled = busy
	%Minimum.editable = not busy
	%Maximum.editable = not busy
	%Library.disabled = busy
	%Example.disabled = busy
	_refresh()

func set_motion(enabled: bool) -> void:
	%Library.motion = enabled
