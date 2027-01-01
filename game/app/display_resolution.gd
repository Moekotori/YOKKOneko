extends RefCounted
## Window presets must fit the work area, including the non-client frame.
## Fixed render targets use the same 16:9 aspect as the project's design canvas.

const PRESETS := [
	Vector2i(800, 450), Vector2i(960, 540), Vector2i(1280, 720), Vector2i(1600, 900),
	Vector2i(1920, 1080), Vector2i(2560, 1440), Vector2i(3200, 1800), Vector2i(3840, 2160),
]

static func fits(pixels: Vector2i, limit: Vector2i) -> bool:
	return pixels.x > 0 and pixels.y > 0 and pixels.x <= limit.x and pixels.y <= limit.y

static func available(window: Window) -> Rect2i:
	var area := DisplayServer.screen_get_usable_rect(window.current_screen)
	area.position += window.position - window.get_position_with_decorations()
	area.size -= window.get_size_with_decorations() - window.size
	return area

static func suggested(limit: Vector2i) -> Vector2i:
	var preferred := Vector2i(Vector2(limit) * 0.9).min(Vector2i(2560, 1440))
	for i in range(PRESETS.size() - 1, -1, -1):
		if fits(PRESETS[i], preferred):
			return PRESETS[i]
	return PRESETS[0].min(limit)

static func place(window: Window, pixels: Vector2i) -> void:
	var area := available(window)
	if not area.has_area():
		return
	if not fits(pixels, area.size) or pixels.x < 640 or pixels.y < 360:
		pixels = suggested(area.size)
	if pixels == window.size and area.encloses(Rect2i(window.position, pixels)):
		return
	window.size = pixels
	window.position = area.position + (area.size - window.size) / 2

static func render(window: Window, pixels: Vector2i) -> void:
	var rid := window.get_viewport_rid()
	if pixels == Vector2i.ZERO:
		if window.content_scale_aspect == Window.CONTENT_SCALE_ASPECT_KEEP:
			window.content_scale_aspect = Window.CONTENT_SCALE_ASPECT_EXPAND
			RenderingServer.viewport_set_size(rid, window.size.x, window.size.y)
			RenderingServer.viewport_set_global_canvas_transform(rid, window.get_stretch_transform())
		return
	# Keep canvas_items so native resize events, anchors and input still follow
	# the physical window. Override only the backing texture and its transform.
	window.content_scale_aspect = Window.CONTENT_SCALE_ASPECT_KEEP
	var scale := Vector2(pixels) / Vector2(window.content_scale_size)
	RenderingServer.viewport_set_size(rid, pixels.x, pixels.y)
	RenderingServer.viewport_set_global_canvas_transform(rid, Transform2D.IDENTITY.scaled(scale))
