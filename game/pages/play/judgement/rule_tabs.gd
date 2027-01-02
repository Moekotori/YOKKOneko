extends HBoxContainer
## One continuous underline follows the selected rule, even when the target changes mid-slide.
const Motion := preload("res://components/motion/preference.gd")
const INSET := 20.0
@onready var _mark := preload("res://components/tab_motion.gd").new(self, Vector2.ZERO)
var _setting: Motion.Setting
var _selected: Control

func _ready() -> void:
	_mark.moved.connect(queue_redraw.unbind(1))
	sort_children.connect(_align)
	hidden.connect(_reset)

func _reset() -> void:
	_selected = null
	if _setting:
		_setting.stopped.disconnect(_mark.settle)
		_setting = null

func _exit_tree() -> void:
	_reset()

func select(index: int) -> void:
	var next := get_child(index) as Control
	if next == _selected:
		return
	if not _setting:
		_setting = Motion.of(self)
		_setting.stopped.connect(_mark.settle)
	var animate := _selected != null and _setting.enabled
	_selected = next
	for tab in get_children():
		tab.select_tab(tab == next, animate)
	_align(animate)

func _align(animate := false) -> void:
	if _selected and _selected.size.x > 2 * INSET:
		_mark.move_to(Vector2(_selected.position.x + INSET, _selected.size.x - 2 * INSET), animate)

func _draw() -> void:
	if _selected and _mark.bounds.y > 0:
		draw_rect(Rect2(_mark.bounds.x, size.y - 3, _mark.bounds.y, 3), Color.WHITE)
