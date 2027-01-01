extends VBoxContainer
## The same diagnostic session supplies the RT hint and the single-switch gauge.

signal advice(text: String, warning: bool)
const Profile := preload("res://app/shortcuts.gd")
@onready var _live := $Card/Body/Live
@onready var _details := $Card/Body/Details
@onready var _gauge := $Card/Body/Gauge
var _sensor: Node
var _bindings := PackedInt32Array()
var _selected := -1
var _actuation := -1
var _buttons: Array[Button] = []
var _configuration_values: Array = []

func bind(sensor: Node) -> void:
	_sensor = sensor
	sensor.Configuration.connect(_configuration)
	sensor.Motion.connect(_motion)
	sensor.Unavailable.connect(_unavailable)

func begin(bindings: PackedInt32Array, watch: bool) -> void:
	if _bindings != bindings or _selected < 0:
		_selected = 0
	_bindings = bindings
	if watch:
		$Keys.columns = bindings.size() if bindings.size() <= 8 else ceili(bindings.size() / 2.0)
		while _buttons.size() < bindings.size():
			var button := Button.new()
			button.pressed.connect(_choose.bind(_buttons.size()))
			button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
			button.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
			button.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
			button.clip_text = true
			$Keys.add_child(button)
			_buttons.append(button)
		for i in _buttons.size():
			var button := _buttons[i]
			button.visible = i < bindings.size()
			if button.visible:
				button.custom_minimum_size.y = 56 if bindings.size() > 8 else 70
				button.tooltip_text = Profile.caption(bindings[i])
	_choose(_selected if watch else -1)

func stop() -> void:
	_sensor.Stop()
	_clear()
	_live.get_node("Value").text = "—"
	for button in _buttons:
		button.disabled = true

func _clear() -> void:
	_configuration_values.clear()
	_actuation = -1
	$Row/Master.text = "—"
	$Row/Continuous.text = "—"
	_details.get_node("Actuation").text = "—"
	_details.get_node("Down").text = "—"
	_details.get_node("Up").text = "—"
	_motion(-1, -1)
	for button in _buttons:
		button.text = button.tooltip_text
		button.theme_type_variation = &"KeyCap"

func _choose(index: int) -> void:
	_selected = index
	_clear()
	if index >= 0:
		for button in _buttons:
			button.disabled = false
		_buttons[index].theme_type_variation = &"KeyWaiting"
		_live.get_node("Key").text = Profile.caption(_bindings[index])
	advice.emit("probe.reading", false)
	_sensor.Begin(_bindings, index)

func _mm(value: int) -> String:
	return "%.2f mm" % (value / 100.0) if value >= 0 else "—"

func _rt(value: int) -> String:
	return _mm(value) if value != 0 else "probe.off"

func _configuration(master: bool, continuous: bool, ap: PackedInt32Array,
		down: PackedInt32Array, up: PackedInt32Array) -> void:
	_configuration_values = [master, continuous, ap, down, up]
	_describe(master, continuous, ap, down, up)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and not _configuration_values.is_empty():
		_describe.callv(_configuration_values)

func _describe(master: bool, continuous: bool, ap: PackedInt32Array,
		down: PackedInt32Array, up: PackedInt32Array) -> void:
	var toggle := tr("probe.master") % tr("probe.on" if master else "probe.off")
	var repeat := tr("probe.continuous") % tr("probe.on" if continuous else "probe.off")
	var configured := PackedStringArray()
	for i in _bindings.size():
		var name_text := Profile.caption(_bindings[i])
		var assigned := down[i] > 0 and up[i] > 0
		if assigned:
			configured.append(name_text)
		if _selected >= 0:
			var button := _buttons[i]
			button.text = name_text + (" · RT" if assigned else "")
			button.theme_type_variation = &"KeyWaiting" if i == _selected else (&"KeyChanged" if assigned else &"KeyCap")
	if _selected < 0:
		var names := "  ".join(configured) if configured.size() else tr("probe.none")
		advice.emit("ROG Falchion Ace 75 HE    ·    %s    ·    %s\n%s" % [toggle, repeat,
			tr("probe.assigned") % names], false)
		return
	$Row/Master.text = toggle
	$Row/Continuous.text = repeat
	_actuation = ap[_selected]
	_details.get_node("Actuation").text = _mm(_actuation)
	_details.get_node("Down").text = _rt(down[_selected])
	_details.get_node("Up").text = _rt(up[_selected])
	_gauge.set_actuation(_actuation)
	var valid := _actuation > 0
	if not valid:
		_live.get_node("Value").text = "—"
	advice.emit("probe.legend" if valid else "probe.unmapped", not valid)

func _motion(depth: int, peak: int) -> void:
	_live.get_node("Value").text = _mm(depth) if depth >= 0 else "probe.awaiting"
	_live.get_node("Peak").text = _mm(peak)
	_gauge.display(depth, _actuation, peak)

func _unavailable() -> void:
	_clear()
	_live.get_node("Value").text = "—"
	advice.emit("probe.read_failed", true)
