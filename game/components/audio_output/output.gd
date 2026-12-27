extends Window
signal apply_requested(settings: Dictionary)

const RATES := [44100, 48000, 88200, 96000, 176400, 192000]
const BUFFERS := [0, 32, 64, 128, 256, 512, 1024, 2048]
const HINTS := ["audio.shared_hint", "audio.exclusive_output_hint", "audio.asio_hint"]
@onready var backend := %Mode
@onready var device: OptionButton = %Device
@onready var rate: OptionButton = %Rate
@onready var frames: OptionButton = %Frames
var _devices: Array = []
var _wasapi_id := ""
var _asio_id := ""
var _preferred_hz := 48000
var _loading := false
var _error := false

func _ready() -> void:
	close_requested.connect(hide)
	%Close.pressed.connect(hide)
	backend.item_selected.connect(_select_backend)
	frames.item_selected.connect(func(_index: int) -> void: _update_gameplay())
	rate.item_selected.connect(func(_index: int) -> void: _preferred_hz = rate.get_selected_id())
	device.item_selected.connect(_select_device)
	%Apply.pressed.connect(_apply)
	%ModeSection.emphasize(true, false, false)
	%ModeHint.visible = not OS.has_feature("mobile")
	_update_buffers()
	if get_tree().current_scene == self:
		open({"mode": 0, "id": "", "hz": 0, "frames": 0}, "", false)
		show_devices([], "")
		visibility_changed.connect(get_tree().quit)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_update_buffers()
		if _error:
			device.text = tr("audio.missing")
		elif visible and not _loading:
			_filter(backend.selected)

func _update_buffers() -> void:
	var selected := frames.selected
	frames.clear()
	for size_frames in BUFFERS:
		frames.add_item("audio.auto" if size_frames == 0 else tr("audio.frames") % size_frames)
	frames.select(maxi(0, selected))

func _select_backend(index: int) -> void:
	rate.clear()
	if index != 2 and OS.has_feature("windows"):
		rate.add_item("audio.match_device", 0)
	for hz in RATES.slice(0, 2) if OS.has_feature("mobile") else RATES:
		rate.add_item("%d Hz" % hz, hz)
	var selected := rate.get_item_index(_preferred_hz)
	rate.select(selected if selected >= 0 else rate.get_item_index(48000))
	%ModeHint.text = HINTS[index]
	_update_gameplay()
	_filter(index)

func _update_gameplay() -> void:
	%Gameplay.visible = OS.has_feature("windows") and backend.selected == 0 and frames.selected == 0

func _select_device(index: int) -> void:
	var id: Variant = device.get_item_metadata(index)
	%Apply.disabled = id == null
	if id == null:
		return
	device.tooltip_text = device.get_item_text(index)
	if backend.selected == 2:
		_asio_id = id
	else:
		_wasapi_id = id
	%Warning.hide()

func open(settings: Dictionary, status: String, motion := true, over_settings := false) -> void:
	_wasapi_id = settings.id if settings.mode != 2 else ""
	_asio_id = settings.id if settings.mode == 2 else ""
	_loading = true
	backend.motion_enabled = motion
	backend.select(settings.mode)
	_preferred_hz = settings.hz
	_select_backend(backend.selected)
	frames.select(maxi(0, BUFFERS.find(settings.frames)))
	%PlayExclusive.motion_enabled = motion
	%PlayExclusive.sync(settings.get("play_exclusive", false))
	_update_gameplay()
	device.clear()
	device.disabled = true
	device.text = tr("audio.loading")
	device.tooltip_text = ""
	%Warning.hide()
	_devices = []
	%Apply.disabled = true
	report(status)
	$Sheet.present(motion, over_settings)

func report(message: String) -> void:
	%Status.display(message if message else "audio.idle")

func refresh_status(message: String) -> void:
	if not _loading and not _error and %Status.text != message:
		report(message)

func show_devices(devices: Array, error: String) -> void:
	if not _loading:
		return
	_loading = false
	_error = not error.is_empty()
	_devices = devices
	_filter(backend.selected)
	if error:
		%Apply.disabled = true
		device.text = tr("audio.missing")
		report(error)

func _filter(index: int) -> void:
	if _loading or _error:
		return
	device.clear()
	var selected := _asio_id if index == 2 else _wasapi_id
	if index != 2:
		device.add_item(tr("audio.default"))
		device.set_item_metadata(0, "")
	for info in _devices:
		if info.mode != index:
			continue
		if index != 2 and info.get("is_default", false):
			device.set_item_text(0, "%s  ·  %s" % [tr("audio.default"), info.name])
		device.add_item(info.name)
		device.set_item_metadata(device.item_count - 1, info.id)
		if info.id == selected:
			device.select(device.item_count - 1)
	device.disabled = device.item_count == 0
	%Apply.disabled = device.disabled
	%Warning.hide()
	if device.item_count == 0:
		device.add_item(tr("audio.missing"))
	elif selected != "" and device.get_selected_metadata() != selected:
		device.select(-1)
		device.text = tr("audio.choose")
		%Apply.disabled = true
		%Warning.show()
	device.tooltip_text = device.text

func _apply() -> void:
	if %Apply.disabled or device.selected < 0:
		return
	apply_requested.emit({"mode": backend.selected, "id": device.get_selected_metadata(),
		"hz": rate.get_selected_id(), "frames": BUFFERS[frames.selected],
		"play_exclusive": %Gameplay.visible and %PlayExclusive.button_pressed})
