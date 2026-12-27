extends Timer
## Debounce selection changes and loop the selected song on the menu audio clock.

var _activity := preload("res://app/window_activity.gd").new()
var _preview: Node
var _bridge: Node
var _slot := -1
var _span := Vector2i.ZERO

func _ready() -> void:
	timeout.connect(_tick)

func bind(preview: Node, bridge: Node) -> void:
	_preview = preview
	_bridge = bridge

func select(slot: int) -> void:
	_slot = slot
	refresh()

func refresh() -> void:
	_span = Vector2i.ZERO
	if _slot >= 0 and not _blocked():
		start()

func clear() -> void:
	stop()
	_slot = -1
	_span = Vector2i.ZERO
	if _preview:
		_preview.StopPreview()

func _blocked() -> bool:
	return _activity.suspended or (not _activity.focused and _preview.ExclusivePreview())

func _notification(what: int) -> void:
	if not _activity or not _activity.update(what) or _slot < 0:
		return
	if _blocked():
		stop()
		_preview.StopPreview()
	elif is_stopped():
		refresh()

func _tick() -> void:
	if _span == Vector2i.ZERO:
		_span = _bridge.PreviewSong(_preview, _slot)
		if _span == Vector2i.ZERO:
			clear()
		return
	if _preview.Busy():
		return
	var duration: float = _preview.Duration() * 1000.0
	var end := minf(duration, _span.y)
	if end <= _span.x or _preview.ErrorMessage():
		stop()
	elif _preview.Position() * 1000.0 >= end:
		_preview.Seek(_span.x / duration)
