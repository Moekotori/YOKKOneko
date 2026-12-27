extends ColorRect
## Keep the centre of the artwork above the song title. The detailed board
## and error page use only the subdued background colours.

const FALLBACK := preload("res://assets/home/seaside.png")
const PageTurn := preload("res://components/transitions/page_turn.gd")
var _first := Vector2.ZERO
var _last := Vector2.ZERO

func _ready() -> void:
	resized.connect(_layout)
	hidden.connect(func() -> void: $Art.texture = null)
	$Failure.skip_requested.connect(_finish_failure)
	$Card.summary_changed.connect(func(active: bool) -> void:
		$Art.material.set_shader_parameter("summary", active))
	$Rotation.visibility_changed.connect(_layout)
	$Rotation.resized.connect(_layout)
	$Rotation.size.x = $Card.size.x
	_layout()

func fit_safe_area(first: Vector2, last: Vector2) -> void:
	_first = first
	_last = last
	_layout()

func set_cover(texture: Texture2D) -> void:
	$Art.texture = texture if texture else FALLBACK

func present(result: Dictionary, retry_key: String, message: String, texture: Texture2D, motion: bool) -> void:
	$Entrance.finish()
	set_cover(texture)
	$Card.present(result, result.get("from_replay", false), retry_key, message, motion)
	$DanReport.present(result.get("dan", {}), result.get("dan_songs", []))
	_layout()
	if $Card.failed and motion:
		$Failure.present($Card.failure_heading)
		$Entrance.reveal(true, &"failure")
	elif not result.is_empty():
		$Entrance.reveal(motion)

func skip_failure(event: InputEventKey) -> bool:
	if not $Failure.visible or event.echo or event.get_modifiers_mask() != 0:
		return false
	# A stray 7K space press must not open the report under the notice.
	if event.keycode in [KEY_ENTER, KEY_KP_ENTER, KEY_SPACE]:
		_finish_failure()
		return true
	if event.keycode in [KEY_UP, KEY_DOWN, KEY_LEFT, KEY_RIGHT]:
		_finish_failure()
	return false

func _finish_failure() -> void:
	$Entrance.finish()
	PageTurn.finish(self)

func _layout() -> void:
	if not is_node_ready() or size.x <= 0 or size.y <= 0:
		return
	var available := size - _first - _last
	var sheet: Control = $Card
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
	var origin := sheet.position / size
	var span := sheet.size * zoom / size
	$Art.material.set_shader_parameter("sheet", Vector4(origin.x, origin.y, span.x, span.y))
	var bottom := sheet.position.y + sheet.size.y * zoom
	for row in rows:
		if row.visible:
			row.scale = sheet.scale
			row.position = Vector2(center.x - row.size.x * 0.5 * zoom, bottom + gap * zoom)
			bottom = row.position.y + row.size.y * zoom
