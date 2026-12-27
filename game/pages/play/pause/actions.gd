extends Control
## The keyboard, pointer and default command all use the same focus indicator.

const Navigation := preload("res://pages/play/menu_navigation.gd")

@onready var _items := get_children()

func _ready() -> void:
	for item in _items:
		item.focus_entered.connect(_select.bind(item))
		item.focus_exited.connect(_reset)
	visibility_changed.connect(_reset.bind(true))
	_reset(true)

func _select(target: BaseButton, instant := false) -> void:
	for item in _items:
		item.highlight(item == target, instant)

func _reset(instant := false) -> void:
	_select($Continue, instant)

func navigate(event: InputEventKey) -> bool:
	return Navigation.handle(event, _items, $Continue)
