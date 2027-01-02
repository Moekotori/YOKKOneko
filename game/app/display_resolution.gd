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

static func release_stale_bounds(window: Window) -> void:
	# Reassigning the same mode is a no-op in Godot. Only leave it if the
	# desktop changed and the OS did not already resize the native window.
	var screen := window.current_screen
	var desktop := Rect2i(DisplayServer.screen_get_position(screen), DisplayServer.screen_get_size(screen))
	match window.mode:
		Window.MODE_FULLSCREEN:
			if Rect2i(window.position, window.size) == desktop:
				return
		Window.MODE_MAXIMIZED:
			var area := DisplayServer.screen_get_usable_rect(screen)
			if window.position.x == area.position.x and window.size.x == area.size.x \
					and window.position.y + window.size.y == area.end.y:
				return
		Window.MODE_EXCLUSIVE_FULLSCREEN:
			pass
		_:
			return
	window.mode = Window.MODE_WINDOWED
	if window.current_screen != screen:
		window.current_screen = screen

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

static func place_borderless(window: Window, pixels: Vector2i) -> void:
	var area := DisplayServer.screen_get_usable_rect(window.current_screen)
	# An exact monitor-sized Win32 rectangle is detected as exclusive by Godot.
	# Use its non-exclusive path for desktop size, including auto-hidden taskbars.
	if not fits(pixels, area.size) or pixels == area.size:
		if window.mode != Window.MODE_FULLSCREEN:
			window.mode = Window.MODE_FULLSCREEN
		window.borderless = true
		return
	if window.mode != Window.MODE_WINDOWED:
		window.mode = Window.MODE_WINDOWED
	if not window.borderless:
		window.borderless = true
	window.size = pixels
	window.position = area.position + (area.size - pixels) / 2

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
