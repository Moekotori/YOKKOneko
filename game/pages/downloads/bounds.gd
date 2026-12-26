extends HBoxContainer
## A pair of optional text inputs. Parsing and interval semantics live in ChartQuery.
signal committed(low: String, high: String)

@export var caption := "":
	set(value):
		caption = value
		if is_node_ready():
			$Caption.text = value
@export var fractional := false

func _ready() -> void:
	$Caption.text = caption
	for field: LineEdit in [$Lower, $Upper]:
		field.virtual_keyboard_type = LineEdit.KEYBOARD_TYPE_NUMBER_DECIMAL if fractional else LineEdit.KEYBOARD_TYPE_NUMBER
		field.text_submitted.connect(func(_value: String) -> void: field.release_focus())
		field.focus_exited.connect(_commit)

func present(bounds: Vector2, busy: bool) -> void:
	$Lower.editable = not busy
	$Upper.editable = not busy
	$Lower.text = _number(bounds.x)
	$Upper.text = _number(bounds.y)

func _number(value: float) -> String:
	return "" if value < 0 else String.num(value, 2).trim_suffix(".0")

func _commit() -> void:
	if is_visible_in_tree() and $Lower.editable:
		committed.emit($Lower.text.strip_edges(), $Upper.text.strip_edges())
