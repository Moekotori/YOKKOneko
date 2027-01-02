extends Control
## All pointer coordinates are local to the safe-area preview, including on touch.
signal picked(id: String)
signal began
signal moved(center: Vector2)
signal resized_item(property: String, percent: int)
signal ended

const Profiles := preload("res://app/hud_profiles.gd")
const Placement := preload("res://pages/play/hud/placement.gd")
const FONT := preload("res://pages/song_select/bar_type.tres")
@onready var _accent := get_theme_color("accent", "HudEditor")
const INK := Color("19264a")
const GUIDE := Color("f9fabcce")
const IDLE := -2
const MOUSE := -1
const SNAP_DISTANCE := 10.0
var snapping := true
var _selected := ""
var _hover := ""
var _boxes := {}
var _settings := {}
var _pointer := IDLE
var _start := Vector2.ZERO
var _offset := Vector2.ZERO
var _start_scale := 100
var _sizing := ""
var _guides := Vector2(-1, -1)
var _label := StyleBoxFlat.new()

func display(selected: String, boxes: Dictionary, settings: Dictionary) -> void:
	if _pointer != IDLE and (selected != _selected or not boxes.has(selected)):
		release()
	_selected = selected
	_boxes = boxes
	_settings = settings
	queue_redraw()

func placement(inset: Rect2) -> Placement:
	return Placement.new(size, _boxes, inset)

func _ready() -> void:
	_label.bg_color = _accent
	_label.set_corner_radius_all(6)
	_label.shadow_color = Color("00000066")
	_label.shadow_size = 4
	mouse_exited.connect(func() -> void:
		_hover = ""
		queue_redraw()
	)
	visibility_changed.connect(release)

func _notification(what: int) -> void:
	if what == NOTIFICATION_APPLICATION_FOCUS_OUT or what == NOTIFICATION_WM_WINDOW_FOCUS_OUT:
		release()

func release() -> void:
	if _pointer == IDLE:
		return
	_pointer = IDLE
	_guides = Vector2(-1, -1)
	ended.emit()
	queue_redraw()

func _handle(box: Rect2) -> Vector2:
	return box.end.clamp(Vector2(16,16), size - Vector2(16,16))

func _grip(box: Rect2, axis: int) -> Vector2:
	var point := box.get_center()
	point[axis] = box.end[axis]
	point = point.clamp(Vector2(16,16), size - Vector2(16,16))
	# A compact rail can follow the lower edge even on a reduced playfield.
	if axis == 1 and _boxes.has("HitError"):
		var rail: Rect2 = _boxes["HitError"].grow(24)
		if rail.has_point(point):
			point.x = maxf(box.position.x + 16, rail.position.x)
	return point.clamp(Vector2(16,16), size - Vector2(16,16))

func _on_handle(at: Vector2) -> String:
	if not _boxes.has(_selected):
		return ""
	var rect: Rect2 = _boxes[_selected]
	if rect.size.length_squared() >= 64 and _handle(rect).distance_to(at) < 22:
		return "scale"
	if _selected == Profiles.AREA:
		if _grip(rect, 0).distance_to(at) < 24:
			return "width"
		if _grip(rect, 1).distance_to(at) < 24:
			return "height"
	return ""

func _pick(at: Vector2) -> String:
	var candidate := ""
	var distance := INF
	for id: String in _boxes:
		if id == Profiles.AREA:
			continue
		var rect: Rect2 = _boxes[id]
		var hit_size := rect.size.max(Vector2(48,52))
		var padded := Rect2(rect.get_center() - hit_size / 2, hit_size)
		if not padded.has_point(at):
			continue
		if _selected == id and rect.has_point(at):
			return id
		var d := at.distance_squared_to(at.clamp(rect.position, rect.end))
		if d < distance:
			candidate = id
			distance = d
	if not candidate and _boxes.has(Profiles.AREA) and _boxes[Profiles.AREA].has_point(at):
		return Profiles.AREA
	return candidate

