extends HBoxContainer
## A draft until the owning picker commits it to the shared scroll preferences.
signal changed

var selected := 0

func _ready() -> void:
	for button: Button in get_children():
		button.pressed.connect(_choose.bind(button.get_index()))

func _choose(index: int) -> void:
	if selected != index:
		selected = index
		changed.emit()

func select(index: int) -> void:
	selected = index
	# Let ButtonGroup clear the old highlight, including after a cancelled draft.
	get_child(index).button_pressed = true

func set_busy(busy: bool) -> void:
	for button: Button in get_children():
		button.disabled = busy
