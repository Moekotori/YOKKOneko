extends SceneTree
## Run in a real window at --fixed-fps 60. Only this test reads rendered pixels.
const Turn := preload("res://components/transitions/page_turn.gd")
const RoundTurn := preload("res://pages/play/round_transition.gd")
var _errors := 0
var _clicks := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		_errors += 1
		push_error(message)

func _frames(count: int) -> void:
	for i in count:
		await process_frame

func _click(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed:
		_clicks += 1

func _run() -> void:
	if DisplayServer.get_name() == "headless":
		push_error("Use a window to check the previous-frame texture.")
		quit(1)
		return
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(1280, 720)
	var page := ColorRect.new()
	page.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	page.color = Color.RED
	page.gui_input.connect(_click)
	root.add_child(page)
	# An unchanged rule should remain sharp at exactly the same position.
	var rule := ColorRect.new()
	rule.mouse_filter = Control.MOUSE_FILTER_IGNORE
	rule.position = Vector2(480, 0)
	rule.size = Vector2(6, 1080)
	page.add_child(rule)
	Turn.prepare(page, true)
	await _frames(3)
	var mid := root.size / 2
	page.color = Color.BLUE
	Turn.forward(page, true)
	await _frames(7)
	var frame := Turn._active(root)
	var image := root.get_texture().get_image()
	var mixed := image.get_pixelv(mid)
	var line_x := roundi(rule.get_rect().get_center().x * image.get_width() / page.size.x)
	_check(image.get_pixel(line_x, mid.y).g > 0.98 and image.get_pixel(line_x - 6, mid.y).g < 0.02,
			"Shared controls stay aligned throughout the turn")
	_check(image.get_pixel(30, mid.y).r > 0.99 and image.get_pixel(root.size.x - 30, mid.y).b > 0.99
			and mixed.r > 0.1 and mixed.b > 0.1, "The incoming page leads from the right")
	frame.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	_check(frame.visible and Turn._active(root) == frame, "Desktop focus loss keeps the current blend")
	frame.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	for down in [true, false]:
		var click := InputEventMouseButton.new()
		click.position = Vector2(mid)
		click.button_index = MOUSE_BUTTON_LEFT
		click.pressed = down
		root.push_input(click)
	_check(_clicks == 1, "Input reaches the new page during the transition")
	page.color = Color.GREEN
	Turn.back(page, true)
	await _frames(1)
	var captured: Image = frame.get_node("Capture").get_texture().get_image()
	_check(captured.get_pixelv(mid).is_equal_approx(mixed)
			and absf(root.get_texture().get_image().get_pixelv(mid).b - mixed.b) < 0.025,
			"Reversing preserves the current composite")
	await _frames(5)
	image = root.get_texture().get_image()
	_check(image.get_pixel(30, mid.y).g > 0.99 and image.get_pixel(root.size.x - 30, mid.y).b > 0.99,
			"The return leads from the left")
	await _frames(10)
	_check(is_instance_valid(frame) and not frame.visible, "The transition finishes without blocking the view")
	rule.queue_free()

	var menu := ColorRect.new()
	menu.color = Color.RED
	menu.position = Vector2(1190, 240)
	menu.size = Vector2(260, 180)
	page.add_child(menu)
	await _frames(2)
	Turn.popover(menu, true)
	menu.hide()
	page.color = Color.BLUE
	await _frames(1)
	image = root.get_texture().get_image()
	var center := Vector2i(menu.get_rect().get_center() * Vector2(image.get_size()) / page.size)
	_check(image.get_pixelv(center).r > 0.7 and image.get_pixelv(mid).b > 0.99,
			"The menu fades over its own bounds and the surrounding page stays live")
	_check(Turn._active(root) == frame and frame.get_node("Capture").size.x < mid.x,
			"A small menu reuses the layer with a cropped texture")
	Turn.forward(page, true)
	await _frames(1)
	_check(frame.get_node("Capture").size == root.size, "A page turn restores full coverage after a crop")
	Turn.back(page, false)
	_check(not frame.visible and not Turn._active(root), "Motion off removes the old image immediately")
	await _frames(2)

	Turn.forward(page, true)
	RoundTurn.change(page, "leaving", "loading", true)
	page.color = Color.GREEN
	await _frames(3)
	image = root.get_texture().get_image()
	_check(not Turn._active(root) and image.get_pixelv(mid).g > 0.99,
			"No stale page capture covers the live song entrance")
	RoundTurn.change(page, "loading", "playing", true)
	page.color = Color.BLUE
	await _frames(1)
	_check(not Turn._active(root) and root.get_texture().get_image().get_pixelv(mid).b > 0.99,
			"A fast chart launch has no overlay above the lanes")

	RoundTurn.change(page, "playing", "loading", true)
	page.color = Color.RED
	await _frames(3)
	_check(root.get_texture().get_image().get_pixelv(mid).b > 0.99, "No bare loading frame before pause")
	RoundTurn.change(page, "loading", "paused", true)
	await _frames(2)
	RoundTurn.change(page, "loading", "playing", true)
	_check(not Turn._active(root), "The field is unobstructed on the first playable frame")
	await _frames(2)
	RoundTurn.change(page, "loading", "playing", true, 500.0)
	page.color = Color.GREEN
	await _frames(3)
	mixed = root.get_texture().get_image().get_pixelv(mid)
	_check(mixed.r > 0.1 and mixed.g > 0.1, "The frozen lead-in blends the paused frame with the field")
	await _frames(6)
	_check(not Turn._active(root).visible, "The menu clears within the first beat at the minimum delay")
	RoundTurn.change(page, "loading", "playing", false, 1500.0)
	_check(not Turn._active(root), "Disabled motion skips the resume fade")
	RoundTurn.change(page, "playing", "loading", true)
	page.color = Color.RED
	await _frames(2)
	RoundTurn.to_results(page, true, true)
	page.color = Color.BLUE
	await _frames(12)
	mixed = root.get_texture().get_image().get_pixelv(mid)
	_check(mixed.g > 0.2 and mixed.b > 0.2 and mixed.r < 0.01,
			"Failure blends the last field into results without a loading flash")
	RoundTurn.change(page, "results", "loading", true)
	RoundTurn.change(page, "loading", "playing", true)
	_check(not Turn._active(root), "A retry immediately clears the failed field")
	Turn.forward(page, true)
	root.size = Vector2i(960, 540)
	await _frames(2)
	_check(not Turn._active(root), "Resizing discards a stale image")
	Turn.forward(page, true)
	Turn._active(root).notification(Node.NOTIFICATION_APPLICATION_PAUSED)
	_check(not Turn._active(root), "Suspension still discards the capture")
	Turn.dissolve(page, true)
	await _frames(48)
	_check(not Turn._active(root), "Idle menus release the capture")
	page.free()
	print("Page turn checks: ", _errors, " errors")
	quit(int(_errors != 0))
