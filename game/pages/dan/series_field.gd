extends "res://components/dropdown/field.gd"
## Match the key filters while keeping the shared series popup and its keyboard controls.

const UI := preload("res://pages/song_select/palette.gd")
const Filter := preload("res://pages/song_select/filter_button.gd")

func _ready() -> void:
	super._ready()
	var rest := Filter.face(Filter.SURFACE)
	var hover := Filter.face(Color("41455c"))
	var opened := Filter.face(Color("412e48"), UI.PINK)
	for style in [rest, hover, opened]:
		style.content_margin_left = 49
		style.content_margin_right = 18
	add_theme_stylebox_override("normal", rest)
	add_theme_stylebox_override("disabled", rest)
	add_theme_stylebox_override("hover", hover)
	add_theme_stylebox_override("pressed", opened)
	add_theme_stylebox_override("hover_pressed", opened)
	add_theme_constant_override("arrow_margin", 17)

func _draw() -> void:
	UI.icon(self, "stack", Vector2(25, size.y * 0.5), 21, UI.PINK if selected > 0 else UI.MUTED)

func _has_point(point: Vector2) -> bool:
	return Rect2(Vector2.ZERO, size).has_point(Filter.face_point(point, size.y))
