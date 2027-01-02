extends HBoxContainer

const PatternNames := preload("res://components/difficulty/pattern_names.gd")

func present(data: Dictionary) -> void:
	var primary: String = data.get("primary", "")
	var secondary: String = data.get("secondary", "")
	visible = not primary.is_empty()
	$Primary.text = PatternNames.key(primary)
	$Secondary.text = PatternNames.key(secondary)
	$Secondary.visible = not secondary.is_empty()
	$Separator.visible = $Secondary.visible
