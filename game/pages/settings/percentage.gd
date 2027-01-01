extends LineEdit
## Edit a slider directly. Only the slider publishes a change to the page.
const SliderField := preload("res://pages/settings/slider.gd")
@export var slider: SliderField
var _editing := false
var _first_click := false

func _ready() -> void:
	focus_entered.connect(_edit)
	focus_exited.connect(_commit)
	text_submitted.connect(func(_value: String): release_focus())
	text_changed.connect(_validate)
	mouse_entered.connect(func(): add_theme_stylebox_override("normal", get_theme_stylebox("hover")))
	mouse_exited.connect(func(): remove_theme_stylebox_override("normal"))
	slider.changed.connect(_update_hint)
	_update_hint()
	sync()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_update_hint()

func _update_hint() -> void:
	tooltip_text = tr("settings.percent_hint") % [slider.min_value, slider.max_value]

func sync() -> void:
	if not _editing:
		text = str(roundi(slider.value)) + slider.suffix

func _edit() -> void:
	_editing = true
	_first_click = true
	text = str(roundi(slider.value))
	select_all.call_deferred()

func _gui_input(event: InputEvent) -> void:
	if not _first_click:
		return
	if event is InputEventKey:
		_first_click = false
	elif event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and not event.pressed:
		# LineEdit places the caret again on release, even if focus came a frame earlier.
		_first_click = false
		select_all.call_deferred()

func _valid() -> bool:
	var number := text.strip_edges().trim_suffix(slider.suffix)
	return number.is_valid_int() and number.to_int() >= slider.min_value and number.to_int() <= slider.max_value

func _validate(_value: String) -> void:
	if _valid() or text.is_empty():
		remove_theme_color_override("font_color")
	else:
		add_theme_color_override("font_color", get_theme_color("invalid"))

func _commit() -> void:
	if _editing and _valid():
		slider.value = text.to_int()
	_editing = false
	remove_theme_color_override("font_color")
	sync()

func cancel() -> void:
	_editing = false
	release_focus()
