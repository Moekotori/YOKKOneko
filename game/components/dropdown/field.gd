extends OptionButton
## A single-choice field. Selection and item metadata stay on the OptionButton.

const Menu := preload("res://components/dropdown/menu.gd")
@export var prefer_above := false

func _ready() -> void:
	var popup := get_popup()
	Menu.attach(self, popup, prefer_above, alignment == HORIZONTAL_ALIGNMENT_RIGHT)
	popup.visibility_changed.connect(_sync_popup)
	if not fit_to_longest_item:
		clip_text = true
		text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS

func _sync_popup() -> void:
	var popup := get_popup()
	if popup.visible:
		add_theme_icon_override("arrow", Menu.THEME.get_icon("arrow_up", "OptionButton"))
		if selected >= 0 and not is_item_disabled(selected):
			popup.set_focused_item(selected)
	else:
		remove_theme_icon_override("arrow")
