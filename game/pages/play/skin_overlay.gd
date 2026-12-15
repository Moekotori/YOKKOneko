extends ColorRect
## Button captions stay accessible even when the imported artwork is transparent.

func apply_skin(field: Control, state: String) -> void:
	var paused := state == "paused"
	var results := state == "results"
	$Artwork.texture = field.InterfaceTexture("pause" if paused else "results") if paused or results else null
	$Artwork.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED if paused else TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	$Card/HeadingArt.texture = field.InterfaceTexture("title") if results else null
	$Card/Heading.visible = $Card/HeadingArt.texture == null
	_button($Card/Continue, field.InterfaceTexture("resume" if paused else "again") if paused or results else null)
	_button($Card/Again, field.InterfaceTexture("retry") if paused else null)
	_button($Card/Return, field.InterfaceTexture("quit" if paused else "back") if paused or results else null)

func show_failure(field: Control) -> void:
	var background: Texture2D = field.InterfaceTexture("fail")
	if background:
		$Artwork.texture = background
		$Artwork.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED

func _button(button: Button, texture: Texture2D) -> void:
	button.expand_icon = true
	button.add_theme_constant_override("icon_max_width", 72)
	button.icon = texture
