extends Timer

# Changing mouse_mode can replace the Windows Raw Input keyboard registration.
# Both shapes may appear under a stationary pointer when the skip button fades.
const SHAPES := [Input.CURSOR_ARROW, Input.CURSOR_POINTING_HAND]
var _blank: ImageTexture
var _hidden := false

func _ready() -> void:
	set_process_input(false)
	timeout.connect(_hide_cursor)
	if not OS.has_feature("mobile"):
		var image := Image.create_empty(1, 1, false, Image.FORMAT_RGBA8)
		image.fill(Color.TRANSPARENT)
		_blank = ImageTexture.create_from_image(image)

func set_active(active: bool) -> void:
	if not _blank or active == is_processing_input():
		return
	set_process_input(active)
	if active:
		start()
	else:
		stop()
		_restore_cursor()

func _input(event: InputEvent) -> void:
	if event is InputEventMouseMotion and event.relative != Vector2.ZERO:
		_restore_cursor()
		start()

func _hide_cursor() -> void:
	for shape in SHAPES:
		Input.set_custom_mouse_cursor(_blank, shape)
	_hidden = true

func _restore_cursor() -> void:
	if not _hidden:
		return
	for shape in SHAPES:
		Input.set_custom_mouse_cursor(null, shape)
	_hidden = false

func _exit_tree() -> void:
	_restore_cursor()