func _press(at: Vector2, index: int) -> void:
	if _pointer != IDLE:
		return
	_sizing = _on_handle(at)
	var id := _selected if _sizing else _pick(at)
	if id.is_empty():
		return
	picked.emit(id)
	_pointer = index
	_start = at
	_offset = _boxes[id].get_center() - at
	_start_scale = _settings.get(_sizing, 100)
	began.emit()

func _drag(at: Vector2, index: int, free: bool) -> void:
	if _pointer != index or not _boxes.has(_selected):
		return
	if _sizing:
		var ratio := (_start + _offset).distance_to(at) / maxf(1.0, _offset.length())
		if _sizing != "scale":
			var axis := 0 if _sizing == "width" else 1
			ratio = 1.0 + (at[axis] - _start[axis]) / maxf(1.0, -_offset[axis])
		resized_item.emit(_sizing, roundi(_start_scale * ratio))
		return
	var center := at + _offset
	var half: Vector2 = _boxes[_selected].size * 0.5
	_guides = Vector2(-1, -1)
	if snapping and not free:
		for axis in 2:
			center[axis] = _align_axis(axis, center[axis], half[axis])
	moved.emit(center.clamp(half, size - half))

func _align_axis(axis: int, center: float, radius: float) -> float:
	var target := size[axis] * 0.5
	var guide := target
	var best := absf(target - center)
	for id: String in _boxes:
		# A stage can move the very widgets it carries. Snap it only to the screen.
		if _selected == Profiles.AREA:
			break
		if id == _selected:
			continue
		var other: Rect2 = _boxes[id]
		# Match centers, leading edges or trailing edges. Labels can have different widths.
		for side in range(-1, 2):
			var line := other.get_center()[axis] + side * other.size[axis] * 0.5
			var aligned := line - side * radius
			var distance := absf(aligned - center)
			if distance < best and aligned >= radius and aligned <= size[axis] - radius:
				best = distance
				target = aligned
				guide = line
	if best > SNAP_DISTANCE:
		return center
	_guides[axis] = guide
	return target

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		if event.pressed:
			_press(event.position, MOUSE)
		elif _pointer == MOUSE:
			release()
	elif event is InputEventMouseButton and event.pressed and _pointer == IDLE and (
			event.button_index in [MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN]):
		var over_selected: bool = _boxes.has(_selected) and _boxes[_selected].has_point(event.position)
		var id := _selected if over_selected or _on_handle(event.position) else _pick(event.position)
		if not id:
			return
		picked.emit(id)
		var delta := 1 if event.shift_pressed else 5
		began.emit()
		resized_item.emit("scale", int(_settings.get("scale", 100)) + (
			delta if event.button_index == MOUSE_BUTTON_WHEEL_UP else -delta))
		ended.emit()
	elif event is InputEventMouseMotion:
		if _pointer == MOUSE:
			_drag(event.position, MOUSE, event.alt_pressed)
		elif _pointer == IDLE:
			var id := _pick(event.position)
			match _on_handle(event.position):
				"width": mouse_default_cursor_shape = CURSOR_HSIZE
				"height": mouse_default_cursor_shape = CURSOR_VSIZE
				"scale": mouse_default_cursor_shape = CURSOR_FDIAGSIZE
				_: mouse_default_cursor_shape = CURSOR_MOVE if id else CURSOR_ARROW
			if id != _hover:
				_hover = id
				queue_redraw()
	elif event is InputEventScreenTouch:
		if event.pressed and not event.canceled:
			_press(event.position, event.index)
		elif _pointer == event.index:
			release()
	elif event is InputEventScreenDrag:
		_drag(event.position, event.index, false)
	else:
		return
	accept_event()

