extends HBoxContainer

signal adjusted(value: float)
signal nudged(direction: int)
signal unit_changed(cmod: bool)
signal fine_changed(enabled: bool)

@export var compact := false
var _cmod := false
var _shown := ""
var shortcuts := preload("res://app/shortcuts.gd").new()
var _step := 0.0

func bind_keys(profile: RefCounted) -> void:
	shortcuts = profile
	$Less.tooltip_text = tr("speed.less") % shortcuts.label("slower")
	$More.tooltip_text = tr("speed.more") % shortcuts.label("faster")
	$Micro.tooltip_text = tr("speed.step") % [_step, shortcuts.label("slower"), shortcuts.label("faster")]

func _ready() -> void:
	$Unit.visible = not compact
	$Value.visible = not compact
	$Fine.visible = not compact
	$Readout.visible = compact
	$Unit.add_item("Mania")
	$Unit.add_item("Etterna")
	$Unit.item_selected.connect(func(i: int) -> void: unit_changed.emit(i == 1))
	$Fine.value_changed.connect(adjusted.emit)
	$Less.pressed.connect(nudged.emit.bind(-1))
	$More.pressed.connect(nudged.emit.bind(1))
	$Micro.toggled.connect(fine_changed.emit)
	$Value.text_submitted.connect(func(_text: String) -> void: $Value.release_focus())
	$Value.focus_exited.connect(_commit)

func configure(limits: PackedFloat64Array, cmod: bool, fine: bool) -> void:
	_cmod = cmod
	$Unit.select(1 if cmod else 0)
	$Micro.set_pressed_no_signal(fine)
	$Micro.self_modulate = Color("70f3df") if fine else Color.WHITE
	# Changing a Range's bounds can emit value_changed. Never feed a unit conversion
	# back into the stored speed, even when the previous value exceeds the new bounds.
	$Fine.set_block_signals(true)
	$Fine.max_value = limits[1]
	$Fine.min_value = limits[0]
	$Fine.step = limits[2]
	$Fine.set_block_signals(false)
	_step = limits[2]
	bind_keys(shortcuts)

func display(value: float) -> void:
	$Fine.set_value_no_signal(value)
	_shown = "C%d" % roundi(value) if _cmod else "%.2f" % value
	$Value.text = _shown
	$Readout.text = tr("speed.value") % _shown
	$Less.disabled = value <= $Fine.min_value
	$More.disabled = value >= $Fine.max_value

func _commit() -> void:
	if $Value.text == _shown:
		return
	var entry: String = $Value.text.strip_edges().to_upper()
	if _cmod:
		entry = entry.trim_prefix("C")
	$Value.text = _shown
	if entry.is_valid_float() and is_finite(entry.to_float()):
		adjusted.emit(entry.to_float())
