extends Control
## Clip the fixed-size contents while the mixer grows. Browsing a tab never applies it.
signal chosen(choice: Dictionary)

const Endpoints := preload("res://components/audio_output/endpoints.gd")
const Motion := preload("res://components/motion/preference.gd")
const Row := preload("res://components/audio_output/endpoint.tscn")
const MAX_ROWS := 5
@onready var mode := $Body/Mode
@onready var scroll: ScrollContainer = $Body/Scroll
@onready var rows: VBoxContainer = $Body/Scroll/Rows
var _devices: Array
var _settings: Dictionary
var _slide: Tween
var _height := 0.0
var _motion: Motion.Setting

func _ready() -> void:
	modulate.a = 0.0
	mode.use_compact_layout()
	mode.item_selected.connect(_browse)

func open(devices: Array, settings: Dictionary) -> void:
	mouse_behavior_recursive = MOUSE_BEHAVIOR_INHERITED
	focus_behavior_recursive = FOCUS_BEHAVIOR_INHERITED
	_devices = devices
	_settings = settings
	if not _motion:
		_motion = Motion.of(self)
		_motion.stopped.connect(_settle)
	mode.set_motion(_motion.enabled)
	var has_asio := devices.any(func(info: Dictionary) -> bool: return info.mode == 2)
	mode.show_asio(has_asio)
	mode.select(settings.mode if settings.mode != 2 or has_asio else 0)
	show()
	_browse(mode.selected, true)

func _browse(backend: int, focus_row := false) -> void:
	var entries := Endpoints.for_mode(_devices, backend, tr("audio.default"))
	var current := 0
	_clear_rows()
	for info in entries:
		var active: bool = backend == _settings.mode and info.id == _settings.id
		if active:
			current = rows.get_child_count()
		var row: Button = Row.instantiate()
		row.text = info.name
		row.tooltip_text = info.name + ("\n" + tr("audio.exclusive_output_hint") if backend == 1 else "")
		row.button_pressed = active
		row.icon = theme.get_icon("radio_checked" if active else "radio_unchecked", "PopupMenu")
		row.pressed.connect(_pick.bind(backend, info.id))
		rows.add_child(row)
	var row_height: float = rows.get_child(0).get_combined_minimum_size().y
	scroll.custom_minimum_size.y = mini(entries.size(), MAX_ROWS) * row_height
	$Body.offset_bottom = $Body.get_combined_minimum_size().y
	_resize_to($Body.offset_bottom)
	if focus_row:
		rows.get_child(current).grab_focus(true)
	scroll.set_deferred("scroll_vertical", maxi(0, current - MAX_ROWS + 1) * row_height)

func _clear_rows() -> void:
	for child in rows.get_children():
		rows.remove_child(child)
		child.queue_free()

func _pick(backend: int, id: String) -> void:
	if _height > 0:
		chosen.emit({"mode": backend, "id": id})

func close(instant := false) -> void:
	if visible:
		mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
		focus_behavior_recursive = FOCUS_BEHAVIOR_DISABLED
		_resize_to(0.0, instant)

func _resize_to(height: float, instant := false) -> void:
	_height = height
	if _slide:
		_slide.kill()
	if instant or not _motion.enabled:
		_settle()
		return
	var duration := 0.21 if height > custom_minimum_size.y else 0.15
	_slide = create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_slide.tween_property(self, "custom_minimum_size:y", height, duration)
	_slide.tween_property(self, "modulate:a", 1.0 if height > 0 else 0.0, duration * 0.8)
	_slide.finished.connect(_settle)

func _settle() -> void:
	if _slide:
		_slide.kill()
		_slide = null
	custom_minimum_size.y = _height
	mode.set_motion(_motion.enabled)
	if _height > 0:
		modulate.a = 1.0
		return
	hide()
	modulate.a = 0.0
	_motion.stopped.disconnect(_settle)
	_motion = null
	_clear_rows()
	_devices = []
	_settings = {}
