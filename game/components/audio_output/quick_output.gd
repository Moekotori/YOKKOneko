extends VBoxContainer
## The app owns the committed settings and reports completion after switching.
signal refresh_requested
signal apply_requested(choice: Dictionary)

const Endpoints := preload("res://components/audio_output/endpoints.gd")
@onready var device: Button = $Device
@onready var list := $List
var _settings: Dictionary
var _devices: Array
var _loading := false

func _ready() -> void:
	device.toggled.connect(_toggle)
	list.chosen.connect(_choose)
	visibility_changed.connect(_visibility)
	set_process_input(false)
	_arrow(false)

func bind(settings: Dictionary) -> void:
	_settings = settings
	visible = OS.has_feature("windows")

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and is_visible_in_tree():
		device.accessibility_name = tr("audio.device")
		if _loading:
			device.text = tr("audio.loading")
		elif not device.disabled:
			_summary()
			if device.button_pressed:
				list.open(_devices, _settings)

func _visibility() -> void:
	if not is_visible_in_tree():
		device.set_pressed_no_signal(false)
		_arrow(false)
		set_process_input(false)
		list.close(true)
		_loading = false
		_devices = []
		return
	if _settings.is_empty():
		return
	_loading = true
	device.accessibility_name = tr("audio.device")
	device.disabled = true
	device.text = tr("audio.loading")
	device.tooltip_text = ""
	$Message.hide()
	refresh_requested.emit()

func show_devices(devices: Array, error: String) -> void:
	if not _loading:
		return
	_loading = false
	if error:
		device.text = tr("audio.missing")
		_report(error)
		return
	_devices = devices
	complete()

func complete(error := "") -> void:
	if not is_visible_in_tree() or _loading:
		return
	device.disabled = false
	var connected := _summary()
	_report(error if error else ("audio.disconnected" if not connected else ""))

func _summary() -> bool:
	for info in Endpoints.for_mode(_devices, _settings.mode, tr("audio.default")):
		if info.id == _settings.id:
			var backend: String = Endpoints.NAMES[_settings.mode]
			device.text = "%s  ·  %s" % [backend, tr("audio.default") if info.id == "" else info.name]
			device.tooltip_text = "%s  ·  %s" % [backend, info.name]
			return true
	device.text = tr("audio.choose")
	device.tooltip_text = ""
	return false

func _report(message: String) -> void:
	$Message.visible = not message.is_empty()
	$Message.display(message)

func _arrow(open: bool) -> void:
	device.icon = device.theme.get_icon("arrow_up" if open else "arrow", "OptionButton")

func _toggle(open: bool) -> void:
	_arrow(open)
	set_process_input(open)
	if open:
		list.open(_devices, _settings)
	else:
		device.grab_focus()
		list.close()

func _input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and event.keycode == KEY_ESCAPE:
		get_viewport().set_input_as_handled()
		device.button_pressed = false

func _choose(choice: Dictionary) -> void:
	device.button_pressed = false
	if choice.mode == _settings.mode and choice.id == _settings.id:
		return
	device.disabled = true
	$Message.hide()
	apply_requested.emit(choice)
