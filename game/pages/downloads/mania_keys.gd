extends Button
## Keep the frequent shortcuts and expose every catalog key count at once.
signal chosen(value: String)
const Style := preload("res://pages/downloads/style.gd")
const Parser := preload("res://bridge/DownloadQuery.cs")
var _current := 0
var _trigger := Style.UI.panel(Color("ffffff0b"), 8)
var _idle := Style.UI.panel(Color("ffffff0b"), 8)
var _selected := Style.UI.panel(Color(Style.ACCENT, 0.16), 8)

func _ready() -> void:
	var panel := Style.UI.panel(Color("242130"), 14, Color("efdcff38"), 1)
	panel.set_content_margin_all(16)
	$Sheet.add_theme_stylebox_override("panel", panel)
	var over := Style.UI.panel(Color("ffffff17"), 8)
	var parser := Parser.new()
	for key in range(1, parser.ManiaKeyLimit() + 1):
		var button := Button.new()
		button.text = "%dK" % key
		button.custom_minimum_size = Vector2(68, 46)
		button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		button.toggle_mode = true
		button.add_theme_font_size_override("font_size", 18)
		button.add_theme_stylebox_override("normal", _idle)
		button.add_theme_stylebox_override("hover", over)
		button.add_theme_stylebox_override("pressed", _selected)
		button.add_theme_stylebox_override("hover_pressed", _selected)
		button.add_theme_color_override("font_pressed_color", Style.ACCENT)
		button.pressed.connect(_choose.bind(key))
		%Grid.add_child(button)
	_trigger.content_margin_right = 20
	var hover := over.duplicate() as StyleBoxFlat
	hover.content_margin_right = 20
	add_theme_stylebox_override("normal", _trigger)
	add_theme_stylebox_override("disabled", _trigger)
	add_theme_stylebox_override("hover", hover)
	add_theme_stylebox_override("pressed", hover)
	pressed.connect(_open)
	$Sheet.popup_hide.connect(queue_redraw)
	visibility_changed.connect(func() -> void:
		if not is_visible_in_tree():
			$Sheet.hide()
	)

func present(keys: int, busy: bool) -> void:
	disabled = busy
	if busy:
		$Sheet.hide()
	_current = keys
	var extra := keys > 0 and keys not in [4, 7]
	text = "%dK" % keys if extra else "More"
	_trigger.bg_color = _selected.bg_color if extra else _idle.bg_color
	add_theme_color_override("font_color", Style.ACCENT if extra else Style.SECONDARY)
	for button: Button in %Grid.get_children():
		button.set_pressed_no_signal(button.get_index() + 1 == keys)

func is_open() -> bool:
	return $Sheet.visible

func _open() -> void:
	$Sheet.reset_size()
	var origin := get_screen_position() + Vector2((size.x - $Sheet.size.x) * 0.5, size.y + 7)
	$Sheet.popup(Rect2i(Vector2i(origin), $Sheet.size))
	%Grid.get_child(maxi(0, _current - 1)).grab_focus(true)
	queue_redraw()

func _choose(key: int) -> void:
	$Sheet.hide()
	chosen.emit(str(key))

func _draw() -> void:
	Style.UI.icon(self, "up" if is_open() else "down", Vector2(size.x - 15, size.y / 2), 15, Style.SECONDARY)
