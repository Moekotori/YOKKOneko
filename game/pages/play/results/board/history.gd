extends "res://pages/play/results/board/tile.gd"

signal moment_requested(time_ms: int, practice: bool)

const LEFT := 84.0
const TOP := 78.0
var _times := PackedInt32Array()
var _life := PackedFloat64Array()
var _accuracy := PackedFloat64Array()
var _low := 0.0
var selected := -1:
	set(value):
		selected = value
		queue_redraw()
		$Trace/Ink.queue_redraw()
var trace := 1.0:
	set(value):
		trace = value
		_clip_trace()
var _finger := -1
var _mouse := false
var _compact := false

func _ready() -> void:
	$Trace/Ink.draw.connect(_draw_trace)
	resized.connect(_fit)
	_fit()
	$Worst.pressed.connect(_worst)
	$Watch.pressed.connect(_jump.bind(false))
	$Loop.pressed.connect(_jump.bind(true))
	focus_entered.connect(queue_redraw)
	focus_exited.connect(queue_redraw)
	mouse_exited.connect(func() -> void: _mouse = false)

func _fit() -> void:
	# The narrow variant stacks actions below the plot.
	_compact = size.x < 740.0
	custom_minimum_size.y = 392 if _compact else 296
	var margin := PAD
	var action := (size.x - 2 * margin - 12) * 0.5 if _compact else 186.0
	var y := size.y - (66.0 if _compact else 63.0)
	$Worst.position = Vector2(margin, 266 if _compact else y)
	$Worst.size.x = size.x - 2 * margin if _compact else 298.0
	$Watch.position = Vector2(size.x - margin - action * 2 - 12, y)
	$Watch.size.x = action
	$Loop.position = Vector2(size.x - margin - action, y)
	$Loop.size.x = action
	_clip_trace()
	$Trace/Ink.queue_redraw()
	queue_redraw()

func _clip_trace() -> void:
	# Reveal the existing geometry without resampling the performance each frame.
	$Trace.offset_right = lerpf(LEFT - 6.0, size.x - PAD + 6.0, trace)

func present(snapshot: Dictionary) -> void:
	super(snapshot)
	$Guide.clear()
	_finger = -1
	_mouse = false
	_times = stats.get("times", PackedInt32Array())
	_life = stats.get("life", PackedFloat64Array())
	_accuracy = stats.get("accuracy", PackedFloat64Array())
	_low = 0.95
	for i in _times.size():
		_low = minf(_low, minf(_life[i], _accuracy[i]))
	_low = maxf(0, floorf((_low - 0.01) * 10) * 0.1)
	var available := _times.size() > 1
	$Watch.visible = available and result.get("review", false) and result.get("can_loop", false)
	$Loop.visible = available and result.get("can_loop", false)
	$Worst.disabled = not available or stats.get("loss", 0) <= 0
	_update_caption()
	selected = _times.size() - 1
	if not $Worst.disabled:
		_worst()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and not result.is_empty():
		_update_caption()

func _update_caption() -> void:
	$Worst.text = tr("board.no_drop") if $Worst.disabled else tr("board.worst") % stats.loss
	$Worst.tooltip_text = tr("board.history_hint")

func _worst() -> void:
	$Guide.clear()
	if $Worst.disabled:
		return
	var index: int = stats.get("worst_index", -1)
	if index >= 1 and index < _times.size():
		selected = index
	else:
		_select_time(stats.worst)

func _jump(practice: bool) -> void:
	if selected >= 1:
		moment_requested.emit(_times[selected], practice)

func _nearest(at: float) -> int:
	# The initial state at index zero is not a replay target. Prefer the later
	# sample at a tie, including simultaneous judgements.
	var after := _times.bsearch(floori(at), false)
	var before := clampi(after - 1, 1, _times.size() - 1)
	if after < _times.size() and _times[after] - at <= absf(at - _times[before]):
		return _times.bsearch(_times[after], false) - 1
	return before

func _select_time(at: float) -> void:
	selected = _nearest(at)

func _area() -> Rect2:
	var top := TOP + (33.0 if _compact else 0.0)
	return Rect2(LEFT, top, size.x - LEFT - PAD, size.y - top - (167.0 if _compact else 104.0))

func _preview(at: Vector2) -> void:
	var box := _area()
	if not box.has_point(at):
		$Guide.dismiss()
		return
	var index := _nearest(lerpf(_times[0], _times[-1], (at.x - LEFT) / box.size.x))
	at.x = LEFT + box.size.x * (_times[index] - _times[0]) / maxf(1, _times[-1] - _times[0])
	$Guide.show_at(box, at, "%s    HP %.1f%%    ACC %.2f%%" % [
		UI.clock_ms(_times[index]), _life[index] * 100, _accuracy[index] * 100])

func _choose(x: float) -> void:
	$Guide.clear()
	grab_focus()
	var ratio := clampf((x - LEFT) / (size.x - LEFT - PAD), 0, 1)
	_select_time(lerpf(_times[0], _times[-1], ratio))

