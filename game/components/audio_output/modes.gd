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

func use_compact_layout() -> void:
	custom_minimum_size.y = 36
	_tabs.offset_bottom = -5
	$Indicator.offset_top = -3
	for tab: Button in _tabs.get_children():
		tab.text = preload("res://components/audio_output/endpoints.gd").NAMES[tab.get_index()]
		tab.add_theme_font_size_override("font_size", 15)
	$Tabs/Exclusive.tooltip_text = "audio.exclusive_output_hint"

func show_asio(available: bool) -> void:
	$Tabs/ASIO.visible = available

func set_motion(enabled: bool) -> void:
	motion_enabled = enabled
	if not enabled:
		$Indicator.settle()
