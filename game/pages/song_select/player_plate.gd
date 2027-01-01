extends Button
## The profile owns presentation only. Saved names and portraits come from the profile page.

func _ready() -> void:
	resized.connect(_fit)
	_fit()

func set_avatar(texture: Texture2D) -> void:
	$Avatar.texture = texture

func set_player_name(value: String) -> void:
	var nickname: Label = $Nickname
	nickname.auto_translate_mode = AUTO_TRANSLATE_MODE_INHERIT if value.is_empty() else AUTO_TRANSLATE_MODE_DISABLED
	nickname.text = "profile.player" if value.is_empty() else value

func _fit() -> void:
	$Nickname.visible = size.x >= 154
	$Badge.visible = $Nickname.visible
	$Records.visible = size.x >= 292
	$Spark.visible = size.x >= 342
