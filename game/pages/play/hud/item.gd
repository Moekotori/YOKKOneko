extends Button
signal visibility_requested
signal remove_requested
const Profiles := preload("res://app/hud_profiles.gd")

var _id := ""

func setup(id: String) -> void:
	_id = id
	_caption()
	$Glyph.glyph = Profiles.kind(id)
	$Delete.visible = id.contains("_")
	$Delete.pressed.connect(remove_requested.emit)
	if $Delete.visible:
		$Name.offset_right = -110
	$Eye.pressed.connect(visibility_requested.emit)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and not _id.is_empty():
		_caption()

func _caption() -> void:
	$Name.text = Profiles.caption(_id)
	accessibility_name = $Name.text

func sync(selected: bool, shown: bool, edited: bool) -> void:
	set_pressed_no_signal(selected)
	var ink := get_theme_color("accent", "HudEditor") if selected else Color("e0e0e3" if shown else "a0a1aa")
	$Glyph.modulate = ink if selected else Color(ink, 0.77)
	$Name.modulate = ink
	$Mark.visible = edited and not $Delete.visible
	$Eye/Icon.glyph = "eye" if shown else "hidden"
	$Eye/Icon.modulate = ink if shown else Color("85858c")
	$Eye.tooltip_text = tr("hud.hide" if shown else "hud.show") % $Name.text
	$Eye.accessibility_name = $Eye.tooltip_text
