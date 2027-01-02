extends MenuButton
## Skin transfers open above the library footer and share its palette.

const Menu := preload("res://components/dropdown/menu.gd")

@export var align_popup_right := false

func _ready() -> void:
	var popup := get_popup()
	Menu.attach(self, popup, true, align_popup_right)
	popup.theme = theme
	icon = Menu.THEME.get_icon("arrow_up", "OptionButton")
