extends PanelContainer

signal adjusted(value: float)
signal nudged(direction: int)
signal unit_changed(cmod: bool)
signal fine_changed(enabled: bool)

@export var compact := false
var _cmod := false
var _shown := ""
var shortcuts := preload("res://app/shortcuts.gd").new()
var _step := 0.0

@onready var _unit: Control = %Unit
@onready var _value: LineEdit = %Value
@onready var _slider: HSlider = %Fine
@onready var _micro: CheckButton = %Micro

func bind_keys(profile: RefCounted) -> void:
	shortcuts = profile
	_slider.tooltip_text = "%s   %s / %s" % [tr("speed.drag"), shortcuts.label("slower"), shortcuts.label("faster")]
	%Less.tooltip_text = tr("speed.less") % shortcuts.label("slower")
	%More.tooltip_text = tr("speed.more") % shortcuts.label("faster")
	_micro.tooltip_text = tr("speed.step") % [_step, shortcuts.label("slower"), shortcuts.label("faster")]

func _ready() -> void:
	_unit.visible = not compact
	_value.visible = not compact
	_slider.visible = not compact
	if compact:
		%Readout.show()
		_micro.add_theme_color_override("on", %Readout.get_theme_color("font_color"))
		_micro.add_theme_color_override("hover", Color("9ff9ee"))
	if _unit is TabBar:
		_unit.add_tab("Mania")
		_unit.add_tab("Etterna")
		_unit.tab_changed.connect(_select_unit)
	elif _unit is OptionButton:
		_unit.add_item("Mania")
		_unit.add_item("Etterna")
		_unit.item_selected.connect(_select_unit)
	_slider.value_changed.connect(adjusted.emit)
	%Less.pressed.connect(nudged.emit.bind(-1))
	%More.pressed.connect(nudged.emit.bind(1))
	_micro.toggled.connect(fine_changed.emit)
	_value.virtual_keyboard_type = LineEdit.KEYBOARD_TYPE_NUMBER_DECIMAL
	_value.text_submitted.connect(func(_text: String) -> void: _value.release_focus())
	_value.focus_exited.connect(_commit)

func _select_unit(index: int) -> void:
	if index != int(_cmod):
		unit_changed.emit(index == 1)

func configure(limits: PackedFloat64Array, cmod: bool, fine: bool) -> void:
	_cmod = cmod
	if _unit is TabBar:
		_unit.current_tab = int(cmod)
	elif _unit is OptionButton:
		_unit.select(int(cmod))
	_micro.set_pressed_no_signal(fine)
	_micro.queue_redraw()
	# Changing a Range's bounds can emit value_changed. Never feed a unit conversion
	# back into the stored speed, even when the previous value exceeds the new bounds.
	_slider.set_block_signals(true)
	_slider.max_value = limits[1]
	_slider.min_value = limits[0]
	_slider.step = limits[2]
	_slider.set_block_signals(false)
	_step = limits[2]
	bind_keys(shortcuts)

func display(value: float) -> void:
	_slider.set_value_no_signal(value)
	_shown = "C%d" % roundi(value) if _cmod else "%.2f" % value
	_value.text = _shown
	if compact:
		%Readout.text = _shown
	%Less.disabled = value <= _slider.min_value
	%More.disabled = value >= _slider.max_value

func caption() -> String:
	return tr("speed.value") % _shown

func _commit() -> void:
	if _value.text == _shown:
		return
	var entry := _value.text.strip_edges().to_upper()
	if _cmod:
		entry = entry.trim_prefix("C")
	_value.text = _shown
	if entry.is_valid_float() and is_finite(entry.to_float()):
		adjusted.emit(entry.to_float())
