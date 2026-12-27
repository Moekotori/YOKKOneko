extends ColorRect
## Keep the current combination accessible while editing another group or searching.
signal selected(key: String)

const ActiveTag := preload("res://pages/play/mods/active_tag.gd")

func display(keys: Array, current: String, buttons: Dictionary, drill_code: String) -> void:
	$Active.text = "mods.none" if keys.is_empty() else "mods.active"
	for tag in $Tags.get_children():
		$Tags.remove_child(tag)
		tag.queue_free()
	for key: String in keys:
		var tag := ActiveTag.new()
		if buttons.has(key):
			var tile = buttons[key]
			tag.code = tile.code
			tag.tooltip_text = tile.display_name
			tag.accent = tile.accent
			tag.stamp = tile.stamp
		else:
			tag.code = drill_code
			tag.tooltip_text = "drill." + drill_code
		tag.current = key == current
		tag.pressed.connect(selected.emit.bind(key))
		$Tags.add_child(tag)
