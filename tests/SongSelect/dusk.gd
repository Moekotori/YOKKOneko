extends SceneTree
## Synthetic artwork, no profile, music or library. Run windowed for pixel checks.

const Palette := preload("res://pages/play/pause/dusk_palette.gd")
const Dusk := preload("res://pages/play/pause/dusk.tscn")
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, what: String) -> void:
	if not ok:
		push_error(what)
		_errors += 1

func _run() -> void:
	var image := Image.create(32, 32, false, Image.FORMAT_RGBA8)
	image.fill(Color.TRANSPARENT)
	_check(Palette.new(image).ink == Palette.new().ink, "transparent pixels have no tint")
	image.fill(Color.BLACK)
	var dark := Palette.new(image)
	image.fill(Color.WHITE)
	var bright := Palette.new(image)
	_check(dark.dim < bright.dim and is_zero_approx(bright.tone.s), "adaptive exposure and neutral whites")
	image.fill(Color("2856ae"))
	var cold := ImageTexture.create_from_image(image)
	var blue := Palette.new(image)
	image.fill(Color("f69062"))
	var warm := ImageTexture.create_from_image(image)
	var orange := Palette.new(image)
	_check(blue.ink.b > blue.ink.r and orange.ink.r > orange.ink.b, "dominant hue follows this chart")

	var view := SubViewport.new()
	view.disable_3d = true
	view.size = Vector2i(600, 336)
	view.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(view)
	var raw := TextureRect.new()
	raw.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	raw.size = view.size
	raw.texture = warm
	view.add_child(raw)
	var layer := Dusk.instantiate()
	view.add_child(layer)
	layer.present(cold, true)
	layer.present(warm, false)
	var shader: ShaderMaterial = layer.material
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		await RenderingServer.frame_post_draw
		var screen := view.get_texture().get_image()
		var centre := screen.get_pixel(290, 170)
		_check(centre.r > 0.2 and centre.r > screen.get_pixel(50, 170).r + 0.10,
			"the central artwork stays visible beside the shaded actions")
		_check(layer._palette.ink.r > layer._palette.ink.b, "only the latest sample is used")
		# Change the input without scheduling a render. The last plate must persist.
		layer.get_node("Soft/Crop").texture = cold
		await RenderingServer.frame_post_draw
		_check(centre == view.get_texture().get_image().get_pixel(290, 170), "the blurred image stays frozen")
		await _check_settings(warm)
	layer.present(cold, true)
	layer.present(null, false)
	_check(not layer.get_node("Sample/Source").texture and not layer.get_node("Soft/Crop").texture
		and shader.get_shader_parameter("arrival") == 0.0, "release an unfinished cover")
	view.free()
	print("Dusk cover checks, ", DisplayServer.get_name(), " / ", _errors, " errors")
	quit(int(_errors != 0))

func _check_settings(art: Texture2D) -> void:
	var view := SubViewport.new()
	view.disable_3d = true
	view.size = Vector2i(1920, 1080)
	view.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(view)
	var demo := preload("res://dev/pause_preview.tscn").instantiate()
	view.add_child(demo)
	var menu := demo.get_node("PauseMenu")
	menu.visuals.set_gameplay(false, 100)
	menu.present({"title":"Test", "version":"Hard", "artist":"Test", "watch":false,
		"keys":4, "at":100, "end":2000}, art, 1500, "", false)
	for i in 3:
		await RenderingServer.frame_post_draw
	var before := view.get_texture().get_image().get_pixel(935, 540)
	menu.get_node("%Tune").button_pressed = true
	for i in 3:
		await RenderingServer.frame_post_draw
	var centre := Vector2i(menu.get_node("%Dim/Row/Trailing/Preview").get_global_rect().get_center())
	var dark := view.get_texture().get_image()
	_check(before.r > 0.2 and dark.get_pixel(935, 540) == before and dark.get_pixelv(centre).r < 0.01,
		"100% dim only blacks out the thumbnail when opening settings")
	menu.get_node("%Dim/Slider").value = 0
	await RenderingServer.frame_post_draw
	var bright := view.get_texture().get_image()
	_check(bright.get_pixel(935, 540) == before and absf(bright.get_pixelv(centre).r - Color("f69062").r) < 0.02,
		"0% reveals the raw thumbnail without changing the background")
	var slider: HSlider = menu.get_node("%Brightness/Slider")
	slider.value = 0
	await RenderingServer.frame_post_draw
	var black := view.get_texture().get_image()
	_check(black.get_pixel(935, 540).r < 0.01 and black.get_pixelv(centre) == bright.get_pixelv(centre),
		"zero brightness blacks out the pause cover but leaves the gameplay preview visible")
	slider.value = 100
	await RenderingServer.frame_post_draw
	_check(view.get_texture().get_image().get_pixel(935, 540).r > before.r,
		"maximum brightness lifts the pause cover above its default")
	menu.get_node("%Brightness/Row/Trailing/Reset").pressed.emit()
	await RenderingServer.frame_post_draw
	_check(view.get_texture().get_image().get_pixel(935, 540) == before and menu.visuals.dim == 0,
		"reset restores the original pause cover without changing gameplay dim")
	view.free()
