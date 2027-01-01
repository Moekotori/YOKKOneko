extends PanelContainer

signal adjusted(value: float, source: int)
signal dragged(speed: float)
signal nudged(direction: int)
signal unit_changed(index: int)
signal fine_changed(enabled: bool)
signal direction_changed(index: int)

const DIRECTIONS := ["speed.auto", "speed.down", "speed.up"]

const Text := preload("res://pages/play/scroll_text.gd")
var _values: PackedFloat64Array
var _units: PackedStringArray
var _id := "mania"
var _shown := ""
var _profile := ""
var _steps: Array[String] = []
var shortcuts := preload("res://app/shortcuts.gd").new()

@onready var _direction: OptionButton = %Direction
@onready var _unit: OptionButton = %Unit
@onready var _value: LineEdit = %Value
@onready var _slider: HSlider = %Fine
const Switch := preload("res://components/motion/switch_motion.gd")
@onready var _micro: Switch = %Micro
@onready var _font_size := _value.get_theme_font_size("font_size")

func bind_keys(profile: RefCounted) -> void:
	shortcuts = profile
	if not _steps.is_empty():
		_micro.tooltip_text = tr("speed.step") % _steps
	_slider.tooltip_text = "%s\t%s / %s" % [tr("speed.drag"), shortcuts.label("slower"), shortcuts.label("faster")]
	%Less.tooltip_text = tr("speed.less") % shortcuts.label("slower")
	%More.tooltip_text = tr("speed.more") % shortcuts.label("faster")

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_title()
		_direction_labels()
		bind_keys(shortcuts)

func _ready() -> void:
	_direction.item_selected.connect(direction_changed.emit)
	_direction_labels()
	_unit.get_popup().about_to_popup.connect(_show_equivalents)
	_unit.item_selected.connect(unit_changed.emit)
	_slider.value_changed.connect(dragged.emit)
	%Less.pressed.connect(nudged.emit.bind(-1))
	%More.pressed.connect(nudged.emit.bind(1))
	_micro.toggled.connect(fine_changed.emit)
	_value.text_submitted.connect(func(_text: String) -> void: _value.release_focus())
	_value.focus_exited.connect(_commit)

func _direction_labels() -> void:
	for i in DIRECTIONS.size():
		if i >= _direction.item_count:
			_direction.add_item(tr(DIRECTIONS[i]))
		else:
			_direction.set_item_text(i, tr(DIRECTIONS[i]))

func set_direction(index: int) -> void:
	_direction.select(index)

func _show_equivalents() -> void:
	for i in _units.size():
		var id := _units[i]
		_unit.get_popup().set_item_text(i, Text.NAMES[id] + "    " + Text.label(id, _values[i], true))

func set_units(units: PackedStringArray) -> void:
	_units = units
	_unit.clear()
	for id in units:
		_unit.add_item(Text.NAMES[id])

func _title() -> void:
	%SpeedTitle.text = tr("speed.label") + ("\n" + _profile if _profile else "")

func configure(limits: PackedFloat64Array, index: int, fine: bool, profile := "") -> void:
	_profile = profile
	_title()
	_id = _units[index]
	_unit.select(index)
	_unit.text = {"bms": "BMS · ms", "iidx": "IIDX · GN"}.get(_id, Text.NAMES[_id])
	_micro.sync(fine)
	_value.virtual_keyboard_type = LineEdit.KEYBOARD_TYPE_NUMBER_DECIMAL
	# The rail tracks physical speed. Core snaps every drag event in the chosen unit.
	_slider.set_block_signals(true)
	_slider.max_value = limits[1]
	_slider.min_value = limits[0]
	_slider.step = 0.0
	_slider.set_block_signals(false)
	_steps = [String.num(limits[2]), String.num(limits[3])]
	bind_keys(shortcuts)

func display(values: PackedFloat64Array, speed: float) -> void:
	_values = values
	_slider.set_value_no_signal(speed)
	_shown = Text.label(_id, values[_unit.selected])
	var width := _value.get_theme_font("font").get_string_size(_shown, HORIZONTAL_ALIGNMENT_LEFT, -1, _font_size).x
	var scale := minf(1.0, (_value.custom_minimum_size.x - 16) / maxf(1, width))
	_value.add_theme_font_size_override("font_size", floori(_font_size * scale))
	_value.text = _shown
	%Less.disabled = speed <= _slider.min_value
	%More.disabled = speed >= _slider.max_value

func caption() -> String:
	return tr("speed.value") % ((_profile + "  " if _profile else "") + _shown)

func _commit() -> void:
	if _value.text == _shown:
		return
	var entry := Text.read(_value.text, _id)
	_value.text = _shown
	if not entry.is_empty():
		adjusted.emit(entry.value, _units.find(entry.id))
