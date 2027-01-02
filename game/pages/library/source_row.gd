extends BaseButton

signal activated
const Source := preload("res://pages/library/source.gd")
const UI := preload("res://pages/song_select/palette.gd")
const ACCENT := Color("58e5ff")
const DIM := Color("a1a6b4")
var source: Source
var selected := false:
	set(value):
		selected = value
		queue_redraw()
var _highlight := UI.panel(Color("213640"), 6, Color("3fdcff88"))
var _rest := UI.panel(Color("ffffff08"), 6)
var _hover := preload("res://components/motion/response.gd").new(self)

func _ready() -> void:
	for event in [mouse_entered, mouse_exited, focus_entered, focus_exited]:
		event.connect(_feedback)

func bind(item: Source, index: int) -> void:
	source = item
	tooltip_text = source.path
	$Disc.press(index)
	refresh()

func refresh() -> void:
	$Name.text = source.title
	$Formats.text = source.format_list
	$Formats.visible = not $Formats.text.is_empty()
	$Name.position.y = 17 if $Formats.visible else 34
	$Path.position.y = 86 if $Formats.visible else 72
	$Active.position.y = $Name.position.y + 4
	$Name.offset_right = -485 if source.active else -320
	$Path.text = source.path
	$Songs.text = source.number("songs")
	$Charts.text = source.number("charts")
	$Active.visible = source.active
	accessibility_name = source.title + " " + source.path
	queue_redraw()

func _feedback() -> void:
	_hover.move(float(is_hovered() or has_focus(true)), 0.12, true)

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and event.double_click:
		activated.emit()
		accept_event()

func _draw() -> void:
	_rest.bg_color = Color(1,1,1,0.028 + 0.052 * _hover.amount)
	draw_style_box(_highlight if selected else _rest, Rect2(Vector2.ZERO, size))
	if selected:
		draw_rect(Rect2(0, 12, 4, size.y-24), ACCENT)
	UI.icon(self, "forward", Vector2(size.x - 32, size.y / 2), 20, ACCENT if selected else DIM)
