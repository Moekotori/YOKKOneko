extends ColorRect
@onready var _heading_size: int = $Card/Heading.get_theme_font_size("font_size")
## Button captions stay accessible even when the imported artwork is transparent.

func pause_skin(field: Control) -> Dictionary:
	var skin := {}
	for key in ["pause", "resume", "retry", "quit"]:
		skin[key] = field.InterfaceTexture(key)
	return skin

func apply_skin(field: Control, state: String) -> void:
	var results := state == "results"
	$Artwork.texture = field.InterfaceTexture("results") if results else null
	$Artwork.stretch_mode = TextureRect.STRETCH_SCALE if results and field.HasResultBackdrop() else TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	$Card/Heading.self_modulate = field.ResultHeadingColor() if results else Color.WHITE
	var font_size: int = field.ResultHeadingSize() if results else 0
	$Card/Heading.add_theme_font_size_override("font_size", font_size if font_size > 0 else _heading_size)
	$Card/HeadingArt.texture = field.InterfaceTexture("title") if results else null
	$Card/Heading.visible = $Card/HeadingArt.texture == null
	_button($Card/Continue, field.InterfaceTexture("again") if results else null)
	_button($Card/Return, field.InterfaceTexture("back") if results else null)

func show_failure(field: Control) -> void:
	var background: Texture2D = field.InterfaceTexture("fail")
	if background:
		$Artwork.texture = background
		$Artwork.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED

func _button(button: Button, texture: Texture2D) -> void:
	button.expand_icon = true
	button.add_theme_constant_override("icon_max_width", 72)
	button.icon = texture
