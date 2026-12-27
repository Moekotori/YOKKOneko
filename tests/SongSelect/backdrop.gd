extends SceneTree
## Check the single-pass still against an actual black overlay.

const Shade := preload("res://pages/play/backdrop.gd")
var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		errors += 1

func _run() -> void:
	var view := SubViewport.new()
	view.size = Vector2i(64, 32)
	view.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(view)
	var image := Image.create(32, 32, false, Image.FORMAT_RGB8)
	image.fill(Color(0.85, 0.51, 0.27))
	var art := TextureRect.new()
	art.texture = ImageTexture.create_from_image(image)
	art.size = Vector2(32, 32)
	var reference := art.duplicate() as TextureRect
	reference.position.x = 32
	view.add_child(art)
	view.add_child(reference)
	var shade := Shade.new()
	shade.art = art
	shade.size = art.size
	view.add_child(shade)
	var overlay := ColorRect.new()
	overlay.position.x = 32
	overlay.size = reference.size
	view.add_child(overlay)
	for dim: float in [0.0, 0.31, 0.76, 1.0]:
		shade.present(dim, false, false)
		overlay.color = Color(0, 0, 0, dim)
		_check(shade.visible == (dim == 1.0) and art.visible == (dim < 1.0), "opaque still")
		if DisplayServer.get_name() != "headless":
			await RenderingServer.frame_post_draw
			var frame := view.get_texture().get_image()
			var delta := frame.get_pixel(16, 16) - frame.get_pixel(48, 16)
			_check(maxf(absf(delta.r), maxf(absf(delta.g), absf(delta.b))) <= 2.0 / 255.0, "brightness at %s" % dim)
	shade.present(0.5, true, false)
	_check(shade.visible and art.self_modulate == Color.WHITE, "layered dim")
	shade.present(0.5, true, true)
	_check(shade.visible and art.self_modulate == Color.BLACK, "replaced artwork")
	art.position.x = 1
	shade.present(0.5, false, false)
	_check(shade.visible and art.self_modulate == Color.WHITE, "offset artwork")
	art.position.x = 0
	image.convert(Image.FORMAT_RGBA8)
	art.texture = ImageTexture.create_from_image(image)
	shade.present(0.5, false, false)
	_check(shade.visible and art.self_modulate == Color.WHITE, "transparent artwork")
	shade.present(1.0, false, false)
	shade.reset()
	_check(shade.visible and art.visible and art.self_modulate == Color.WHITE, "menu reset")
	print("Backdrop checks, ", DisplayServer.get_name(), " / ", errors, " errors")
	quit(int(errors != 0))
