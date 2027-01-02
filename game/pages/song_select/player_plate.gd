extends Button
## The profile owns presentation only. Saved names and portraits come from the profile page.

var _available := 190.0

func _ready() -> void:
	_fit()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_fit()

func fit_width(available: float) -> void:
	_available = available
	_fit()

func set_avatar(texture: Texture2D) -> void:
	$Avatar.texture = texture

func set_player_name(value: String) -> void:
	var nickname: Label = $Nickname
	nickname.auto_translate_mode = AUTO_TRANSLATE_MODE_INHERIT if value.is_empty() else AUTO_TRANSLATE_MODE_DISABLED
	nickname.text = "profile.player" if value.is_empty() else value
	_fit()

func _fit() -> void:
	var label: Label = $Nickname
	label.visible = _available >= 154
	if label.visible:
		var text := tr(label.text) if label.can_auto_translate() else label.text
		var width := label.get_theme_font("font").get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1,
				label.get_theme_font_size("font_size")).x
		size.x = minf(_available, label.offset_left + ceilf(width) - label.offset_right)
		$Avatar.position.x = 19
	else:
		size.x = minf(_available, 79)
		$Avatar.position.x = (size.x - $Avatar.size.x) * 0.5
	queue_redraw()

func _draw() -> void:
	var portrait: Rect2 = $Avatar.get_rect()
	var radius := portrait.size.x * 0.5
	draw_circle(portrait.get_center(), radius, Color("e5e7f5"), true, -1, true)
	if is_hovered() and not disabled:
		draw_arc(portrait.get_center(), radius + 2.5, 0, TAU, 64, Color.WHITE, 1.5, true)
