extends ColorRect
## Dim a full-screen opaque still in its own draw. Layered backgrounds need
## the black overlay after the video and storyboard have been composited.

@export var art: TextureRect
@onready var _menu_shade := color

func reset() -> void:
	color = _menu_shade
	visible = true
	art.visible = true
	art.self_modulate = Color.WHITE

func present(dim: float, layered: bool, replace_art: bool) -> void:
	color = Color(0, 0, 0, dim)
	visible = dim > 0.0
	art.visible = dim < 1.0
	art.self_modulate = Color.BLACK if replace_art else Color.WHITE
	if layered or replace_art or not visible or not art.visible:
		return
	if not art.texture or art.texture.has_alpha() or get_viewport().use_hdr_2d:
		return
	if not art.position.is_zero_approx() or not art.size.is_equal_approx(size):
		return
	var brightness := 1.0 - dim
	art.self_modulate = Color(brightness, brightness, brightness)
	hide()
