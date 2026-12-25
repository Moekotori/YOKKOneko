extends Window
signal apply_requested(settings: Dictionary)

const RATES := [44100, 48000, 88200, 96000, 176400, 192000]
const BUFFERS := [0, 32, 64, 128, 256, 512, 1024, 2048]
@onready var backend: OptionButton = %Mode
@onready var device: OptionButton = %Device
@onready var rate: OptionButton = %Rate
@onready var frames: OptionButton = %Frames
var _devices: Array = []
var _selected: Dictionary
var _loading := false
var _error := false

func _ready() -> void:
	close_requested.connect(hide)
	%Close.pressed.connect(hide)
	backend.item_selected.connect(_filter)
	device.item_selected.connect(func(_index: int) -> void: %Apply.disabled = device.get_selected_metadata() == null)
	%Apply.pressed.connect(_apply)
	var mobile := OS.has_feature("mobile")
	for label in [("AAudio" if OS.has_feature("android") else "RemoteIO")] if mobile else ["audio.shared", "audio.exclusive", "ASIO"]:
		backend.add_item(label)
	for hz in RATES.slice(0, 2) if mobile else RATES:
		rate.add_item("%d Hz" % hz)
	_update_buffers()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_update_buffers()

func _update_buffers() -> void:
	var selected := frames.selected
	frames.clear()
	for size_frames in BUFFERS:
		frames.add_item("audio.auto" if size_frames == 0 else tr("audio.frames") % size_frames)
	frames.select(maxi(0, selected))

func open(settings: Dictionary, status: String) -> void:
	_selected = settings
	_loading = true
	backend.select(clampi(settings.mode, 0, 2))
	rate.select(maxi(0, RATES.find(settings.hz)))
	frames.select(maxi(0, BUFFERS.find(settings.frames)))
	device.clear()
	_devices = []
	%Apply.disabled = true
	report(status)
	if not visible:
		popup_centered()

func report(message: String) -> void:
	%Status.text = message if message else ("audio.default" if OS.has_feature("mobile") else "audio.asio_hint")

func refresh_status(message: String) -> void:
	if not _loading and not _error and not %Apply.disabled and %Status.text != message:
		report(message)

func show_devices(devices: Array, error: String) -> void:
	_loading = false
	_error = not error.is_empty()
	_devices = devices
	_filter(backend.selected)
	if error:
		%Apply.disabled = true
		report(error)

func _filter(index: int) -> void:
	if _loading or _error:
		return
	device.clear()
	if index != 2:
		device.add_item(tr("audio.default"))
		device.set_item_metadata(0, "")
	for info in _devices:
		if info.mode != index:
			continue
		device.add_item(info.name)
		device.set_item_metadata(device.item_count - 1, info.id)
		if info.id == _selected.id:
			device.select(device.item_count - 1)
	%Apply.disabled = device.item_count == 0
	if device.item_count == 0:
		device.add_item(tr("audio.missing"))
	elif index == _selected.mode and _selected.id != "" and device.get_selected_metadata() != _selected.id:
		device.select(-1)
		%Apply.disabled = true
		report("audio.disconnected")

func _apply() -> void:
	apply_requested.emit({"mode": backend.selected, "id": device.get_selected_metadata(),
		"hz": RATES[rate.selected], "frames": BUFFERS[frames.selected]})
