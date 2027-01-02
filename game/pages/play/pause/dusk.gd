extends ColorRect
## Only a tiny uncropped swatch crosses back to the CPU. The soft background
## stays on the GPU and is never rebuilt by a slider, tween or idle frame.

signal tone_changed(tone: Color)

const Palette := preload("res://pages/play/pause/dusk_palette.gd")
var _last_cover := 0
var _palette := Palette.new()
var _fade: Tween

func _ready() -> void:
	material.set_shader_parameter("soft", $Soft.get_texture())
	_palette.apply(material)
	resized.connect(_frame_cover)

func present(art: Texture2D, fade: bool) -> void:
	if art == $Soft/Crop.texture:
		return
	_cancel_sample()
	if _fade:
		_fade.kill()
		_fade = null
	$Soft.frame(art, size)
	material.set_shader_parameter("arrival", 0.0 if not art or fade else 1.0)
	if not art:
		tone_changed.emit(Color.TRANSPARENT)
		return
	if fade:
		_fade = create_tween().set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_OUT)
		_fade.tween_property(material, "shader_parameter/arrival", 1.0, 0.24)
	_update_axis()
	if art.get_instance_id() == _last_cover:
		_palette.apply(material)
		tone_changed.emit(_palette.tone)
	else:
		Palette.new().apply(material)
		if DisplayServer.get_name() == "headless":
			return
		$Sample/Source.texture = art
		$Sample.render_target_update_mode = SubViewport.UPDATE_ONCE
		RenderingServer.frame_post_draw.connect(_sampled, CONNECT_ONE_SHOT)

func _frame_cover() -> void:
	$Soft.frame($Soft/Crop.texture, size)
	_update_axis()

func _update_axis() -> void:
	if size.x <= 0 or size.y <= 0:
		return
	var axis := Vector2.from_angle(deg_to_rad(14.0)) * size
	material.set_shader_parameter("axis", axis / (axis.x + axis.y))

func _sampled() -> void:
	var sample: Image = $Sample.get_texture().get_image()
	_last_cover = $Sample/Source.texture.get_instance_id()
	$Sample/Source.texture = null
	_palette = Palette.new(sample)
	_palette.apply(material)
	tone_changed.emit(_palette.tone)

func _cancel_sample() -> void:
	if RenderingServer.frame_post_draw.is_connected(_sampled):
		RenderingServer.frame_post_draw.disconnect(_sampled)
	$Sample.render_target_update_mode = SubViewport.UPDATE_DISABLED
	$Sample/Source.texture = null

func _exit_tree() -> void:
	_cancel_sample()
