extends Control
## Keep the selected backend on the button group. Only user choices emit a change.
signal item_selected(index: int)
@onready var _tabs: HBoxContainer = $Tabs
@onready var _group: ButtonGroup = $Tabs/Shared.button_group
var motion_enabled := true
var selected: int:
	get: return _group.get_pressed_button().get_index()

func _ready() -> void:
	if OS.has_feature("mobile"):
		$Tabs/Shared.text = "AAudio" if OS.has_feature("android") else "RemoteIO"
		$Tabs/Exclusive.hide()
		$Tabs/ASIO.hide()
	$Tabs.sort_children.connect(_align.bind(false))
	_group.pressed.connect(_choose)

func select(index: int) -> void:
	var tab := _tabs.get_child(0 if OS.has_feature("mobile") else clampi(index, 0, 2)) as Button
	tab.button_pressed = true
	_align(false)

func _choose(button: BaseButton) -> void:
	_align(motion_enabled)
	item_selected.emit(button.get_index())

func _align(animate: bool) -> void:
	var tab := _group.get_pressed_button()
	$Indicator.move_to(tab.position.x, tab.size.x, animate)
