extends Control
## Draft for a single package. Store and compare the unrounded Mania speed.
signal changed

const Text := preload("res://pages/play/scroll_text.gd")
var _draft := preload("res://bridge/ScrollSpeedBridge.cs").new()
var _units: PackedStringArray = _draft.SpeedUnits()
var _unit := 0
var _initial: Dictionary = {}
var _group := ""
var _id := ""
var _busy := false
var _last_text := ""
@onready var _value: LineEdit = $Adjust/Value

func _ready() -> void:
	$Toggle.toggled.connect(_toggle)
	$Adjust/Less.pressed.connect(_nudge.bind(-1))
	$Adjust/More.pressed.connect(_nudge.bind(1))
	_value.text_changed.connect(_edit)
	_value.text_submitted.connect(func(_text: String) -> void: _value.release_focus())
	_value.focus_exited.connect(_finish_input)

func configure(scroll: Node, keys: int, deck: bool, id: String) -> void:
	_group = scroll.skin_group(keys, deck)
	_id = id
	_initial = scroll.skin_speed(_group, id)
	_unit = maxi(0, _units.find(_initial.unit))
	_draft.RestoreSpeedText(_initial.value)
	$Toggle.sync(_initial.enabled)
	$Adjust.visible = _initial.enabled
	_format()

func modified() -> bool:
	if _initial.is_empty():
		return false
	return $Toggle.button_pressed != _initial.enabled or ($Toggle.button_pressed and _draft.SpeedText() != _initial.value)

func commit(scroll: Node) -> void:
	if not _initial.is_empty():
		scroll.apply_skin(_group, _id, modified(), $Toggle.button_pressed, _draft.SpeedText())
		_initial = scroll.skin_speed(_group, _id)

func speed() -> float:
	return _draft.ScrollSpeed() if $Toggle.button_pressed else float(_initial.base)

func set_busy(busy: bool) -> void:
	_busy = busy
	$Toggle.disabled = busy or _initial.is_empty()
	_limits()

func _toggle(enabled: bool) -> void:
	$Adjust.visible = enabled
	_limits()
	changed.emit()

func _finish_input() -> void:
	# Godot may defer text_changed until after the focus moves.
	_edit(_value.text)
	_format()

func _edit(text: String) -> void:
	if text == _last_text or not $Toggle.button_pressed or _busy:
		return
	_last_text = text
	var input := Text.read(text, _units[_unit])
	if input.is_empty():
		return
	_draft.SetScrollSpeed(input.value, _units.find(input.id))
	_limits()
	changed.emit()

func _nudge(step: int) -> void:
	_draft.NudgeSpeed(step, _unit, Input.is_key_pressed(KEY_SHIFT))
	_format()
	changed.emit()

func _limits() -> void:
	var limits: PackedFloat64Array = _draft.SpeedRange(_unit)
	var locked: bool = _busy or not $Toggle.button_pressed
	_value.editable = not locked
	$Adjust/Less.disabled = locked or _draft.ScrollSpeed() <= limits[0]
	$Adjust/More.disabled = locked or _draft.ScrollSpeed() >= limits[1]

func _format() -> void:
	_last_text = Text.label(_units[_unit], _draft.EquivalentSpeeds()[_unit], true)
	_value.text = _last_text
	_value.tooltip_text = Text.NAMES[_units[_unit]] + "  " + _value.text
	_limits()
