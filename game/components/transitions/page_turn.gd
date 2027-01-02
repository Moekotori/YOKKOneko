extends RefCounted
## One temporary visual per viewport. Navigation, focus and playback change immediately.
const Motion := preload("res://components/motion/preference.gd")
const Frame := preload("res://components/transitions/previous_frame.gd")
const FRAME := preload("res://components/transitions/previous_frame.tscn")

static func prepare(host: Node, motion: bool) -> void:
	if motion and DisplayServer.get_name() != "headless":
		var primer := FRAME.instantiate() as Frame
		host.add_child(primer)
		primer.warm_up()

static func forward(source: Node, motion: bool) -> void:
	_play(source, motion, 1.0, 0.25)

static func back(source: Node, motion: bool) -> void:
	_play(source, motion, -1.0, 0.215)

## Related views share the same backdrop and controls. Blend them in place.
static func section(source: Node, motion: bool, entering: bool, region := Rect2()) -> void:
	_play(source, motion, 1.0 if entering else -1.0, 0.225 if entering else 0.19, 0.0, region, true)

static func dissolve(source: Node, motion: bool, hold := 0.0, duration := 0.15) -> void:
	_play(source, motion, 0.0, duration, hold)

static func popover(panel: Control, motion: bool) -> void:
	if motion and panel.is_visible_in_tree():
		# Include the shadow and decorations without freezing the rest of the page.
		var rect := panel.get_global_transform_with_canvas() * Rect2(Vector2.ZERO, panel.size)
		_play(panel, true, 0.0, 0.105, 0.0, rect.grow(56.0))

static func popup_closed(popup: Window) -> void:
	var host := popup.get_parent()
	if host and host.is_inside_tree():
		_play(host, true, 0.0, 0.095, 0.0, Rect2(popup.position, popup.size).grow(16.0))

static func finish(source: Node) -> void:
	if source.is_inside_tree():
		var frame := _active(source.get_viewport())
		if frame:
			frame.finish()

static func _active(view: Viewport) -> Frame:
	for layer in view.get_children():
		if layer is Frame and not layer.is_queued_for_deletion():
			return layer
	return null

static func _play(source: Node, motion: bool, direction: float, duration: float,
		hold := 0.0, region := Rect2(), in_place := false) -> void:
	if not motion:
		finish(source)
		return
	if not source.is_inside_tree() or Engine.get_frames_drawn() == 0 or DisplayServer.get_name() == "headless":
		return
	var setting := Motion.of(source)
	if not setting.enabled:
		finish(source)
		return
	var view := source.get_viewport()
	var frame := _active(view)
	if not frame:
		frame = FRAME.instantiate()
		view.add_child(frame)
	frame.capture(direction, duration, hold, region, setting, in_place)
