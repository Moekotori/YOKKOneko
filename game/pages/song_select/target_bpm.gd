extends HBoxContainer
## The text reflects the effective rate. Changing songs never pins the previous target.

signal requested(source: float, target: float)
var _source := 0.0
var _chart := -1
var _basis := ""
var _rate := 1.0
var _dynamic := false
var _limits := Vector2.ZERO
var _shown := ""

func _ready() -> void:
	$Target.virtual_keyboard_type = LineEdit.KEYBOARD_TYPE_NUMBER_DECIMAL
	$Target.text_submitted.connect(func(_value: String) -> void: $Target.release_focus())
	$Target.focus_exited.connect(_submit)
	$Target.focus_entered.connect($Target.select_all.call_deferred)
	$Target.text_changed.connect(_validate)
	$Apply.pressed.connect(_apply)

func select_chart(chart: Dictionary) -> void:
	var id: int = chart.get("index", -1)
	var bpm: float = chart.get("bpm", 0.0)
	if _chart == id and _source == bpm and $Target.has_focus():
		return
	_chart = id
	_source = bpm
	_basis = "bpm.common" if chart.get("common_bpm", false) else "bpm.start"
	_display()

func configure(data: Dictionary) -> void:
	if _rate == data.rate and _dynamic == data.dynamic and _limits != Vector2.ZERO and $Target.has_focus():
		return
	_rate = data.rate
	_dynamic = data.dynamic
	_limits = Vector2(data.rate_min, data.rate_max)
	_display()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_validate($Target.text)

func _display() -> void:
	_shown = String.num(_source * _rate, 2) if _source > 0 else ""
	$Source.text = "—"
	$Target.text = _shown
	$Target.editable = not _dynamic and _source > 0.0
	$Target.tooltip_text = "bpm.dynamic" if _dynamic else "bpm.hint"
	_validate(_shown)

func _validate(value: String) -> void:
	var raw := value.strip_edges().replace(",", ".")
	var ratio := raw.to_float() / _source if _source > 0 and raw.is_valid_float() else -1.0
	var valid := ratio >= _limits.x - 0.000001 and ratio <= _limits.y + 0.000001
	$Apply.disabled = not $Target.editable or not valid or value == _shown
	$Target.self_modulate = Color.WHITE if valid or value == _shown else Color("ff7999")
	if $Target.editable and (not valid and value != _shown):
		$Source.text = "%s–%s" % [String.num(_source * _limits.x, 1), String.num(_source * _limits.y, 1)]
	elif _source > 0:
		$Source.text = "%s  %s  →" % [tr(_basis), String.num(_source, 2)]

func nudge(direction: int) -> void:
	if $Target.editable and _source > 0:
		requested.emit(_source, _source * _rate + direction)

func _submit() -> void:
	if not $Apply.disabled:
		_apply()
	else:
		_display()

func _apply() -> void:
	if not $Apply.disabled:
		requested.emit(_source, $Target.text.strip_edges().replace(",", ".").to_float())
	_display()