func _draw() -> void:
	if _hover != _selected and _pointer == IDLE and _boxes.has(_hover):
		draw_rect(_boxes[_hover], Color("ffffffb0"), false, 2)
	if not _boxes.has(_selected):
		return
	if _guides.x >= 0:
		draw_dashed_line(Vector2(_guides.x, 0), Vector2(_guides.x, size.y), GUIDE, 1.5, 8)
	if _guides.y >= 0:
		draw_dashed_line(Vector2(0, _guides.y), Vector2(size.x, _guides.y), GUIDE, 1.5, 8)
	var rect: Rect2 = _boxes[_selected]
	if rect.size.length_squared() < 64:
		# A transparent placeholder has no usable resize grip. Keep its
		# location visible and let the inspector switch to a built-in style.
		var point := rect.get_center().clamp(Vector2(10,10), size - Vector2(10,10))
		draw_circle(point, 8, INK, true, -1, true)
		draw_circle(point, 6, _accent, false, 2, true)
		draw_line(point - Vector2(4,4), point + Vector2(4,4), _accent, 2, true)
		_caption(rect)
		return
	draw_rect(rect, Color(_accent, 0.045))
	draw_rect(rect, Color(INK, 0.5), false, 4)
	draw_rect(rect, _accent, false, 2)
	for pt: Vector2 in [rect.position, Vector2(rect.end.x, rect.position.y), Vector2(rect.position.x, rect.end.y)]:
		draw_circle(pt, 6, INK, true, -1, true)
		draw_circle(pt, 4, _accent, true, -1, true)
	if _selected == Profiles.AREA:
		_draw_axis_grip(rect, 0)
		_draw_axis_grip(rect, 1)
	_caption(rect)
	var grip := _handle(rect)
	draw_circle(grip, 15, INK, true, -1, true)
	draw_circle(grip, 13, _accent, true, -1, true)
	draw_line(grip + Vector2(-5, 5), grip + Vector2(5, -5), INK, 2, true)
	draw_polyline([grip + Vector2(-5,-1), grip + Vector2(-5,5), grip + Vector2(1,5)], INK, 2, true)
	draw_polyline([grip + Vector2(-1,-5), grip + Vector2(5,-5), grip + Vector2(5,1)], INK, 2, true)

func _draw_axis_grip(rect: Rect2, axis: int) -> void:
	var at := _grip(rect, axis)
	var unit := Vector2.RIGHT if axis == 0 else Vector2.DOWN
	var side := unit.orthogonal()
	draw_circle(at, 15, INK, true, -1, true)
	draw_circle(at, 13, _accent, true, -1, true)
	draw_line(at - unit * 7, at + unit * 7, INK, 2, true)
	for end: int in [-1, 1]:
		var tip := at + unit * 8 * end
		var base := at + unit * 3 * end
		draw_polyline([base + side * 4, tip, base - side * 4], INK, 2, true)

func _caption(rect: Rect2) -> void:
	var text := Profiles.caption(_selected)
	if _pointer != IDLE and _sizing in ["width", "height"]:
		text = tr("hud.width" if _sizing == "width" else "hud.height") + "    %d%%" % _settings.get(_sizing, 100)
	elif _pointer != IDLE and not _sizing:
		var center := rect.get_center().round()
		text += "    %d, %d" % [center.x, center.y]
	else:
		text += "    %d%%" % _settings.get("scale", 100)
	var width := ceilf(FONT.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, 18).x) + 24
	var origin := _caption_origin(rect, width)
	draw_style_box(_label, Rect2(origin, Vector2(width, 34)))
	draw_string(FONT, origin + Vector2(12, 24), text, HORIZONTAL_ALIGNMENT_LEFT, -1, 18, INK)

func _caption_origin(rect: Rect2, width: float) -> Vector2:
	var left := clampf(rect.position.x, 4, size.x - width - 4)
	var right := clampf(rect.end.x - width, 4, size.x - width - 4)
	var above := rect.position.y - 43
	var below := rect.end.y + 18
	var middle := rect.get_center().y - 17
	var best := Vector2(left, clampf(above, 10, size.y - 38))
	var cost := INF
	for point: Vector2 in [Vector2(left, above), Vector2(right, above),
			Vector2(left, below), Vector2(right, below), Vector2(rect.end.x + 18, middle),
			Vector2(rect.position.x - width - 18, middle)]:
		if point.x < 4 or point.x + width > size.x - 4 or point.y < 4 or point.y > size.y - 38:
			continue
		var box := Rect2(point, Vector2(width, 34)).grow(3)
		var covered := 0.0
		for id: String in _boxes:
			if id != Profiles.AREA and id != _selected:
				covered += box.intersection(_boxes[id]).get_area()
		if covered == 0:
			return point
		if covered < cost:
			cost = covered
			best = point
	return best