func _gui_input(event: InputEvent) -> void:
	if _times.size() < 2:
		return
	if event is InputEventKey and event.pressed:
		$Guide.clear()
		match event.keycode:
			KEY_LEFT, KEY_RIGHT:
				selected = clampi(selected + (1 if event.keycode == KEY_RIGHT else -1), 1, _times.size() - 1)
			KEY_HOME:
				_worst()
			KEY_ENTER, KEY_KP_ENTER, KEY_SPACE:
				if $Watch.visible and not event.echo:
					_jump(false)
			_:
				return
	elif event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		_mouse = event.pressed
		if _mouse:
			_choose(event.position.x)
			if event.double_click and $Watch.visible:
				_jump(false)
	elif event is InputEventMouseMotion:
		if _mouse:
			_choose(event.position.x)
		elif _finger < 0 and event.device != InputEvent.DEVICE_ID_EMULATION:
			_preview(event.position)
	elif event is InputEventScreenTouch:
		if event.pressed and _finger < 0:
			_finger = event.index
			_choose(event.position.x)
		elif not event.pressed and event.index == _finger:
			_finger = -1
	elif event is InputEventScreenDrag and _finger == event.index:
		_choose(event.position.x)
	else:
		return
	accept_event()

func _axis_time(at: int) -> String:
	return UI.clock_ms(at) if _times[-1] - _times[0] < 6000 else UI.clock(at / 1000.0)

func paint() -> void:
	heading("board.history", 173, "board.history_hint")
	if selected < 1:
		put(tr("studio.empty"), PAD, 145, size.x - 2 * PAD, 19, MUTED, HORIZONTAL_ALIGNMENT_CENTER)
		return
	var box := _area()
	var width := box.size.x
	var end := size.x - PAD
	var top := box.position.y
	var height := box.size.y
	var metric_y := 76.0 if _compact else 40.0
	var column := (end - PAD - 12) * 0.5 if _compact else 200.0
	put(UI.clock_ms(_times[selected]), end - (124 if _compact else 490), 40, 124, 18, MUTED, HORIZONTAL_ALIGNMENT_RIGHT)
	put(tr("board.life") + "  %.1f%%" % (_life[selected] * 100), PAD if _compact else end - 357, metric_y,
		column if _compact else 153.0, 18, ACCENT, HORIZONTAL_ALIGNMENT_LEFT if _compact else HORIZONTAL_ALIGNMENT_RIGHT)
	put(tr("board.accuracy") + "  %.2f%%" % (_accuracy[selected] * 100), end - column, metric_y,
		column, 18, LIGHT, HORIZONTAL_ALIGNMENT_RIGHT)
	var intervals := 4 if height > 180 and roundi(_low * 100) % 4 == 0 else 2
	if height > 200 and _low >= 0.9:
		intervals = 5
	for i in intervals + 1:
		var ratio := float(i) / intervals
		var y := top + height * ratio
		draw_line(Vector2(LEFT, y), Vector2(end, y), LINE)
		put("%d%%" % roundi(lerpf(1.0, _low, ratio) * 100), PAD - 10, y + 6, 54, 16, MUTED, HORIZONTAL_ALIGNMENT_RIGHT)
	if width > 780 and _times[-1] > _times[0]:
		var ticks := 6 if width > 1000 else 4
		for i in range(1, ticks):
			var ratio := float(i) / ticks
			var x := LEFT + width * ratio
			draw_line(Vector2(x, top), Vector2(x, top + height), LINE)
			var at := lerpf(_times[0], _times[-1], ratio)
			var label := _axis_time(roundi(at))
			put(label, x - 65, top + height + 27, 130, 16, MUTED, HORIZONTAL_ALIGNMENT_CENTER)
	put(_axis_time(_times[0]), LEFT, top + height + 27, 132, 16, MUTED)
	put(_axis_time(_times[-1]), LEFT, top + height + 27, width, 16, MUTED, HORIZONTAL_ALIGNMENT_RIGHT)
	if has_focus():
		draw_line(Vector2(PAD, 52), Vector2(_hint.end.x, 52), ACCENT, 2.0)

func _draw_trace() -> void:
	if selected < 1:
		return
	var ink: Node2D = $Trace/Ink
	var box := _area()
	var width := box.size.x
	var height := box.size.y
	var top := box.position.y
	var line_hp := PackedVector2Array()
	var line_acc := PackedVector2Array()
	for i in _times.size():
		var x := LEFT + width * (_times[i] - _times[0]) / maxf(1, _times[-1] - _times[0])
		line_hp.append(Vector2(x, top + height * (1 - _life[i]) / (1 - _low)))
		line_acc.append(Vector2(x, top + height * (1 - _accuracy[i]) / (1 - _low)))
	ink.draw_polyline(line_hp, ACCENT, 2.5, true)
	ink.draw_polyline(line_acc, LIGHT, 2, true)
	var cursor := line_hp[selected].x
	ink.draw_line(Vector2(cursor, top - 7), Vector2(cursor, top + height + 8), Color(1, 1, 1, 0.68), 1.5)
	for mark in [line_hp[selected], line_acc[selected]]:
		ink.draw_circle(mark, 5, Color.WHITE, true, -1, true)
	ink.draw_circle(line_hp[selected], 3.5, ACCENT, true, -1, true)
	ink.draw_circle(line_acc[selected], 3.5, LIGHT, true, -1, true)
