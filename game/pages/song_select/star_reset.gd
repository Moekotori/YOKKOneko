extends Button

const Face := preload("res://pages/song_select/filter_button.gd")

@export var restore_icon: Texture2D
@onready var _star := icon
@onready var _label := text

func _ready() -> void:
	add_theme_font_override("font", get_theme_font("strong", "Song"))
	var faces := {"disabled": Face.LABEL, "normal": Face.LABEL, "hover": Color("65425d"), "pressed": Color("784465")}
	for state: String in faces:
		var box := Face.face(faces[state])
		box.content_margin_left = 9
		box.content_margin_right = 12
		add_theme_stylebox_override(state, box)

func _has_point(point: Vector2) -> bool:
	return Rect2(Vector2.ZERO, size).has_point(Face.face_point(point, size.y))

func present(unlimited: bool, msd: bool) -> void:
	text = "MSD" if msd else _label
	disabled = unlimited
	icon = _star if unlimited else restore_icon
	mouse_default_cursor_shape = CURSOR_ARROW if unlimited else CURSOR_POINTING_HAND
	tooltip_text = "select.drag_stars" if unlimited else "select.reset_stars"
	accessibility_name = text if unlimited else "select.reset_stars"
