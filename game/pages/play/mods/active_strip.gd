extends ColorRect
## Keep the current combination accessible while editing another group or searching.
signal selected(key: String)

const ActiveTag := preload("res://pages/play/mods/active_tag.gd")

var _tags: Dictionary[String, ActiveTag] = {}

func display(keys: Array, current: String, buttons: Dictionary, drill_code: String) -> void:
	$Active.text = "mods.none" if keys.is_empty() else "mods.active"
	for key: String in _tags.keys():
		if key not in keys:
			var old := _tags[key]
			$Tags.remove_child(old)
			old.queue_free()
			_tags.erase(key)
	# Keep each active tag, its focus and any running reveal across model refreshes.
	for i in keys.size():
		var key: String = keys[i]
		var fresh := not _tags.has(key)
		if fresh:
			_tags[key] = ActiveTag.new()
		var tag := _tags[key]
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
		tag.accessibility_name = tag.tooltip_text
		if fresh:
			tag.pressed.connect(selected.emit.bind(key))
			$Tags.add_child(tag)
			tag.enter()
		if tag.get_index() != i:
			$Tags.move_child(tag, i)
		tag.queue_redraw()
