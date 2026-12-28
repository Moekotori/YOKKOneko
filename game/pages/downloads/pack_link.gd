extends BaseButton
## In a pack the footer links to the parent track list, showing the current position.
const Style := preload("res://pages/downloads/style.gd")
const UI := preload("res://pages/song_select/palette.gd")
var _title := ""
var _position := ""
var _progress := 0.0
var _pending := false
var _over := UI.panel(Color("ffffff0d"), 10)

@onready var _feedback := preload("res://components/motion/control_feedback.gd").new(self)

func _ready() -> void:
	for event in [mouse_entered, mouse_exited, focus_entered, focus_exited]:
		event.connect(queue_redraw)

func present(context: Dictionary) -> void:
	_title = context.title
	_position = "%02d  /  %02d" % [context.position + 1, context.total]
	_progress = float(context.position + 1) / context.total
	_pending = false
	show()
	_describe()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and _position:
		_describe()

func _describe() -> void:
	tooltip_text = tr("download.tracklist") + "    " + _title
	accessibility_name = tooltip_text + "    " + _position
	queue_redraw()

func loading() -> void:
	_pending = true
	queue_redraw()

func _draw() -> void:
	var hot := is_hovered() or has_focus(true)
	if hot:
		draw_style_box(_over, Rect2(Vector2.ZERO, size))
	var y := size.y * 0.5
	var width := size.x - 244
	var color := Color.WHITE if hot else Style.TEXT
	var font := get_theme_font("strong", "Song")
	UI.icon(self, "stack", Vector2(37, y), 34, Style.ACCENT)
	draw_string(font, Vector2(78, y + 3), tr("download.tracks_loading") if _pending else _title,
		HORIZONTAL_ALIGNMENT_LEFT, width, 23, color)
	draw_string(font, Vector2(size.x - 142, y + 9), _position, HORIZONTAL_ALIGNMENT_CENTER, 125, 23, Style.ACCENT)
	draw_line(Vector2(78, y + 19), Vector2(78 + width, y + 19), Color("ffffff26"), 3, true)
	draw_line(Vector2(78, y + 19), Vector2(78 + width * _progress, y + 19), Style.ACCENT, 3, true)
