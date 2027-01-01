extends Node

signal viewing_changed

@export var cover: TextureRect
@export var surface: Control
@export var tint: ColorRect
@export var glints: CPUParticles2D
const BLUE := preload("res://assets/home/blue-signal.png")
const WATER := preload("res://assets/home/waterfall-cute.png")
const DEFAULT := preload("res://assets/home/seaside.png")
var viewing := false
var _focus: Tween
var _progress := 0.0
var _catalog: Node
var builtin := false
var _press := Vector2.ZERO

func _ready() -> void:
	set_process_input(false)
	$RevealDelay.timeout.connect(_set_viewing.bind(true))

func hold(point: Vector2) -> void:
	if viewing:
		return
	_press = point
	set_process_input(true)
	$RevealDelay.start()

func cancel_hold() -> void:
	if not is_processing_input():
		return
	set_process_input(false)
	$RevealDelay.stop()
	if viewing:
		_set_viewing(false)

func _input(event: InputEvent) -> void:
	if event is InputEventMouseMotion:
		if not (event.button_mask & MOUSE_BUTTON_MASK_LEFT) or (not viewing and _press.distance_to(event.position) >= 10.0):
			cancel_hold()
	elif event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		if not event.pressed or event.canceled:
			cancel_hold()
	elif not viewing and event.is_pressed():
		cancel_hold()

func bind(catalog: Node) -> void:
	_catalog = catalog

func set_dim(value: float) -> void:
	tint.material.set_shader_parameter("dim", value)

func set_motion(value: bool) -> void:
	cover.motion = value
	if not value:
		if _focus:
			_focus.kill()
		_frame(float(viewing))
	_sync_glints()

func _sync_glints() -> void:
	glints.visible = cover.motion and _progress < 1.0
	glints.emitting = glints.visible

func clear() -> void:
	cover.request(-1, null, DEFAULT, false, 0.5)

func wave(item: Dictionary) -> int:
	if builtin:
		var song: String = item.get("cover_title", item.title)
		if song == "Blue Signal":
			return 0
		if song == "Waterfall":
			return 1
	return -1

func thumbnail(data: Dictionary) -> Texture2D:
	return texture_for(data, false)

func texture_for(data: Dictionary, full: bool) -> Texture2D:
	var sample := wave(data)
	if sample >= 0:
		return BLUE if sample == 0 else WATER
	return _catalog.Cover(data.index, full)

func present(data: Dictionary) -> void:
	var texture := texture_for(data, true)
	cover.request(data.index, texture, DEFAULT,
		not texture and data.get("has_art", false), data.get("focus", 0.5))

func toggle() -> void:
	# An explicit toggle takes ownership from the temporary mouse preview.
	set_process_input(false)
	$RevealDelay.stop()
	_set_viewing(not viewing)

func _set_viewing(value: bool) -> void:
	viewing = value
	viewing_changed.emit()
	if _focus:
		_focus.kill()
	var target := float(viewing)
	var distance := absf(target - _progress)
	if not cover.motion or distance < 0.001:
		_frame(target)
		_sync_glints()
		return
	surface.show()
	tint.show()
	glints.visible = true
	glints.emitting = true
	var duration := (0.32 if viewing else 0.255) * sqrt(distance)
	_focus = create_tween().set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_IN_OUT)
	_focus.tween_method(_frame, _progress, target, duration)
	_focus.finished.connect(_sync_glints)

func _frame(progress: float) -> void:
	_progress = progress
	cover.frame_artwork(progress)
	surface.modulate.a = 1.0 - smoothstep(0.0, 0.77, progress)
	tint.modulate.a = 1.0 - progress
	glints.modulate.a = surface.modulate.a
	surface.visible = progress < 1.0
	tint.visible = progress < 1.0
