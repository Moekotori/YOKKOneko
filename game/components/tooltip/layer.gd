extends CanvasLayer
## The native tooltip owns this layer and frees it on mouse exit, click or scroll.
const GAP := 12.0
@onready var _card: PanelContainer = $Card

func attach(source: Control, body: Control) -> void:
	if body.get_parent():
		# Custom tooltip scenes retain their layout, fonts and live data.
		body.reparent(_card, false)
	else:
		_card.add_child(body)
	var popup := get_parent() as PopupPanel
	popup.visibility_changed.connect(_visibility.bind(popup, source))
	source.hidden.connect(hide)
	custom_viewport.size_changed.connect(hide)
	custom_viewport.focus_exited.connect(hide)

func _visibility(popup: PopupPanel, source: Control) -> void:
	if not popup.visible or not source.is_visible_in_tree() or not source.can_process():
		hide()
		return
	_card.reset_size()
	var offset := _place(source)
	popup.position = Vector2i(_card.position)
	show()
	if preload("res://components/motion/preference.gd").of(source).enabled:
		var enter := create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		enter.tween_property(_card, "modulate:a", 1.0, 0.105).from(0.0)
		enter.tween_property(_card, "position", _card.position, 0.12).from(_card.position + offset)

func _place(source: Control) -> Vector2:
	# A drawn list can identify a row without creating a Control for every item.
	var row: Rect2 = source.tooltip_anchor() if source.has_method(&"tooltip_anchor") else Rect2()
	var local := row if row.has_area() else Rect2(Vector2.ZERO, source.size)
	var target := source.get_global_transform_with_canvas() * local
	var bounds: Rect2 = custom_viewport.get_visible_rect().grow(-GAP)
	var point: Vector2 = custom_viewport.get_mouse_position()
	if not target.has_point(point):
		point = target.get_center()
	if row.has_area():
		var right := target.end.x + GAP
		var left := target.position.x - GAP - _card.size.x
		var fits_right := right + _card.size.x <= bounds.end.x
		if fits_right or left >= bounds.position.x:
			var side := Vector2(right if fits_right else left, target.get_center().y - _card.size.y * 0.5)
			_card.position = side.clamp(bounds.position, bounds.end - _card.size).round()
			return Vector2(-4 if fits_right else 4, 0)
	if target.size.y > 110:
		target = Rect2(point - Vector2(0, 22), Vector2(0, 44))
	var x := target.get_center().x if target.size.x < 320 else point.x
	var below := target.end.y + GAP + _card.size.y <= bounds.end.y
	var y := target.end.y + GAP if below else target.position.y - _card.size.y - GAP
	var origin := Vector2(x - _card.size.x * 0.5, y)
	_card.position = origin.clamp(bounds.position, bounds.end - _card.size).round()
	return Vector2(0, -4 if below else 4)
