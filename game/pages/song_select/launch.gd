extends AnimationPlayer
## The picker stops processing as soon as a chart is chosen. Only this exit
## sequence stays live, behind the incoming field, while the preview stops.

@export var surface: Control
@onready var _page := get_parent() as Control

func _ready() -> void:
	animation_finished.connect(_page.hide.unbind(1))
	_page.resized.connect(cancel)

func start() -> void:
	if not _page.is_visible_in_tree():
		return
	_page.hidden.connect(_restore_picker, CONNECT_ONE_SHOT)
	_page.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	_page.pivot_offset = _page.size * 0.5
	surface.pivot_offset = surface.size * 0.5
	play(&"launch")
	advance(0.0)

func cancel() -> void:
	if is_playing():
		_page.hide()

func _restore_picker() -> void:
	seek(0.0, true)
	stop()
	_page.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_INHERITED

func _notification(what: int) -> void:
	if is_node_ready() and what in [NOTIFICATION_APPLICATION_PAUSED, NOTIFICATION_APPLICATION_FOCUS_OUT]:
		cancel()
