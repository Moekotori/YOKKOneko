extends ColorRect
## All result pages share one full-window crop behind the score sheet.

signal failure_skipped

const FALLBACK := preload("res://assets/home/seaside.png")
const PageTurn := preload("res://components/transitions/page_turn.gd")
const Motion := preload("res://components/motion/preference.gd")
var _first := Vector2.ZERO
var _last := Vector2.ZERO
@onready var card := $Card
@onready var report := $Report
var _hidden_rows: Array[Control] = []

func _ready() -> void:
	Motion.apply(self, true)
	Motion.of(self).stopped.connect($Entrance.finish)
	card.view_changing.connect($Entrance.finish)
	$Art.material.set_shader_parameter("soft", $Soft.get_texture())
	resized.connect(_frame_cover)
	resized.connect(_layout)
	hidden.connect(func() -> void:
		report.close(false)
		card.clear()
		_apply_cover(null))
	report.page_changed.connect(_switch_page)
	$Failure.gui_input.connect(_skip_pressed)
	$Fall.gui_input.connect(_skip_pressed)
	$Fall.coverage_changed.connect(func(opacity: float) -> void:
		self_modulate.a = 1.0 if opacity >= 1.0 else 0.0
		$Art.modulate.a = opacity)
	$Rotation.visibility_changed.connect(_layout)
	$Rotation.resized.connect(_layout)
	$Rotation.size.x = $Card.size.x
	_layout()

func _switch_page() -> void:
	if report.visible:
		$Entrance.finish()
		for row: Control in [card, $DanReport, $Rotation]:
			if row.visible:
				_hidden_rows.append(row)
				row.hide()
	else:
		for row in _hidden_rows:
			row.show()
		_hidden_rows.clear()
	_layout()

func _frame_cover() -> void:
	$Soft.frame($Art.texture if $Art.visible else null, size)

func fit_safe_area(first: Vector2, last: Vector2) -> void:
	_first = first
	_last = last
	_layout()

func set_cover(texture: Texture2D) -> void:
	_apply_cover(texture if texture else FALLBACK)

func _apply_cover(texture: Texture2D) -> void:
	$Art.texture = texture
	_frame_cover()
	card.set_cover(texture)
	report.set_cover(texture)

func present(result: Dictionary, message: String, texture: Texture2D, motion: bool,
		frozen_field: Control = null) -> void:
	$Entrance.finish()
	report.close(false)
	$Art.visible = not result.is_empty()
	set_cover(texture)
	Motion.apply(self, motion)
	motion = Motion.of(self).enabled
	$Card.present(result, result.get("from_replay", false), message, motion)
	$DanReport.present(result.get("dan", {}), result.get("dan_songs", []))
	_layout()
	if motion and frozen_field:
		$Fall.field = frozen_field
		$Entrance.reveal(true, &"fall")
	elif motion and $Card.failure_heading:
		$Failure.present($Card.failure_heading)
		$Entrance.reveal(true, &"failure")
	elif not result.is_empty():
		$Entrance.reveal(motion)

func _skip_pressed(event: InputEvent) -> void:
	if event.is_pressed() and (event is InputEventScreenTouch or
			(event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT)):
		accept_event()
		_finish_failure()

func skip_failure(event: InputEventKey) -> bool:
	if not ($Fall.visible or $Failure.visible) or event.echo or event.get_modifiers_mask() != 0:
		return false
	# A stray 7K space press must not open the report under the notice.
	if event.keycode in [KEY_ENTER, KEY_KP_ENTER, KEY_SPACE]:
		_finish_failure()
		return true
	if event.keycode in [KEY_UP, KEY_DOWN, KEY_LEFT, KEY_RIGHT]:
		_finish_failure()
	return false

func _finish_failure() -> void:
	failure_skipped.emit()
	$Entrance.finish()
	PageTurn.finish(self)

func _layout() -> void:
	if not is_node_ready() or size.x <= 0 or size.y <= 0:
		return
	var available := size - _first - _last
	var sheet: Control = report if report.visible else card
	var rows: Array[Control] = [$DanReport, $Rotation]
	var gap := 18.0
	var height := sheet.size.y
	for row in rows:
		if row.visible:
			height += gap + row.size.y
	var zoom := clampf(minf((available.x - 64) / sheet.size.x, (available.y - 44) / height), 0.1, 1.0)
	var center := _first + available * 0.5
	sheet.scale = Vector2.ONE * zoom
	sheet.position = center - Vector2(sheet.size.x, height) * 0.5 * zoom
	var bottom := sheet.position.y + sheet.size.y * zoom
	for row in rows:
		if row.visible:
			row.scale = sheet.scale
			row.position = Vector2(center.x - row.size.x * 0.5 * zoom, bottom + gap * zoom)
			bottom = row.position.y + row.size.y * zoom
