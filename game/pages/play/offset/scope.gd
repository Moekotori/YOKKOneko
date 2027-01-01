extends Control
## One offset row. Only the selected row uses the shared fine-tuning controls.

signal selected
signal stepped(ms: int)
signal typed
signal committed

const Ruler := preload("res://pages/play/offset/ruler.gd")
@onready var entry: LineEdit = $Value
@onready var ruler: Ruler = $Ruler

func _ready() -> void:
	$Select.pressed.connect(func() -> void:
		$Select.set_pressed_no_signal(true)
		ruler.grab_focus()
	)
	$Unit.pressed.connect(func() -> void:
		entry.grab_focus()
		entry.select_all()
	)
	entry.focus_entered.connect(selected.emit)
	ruler.focus_entered.connect(selected.emit)
	ruler.value_changed.connect(func(value: float) -> void:
		selected.emit()
		stepped.emit(roundi(value))
	)
	entry.text_changed.connect(func(_text: String) -> void:
		if entry.has_focus() and is_visible_in_tree():
			typed.emit()
	)
	entry.focus_exited.connect(committed.emit)

func configure(key: String) -> void:
	$Select.text = "offset." + key
	$Select.tooltip_text = "offset.scope." + key
	ruler.accessibility_name = $Select.text
	ruler.tooltip_text = $Select.tooltip_text
	entry.accessibility_name = $Select.text

func display(ms: int, limits: Array, active: bool) -> void:
	$Select.set_pressed_no_signal(active)
	ruler.highlight(active)
	ruler.frame(ms, limits, false)
	if not active:
		entry.text = "%+d" % ms if ms else "0"
		entry.remove_theme_color_override("font_color")

func set_blocked(blocked: bool) -> void:
	ruler.editable = not blocked
	entry.editable = not blocked
	$Select.disabled = blocked
	$Unit.disabled = blocked
