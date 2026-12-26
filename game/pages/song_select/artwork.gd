extends Node

@export var cover: TextureRect
@export var surface: Control
@export var tint: ColorRect
@export var glints: CPUParticles2D
const BLUE := preload("res://assets/home/blue-signal.png")
const WATER := preload("res://assets/home/waterfall-cute.png")
const DEFAULT := preload("res://assets/home/seaside.png")
var viewing := false
var _focus: Tween
var _catalog: Node
var builtin := false

func bind(catalog: Node) -> void:
	_catalog = catalog

func set_dim(value: float) -> void:
	tint.material.set_shader_parameter("dim", value)

func set_motion(value: bool) -> void:
	cover.motion = value
	glints.visible = value and not viewing
	glints.emitting = glints.visible

func clear(skin: Dictionary) -> void:
	cover.self_modulate = Color.WHITE
	cover.request(-1, null, skin.get("selection", skin.get("background", DEFAULT)), false, 0.5)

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

func present(data: Dictionary, skin: Dictionary) -> void:
	if skin.has("selection"):
		clear(skin)
		return
	var brightness: float = skin.get("map_brightness", 1.0)
	cover.self_modulate = Color(brightness, brightness, brightness)
	var texture := texture_for(data, true)
	cover.request(data.index, texture, skin.get("background", DEFAULT),
		not texture and data.get("has_art", false), data.get("focus", 0.5))

func toggle() -> void:
	viewing = not viewing
	cover.frame_artwork(viewing)
	if _focus:
		_focus.kill()
	var amount := 0.0 if viewing else 1.0
	surface.show()
	tint.show()
	if cover.motion:
		_focus = create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_focus.tween_property(surface, "modulate:a", amount, 0.26)
		_focus.tween_property(tint, "modulate:a", amount, 0.26)
		if viewing:
			_focus.chain().tween_callback(surface.hide)
			_focus.tween_callback(tint.hide)
	else:
		surface.modulate.a = amount
		tint.modulate.a = amount
		surface.visible = not viewing
		tint.visible = not viewing
	glints.visible = cover.motion and not viewing
	glints.emitting = glints.visible
