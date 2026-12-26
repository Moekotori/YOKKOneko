extends Control
## Preview the drag locally. Restarting a song or saving a profile belongs to the release.

signal changed(value: float)
signal reset_requested

const UI := preload("res://pages/song_select/palette.gd")

@export var caption := ""
@export var suffix := ""
@export var reset_hint := ""
@onready var slider: HSlider = $Slider
@onready var _entry: LineEdit = $Entry
var _dragging := false
var _shown := ""
var _last_position := 0.0

func _ready() -> void:
	$Title.text = caption
	slider.accessibility_name = caption
	_entry.accessibility_name = caption
	_entry.virtual_keyboard_type = LineEdit.KEYBOARD_TYPE_NUMBER_DECIMAL
	_entry.text_submitted.connect(func(_text: String) -> void: _entry.release_focus())
	_entry.focus_exited.connect(_commit_entry)
	slider.drag_started.connect(func() -> void: _dragging = true)
	slider.value_changed.connect(_preview)
	slider.drag_ended.connect(_release)
	visibility_changed.connect(_cancel_hidden_drag)
	$Reset.accessibility_name = reset_hint
	$Reset.tooltip_text = reset_hint
	$Reset.pressed.connect(reset_requested.emit)

func limits(low: float, high: float, step: float) -> void:
	slider.set_block_signals(true)
	slider.min_value = low
	slider.max_value = high
	slider.step = step
	slider.set_block_signals(false)

func display(value: float, original: bool, hint: String, enabled := true) -> void:
	slider.editable = enabled
	_entry.editable = enabled
	$Reset.disabled = original or not enabled
	$Reset.visible = not $Reset.disabled
	$Reset.tooltip_text = reset_hint if enabled else hint
	slider.tooltip_text = hint
	_entry.tooltip_text = hint
	modulate.a = 1.0 if enabled else 0.55
	if _dragging and enabled:
		return
	_dragging = false
	# Missing OD and a native F6 level are not an invented chart OD.
	var known := value >= 0
	slider.set_value_no_signal(value if known else (slider.min_value + slider.max_value) * 0.5)
	_last_position = slider.value
	_shown = UI.adjustment_value(value) + suffix if known else ""
	_entry.text = _shown

func _preview(value: float) -> void:
	_entry.text = UI.adjustment_value(value) + suffix
	if not _dragging:
		changed.emit(value)

func _release(moved: bool) -> void:
	if not _dragging:
		return
	_dragging = false
	if moved:
		changed.emit(slider.value)
	else:
		_entry.text = _shown

func _cancel_hidden_drag() -> void:
	if _dragging and not is_visible_in_tree():
		slider.set_value_no_signal(_last_position)
		_release(false)

func _commit_entry() -> void:
	if _entry.text == _shown:
		return
	var text := _entry.text.strip_edges().trim_suffix(suffix).replace(",", ".")
	_entry.text = _shown
	if text.is_valid_float() and is_finite(text.to_float()):
		changed.emit(clampf(text.to_float(), slider.min_value, slider.max_value))
