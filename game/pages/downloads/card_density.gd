extends HBoxContainer
## The two pictograms represent the height and spacing of cards.
signal changed(compact: bool)
const Style := preload("res://pages/downloads/style.gd")
var _plate := Style.UI.panel(Color(Style.ACCENT, 0.13), 8)

func _ready() -> void:
	for button: BaseButton in get_children():
		button.draw.connect(_icon.bind(button))
		button.toggled.connect(func(pressed: bool) -> void:
			if pressed:
				changed.emit(button == $Compact))

func _icon(button: BaseButton) -> void:
	var compact := button == $Compact
	var color := Style.ACCENT if button.button_pressed else Style.DIM
	if button.is_hovered() or button.has_focus(true):
		color = Color.WHITE
	var rect := Rect2((button.size - Vector2(44, 37)) * 0.5, Vector2(44, 37))
	if button.button_pressed:
		button.draw_style_box(_plate, rect)
	if button.has_focus(true):
		button.draw_rect(rect, Style.ACCENT, false, 1.5)
	var origin := (button.size * 0.5).round() - Vector2(10, 8)
	if compact:
		for row in 3:
			button.draw_rect(Rect2(origin + Vector2(0, row * 6.5), Vector2(20, 3)), color)
	else:
		for row in 2:
			for col in 2:
				button.draw_rect(Rect2(origin + Vector2(col * 11, row * 9), Vector2(9, 7)), color)
