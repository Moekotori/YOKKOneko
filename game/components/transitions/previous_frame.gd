extends CanvasLayer
## A child viewport draws before its parent, so it can sample the last presented
## frame once, including an interrupted transition. No readback or live old page.
const Motion := preload("res://components/motion/preference.gd")
const MAX_PIXELS := 2560.0 * 1440.0
var _setting: Motion.Setting
var _travel: Tween
var _cropped := false

func _ready() -> void:
	$Picture.texture = $Capture.get_texture()
	$Capture/Source.texture = get_viewport().get_texture()

func warm_up() -> void:
	# Compile with the first menu draw, using two transparent pixels per side.
	$Picture.size = Vector2(2, 2)
	$Picture.material.set_shader_parameter(&"progress", 1.0)
	RenderingServer.frame_post_draw.connect(finish, CONNECT_ONE_SHOT)

func _listen(setting: Motion.Setting) -> void:
	if _setting == setting:
		return
	if _setting:
		_setting.stopped.disconnect(finish)
	_setting = setting
	if setting:
		setting.stopped.connect(finish)

func capture(direction: float, duration: float, hold: float, region: Rect2,
		setting: Motion.Setting, in_place: bool) -> void:
	_listen(setting)
	# ViewportTexture.get_size() includes canvas stretch again on a scaled window.
	var view := get_viewport()
	var extent := (view.get_visible_rect().size * view.get_stretch_transform().get_scale()).round()
	if extent.x < 2 or extent.y < 2:
		finish()
		return
	if not view.size_changed.is_connected(finish):
		view.size_changed.connect(finish)
	$Release.stop()
	show()
	var ink: ShaderMaterial = $Picture.material
	# An uninterrupted hold already contains exactly the frame we need.
	if not _travel or ink.get_shader_parameter(&"progress") > 0.0 or region.has_area() or _cropped:
		_sample(extent, region)
	if _travel:
		_travel.kill()
	ink.set_shader_parameter(&"direction", direction)
	ink.set_shader_parameter(&"in_place", in_place)
	ink.set_shader_parameter(&"progress", 0.0)
	_travel = create_tween().set_ignore_time_scale(true)
	_travel.tween_property(ink, "shader_parameter/progress", 1.0, duration).set_delay(hold)
	_travel.finished.connect(_rest)

func _sample(extent: Vector2, region: Rect2) -> void:
	var canvas := get_viewport().get_visible_rect()
	# A second request may reverse a full page, or move between distant popovers.
	# In either case preserve everything still visible from the first transition.
	if _travel and region.has_area():
		region = region.merge($Picture.get_rect())
	var area := region.intersection(canvas) if region.has_area() else canvas
	if not area.has_area():
		area = canvas
	_cropped = area != canvas
	# Align the crop to physical texels even at fractional UI scale.
	var density := extent / canvas.size
	var origin := (area.position * density).floor()
	var pixels := (area.end * density).ceil().min(extent) - origin
	var ratio := minf(1.0, sqrt(MAX_PIXELS / (pixels.x * pixels.y)))
	$Capture.size = Vector2i((pixels * ratio).floor()).maxi(2)
	var sampling := Vector2($Capture.size) / pixels
	$Capture/Source.position = -origin * sampling
	$Capture/Source.size = extent * sampling
	$Picture.position = origin / density
	$Picture.size = pixels / density
	$Capture.render_target_update_mode = SubViewport.UPDATE_ONCE

func _rest() -> void:
	_listen(null)
	# A quick return can reuse the same GPU allocation. Idle menus release it.
	_travel = null
	hide()
	$Release.start()

func finish() -> void:
	_listen(null)
	if _travel:
		_travel.kill()
		_travel = null
	hide()
	$Capture.render_target_update_mode = SubViewport.UPDATE_DISABLED
	queue_free()

func _notification(what: int) -> void:
	# Another desktop window can cover only part of a transition. Let the
	# existing tween finish instead of revealing the incoming page in one frame.
	if is_node_ready() and (what == NOTIFICATION_APPLICATION_PAUSED or
			(what == NOTIFICATION_APPLICATION_FOCUS_OUT and OS.has_feature("mobile"))):
		finish()
