extends SceneTree
## Short real-window check. Only this test reads back pixels from the GPU.
const Motion := preload("res://components/motion/preference.gd")
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, label: String) -> void:
	if not ok:
		_errors += 1
		push_error(label)

func _frames(count: int) -> void:
	for i in count:
		await process_frame

func _sample(point: Vector2) -> float:
	var image := root.get_texture().get_image()
	var pixel := Vector2i(point * Vector2(image.get_size()) / root.get_visible_rect().size)
	return image.get_pixelv(pixel).get_luminance()

func _run() -> void:
	if DisplayServer.get_name() == "headless":
		push_error("Requires a rendered window")
		quit(1)
		return
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	var page := ColorRect.new()
	page.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	root.add_child(page)
	var field := preload("res://components/dropdown/field.tscn").instantiate() as OptionButton
	field.size = Vector2(320, 56)
	field.position = Vector2(312, 216)
	page.add_child(field)
	for choice in ["4K", "7K", "9K"]:
		field.add_item(choice)
	await _frames(3)
	var popup := field.get_popup()
	field.show_popup()
	await _frames(2)
	var rect := Rect2(popup.position, popup.size)
	var point := rect.position + rect.size * Vector2(0.76, 0.52)
	var opening := _sample(point)
	await _frames(9)
	var open := _sample(point)
	_check(rect == Rect2(popup.position, popup.size), "Popup coordinates stay fixed")
	_check(open < 0.5 and opening > open + 0.04 and opening < 0.98, "Menu fades in over the page")
	popup.hide()
	_check(not popup.visible, "Dismissal releases input immediately")
	await _frames(2)
	var closing := _sample(point)
	await _frames(8)
	var closed := _sample(point)
	_check(closing > open + 0.01 and closing < 0.98 and closed > 0.98, "Only the menu region fades away")
	field.show_popup()
	await _frames(10)
	popup.hide()
	Motion.apply(root, false)
	await _frames(2)
	_check(_sample(point) > 0.98, "Motion off during dismissal releases the previous menu frame")
	Motion.apply(root, true)
	field.show_popup()
	await _frames(2)
	Motion.apply(root, false)
	await _frames(1)
	_check(absf(_sample(point) - open) < 0.02, "Disabling motion settles a visible popup")
	popup.hide()
	await _frames(1)
	_check(_sample(point) > 0.98, "Motion off removes the menu immediately")
	print("Popup luminance ", [opening, open, closing, closed], " errors ", _errors)
	page.free()
	quit(int(_errors != 0))
