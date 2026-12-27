extends ColorRect
## Only a tiny uncropped swatch crosses back to the CPU. The soft background
## stays on the GPU and is never rebuilt by a slider, tween or idle frame.

const Palette := preload("res://pages/play/pause/dusk_palette.gd")
const MAX_EDGE := 512.0
# Two blur texels span ten design pixels on a standard 1920x1080 stage.
const SCALE := 0.2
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
	$Soft/Crop.texture = art
	material.set_shader_parameter("arrival", 0.0 if not art or fade else 1.0)
	if not art:
		$Soft.render_target_update_mode = SubViewport.UPDATE_DISABLED
		return
	if fade:
		_fade = create_tween().set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_OUT)
		_fade.tween_property(material, "shader_parameter/arrival", 1.0, 0.24)
	_frame_cover()
	if art.get_instance_id() == _last_cover:
		_palette.apply(material)
	else:
		Palette.new().apply(material)
		if DisplayServer.get_name() == "headless":
			return
		$Sample/Source.texture = art
		$Sample.render_target_update_mode = SubViewport.UPDATE_ONCE
		RenderingServer.frame_post_draw.connect(_sampled, CONNECT_ONE_SHOT)

func _frame_cover() -> void:
	var art: Texture2D = $Soft/Crop.texture
	if not art or size.x <= 0 or size.y <= 0:
		return
	var axis := Vector2.from_angle(deg_to_rad(14.0)) * size
	material.set_shader_parameter("axis", axis / (axis.x + axis.y))
	$Soft.size = Vector2i((size * minf(SCALE, MAX_EDGE / maxf(size.x, size.y))).round()).maxi(2)
	$Soft.render_target_update_mode = SubViewport.UPDATE_ONCE

func _sampled() -> void:
	var sample: Image = $Sample.get_texture().get_image()
	_last_cover = $Sample/Source.texture.get_instance_id()
	$Sample/Source.texture = null
	_palette = Palette.new(sample)
	_palette.apply(material)

func _cancel_sample() -> void:
	if RenderingServer.frame_post_draw.is_connected(_sampled):
		RenderingServer.frame_post_draw.disconnect(_sampled)
	$Sample.render_target_update_mode = SubViewport.UPDATE_DISABLED
	$Sample/Source.texture = null

func _exit_tree() -> void:
	_cancel_sample()
