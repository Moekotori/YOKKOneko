extends "res://components/dropdown/field.gd"
## Match the key filters while keeping the shared series popup and its keyboard controls.

const UI := preload("res://pages/song_select/palette.gd")

func _ready() -> void:
	super._ready()
	var rest := UI.panel(Color("ffffff0e"), 12, Color("c8ceff38"))
	var hover := UI.panel(Color("373952"), 12, Color("dce1ff70"))
	var opened := UI.panel(Color("412e48"), 12, UI.PINK)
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
