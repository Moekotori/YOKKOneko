extends RefCounted
## Pointer emphasis for a result action and any other area that invokes it.
const Response := preload("res://components/motion/response.gd")
const ACCENT := Color("97d9e4")
var amount: float:
	get: return _hover.amount
var pressure: float:
	get: return _press.amount
var _button: BaseButton
var _source: BaseButton
var _hover: Response
var _press: Response

func _init(button: BaseButton) -> void:
	_button = button
	_hover = Response.new(button)
	_press = Response.new(button)
	watch(button)
	button.button_down.connect(_press.press.bind(true))
	button.button_up.connect(_press.press.bind(false))

func watch(area: BaseButton) -> void:
	area.mouse_entered.connect(_enter.bind(area))
	area.mouse_exited.connect(_leave.bind(area))
	area.hidden.connect(_leave.bind(area))
	area.tree_exiting.connect(_leave.bind(area))

func _enter(area: BaseButton) -> void:
	if area.disabled or _button.disabled or not _button.is_visible_in_tree():
		return
	_source = area
	_hover.move(1.0, 0.13)

func _leave(area: BaseButton) -> void:
	if _source == area:
		_source = null
		_hover.move(0.0, 0.16)
