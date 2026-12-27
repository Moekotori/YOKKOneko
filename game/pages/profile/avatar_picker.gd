extends HBoxContainer
## The button stays available while the profile statistics are loading.
signal changed(texture: Texture2D)

@onready var _default: Texture2D = $Pick/Avatar.texture

func _ready() -> void:
	$Pick.pressed.connect(_browse)
	$Choose.file_selected.connect(_choose)
	$Reset.pressed.connect(_reset)
	$Store.Updated.connect(_updated)
	$Store.Failed.connect(_failed)
	_size_picker()
	_busy(true)
	$Store.Restore.call_deferred()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_size_picker()

func _size_picker() -> void:
	var button: Button = $Pick
	var font := button.get_theme_font("font")
	var width := font.get_string_size(tr(button.text), HORIZONTAL_ALIGNMENT_LEFT, -1, button.get_theme_font_size("font_size")).x
	button.custom_minimum_size.x = $Pick/Avatar.offset_right + 30 + width

func _browse() -> void:
	$Choose.filters = PackedStringArray(["*.png,*.jpg,*.jpeg,*.webp,*.bmp ; " + tr("avatar.images")])
	$Choose.popup_centered_ratio(0.75)

func _choose(path: String) -> void:
	if path.is_empty():
		return
	_busy(true)
	$Store.Choose(path)

func _reset() -> void:
	_busy(true)
	$Store.ResetAvatar()

func _busy(value: bool) -> void:
	$Pick.disabled = value
	$Reset.disabled = value

func _updated(texture: Texture2D) -> void:
	_busy(false)
	$Reset.visible = texture != null
	$Pick/Avatar.texture = texture if texture else _default
	changed.emit($Pick/Avatar.texture)

func _failed(message: String) -> void:
	_busy(false)
	if is_visible_in_tree():
		$Error.set_reasons(PackedStringArray([message]))
		$Error.popup_centered()
