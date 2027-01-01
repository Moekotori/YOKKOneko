extends LineEdit
## The grid keeps its original order. Enter favours an exact acronym or name.
signal filtered
var matches: Array[String] = []
var first := ""
var _items: Dictionary

func bind(items: Dictionary) -> void:
	_items = items
	text_changed.connect(_filter)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and active():
		_filter(text)

func reset() -> void:
	text = ""
	matches.clear()
	first = ""

func _filter(value: String) -> void:
	var term := _normal(value)
	matches.clear()
	first = ""
	if term:
		for item in _items.values():
			# Keep the player's UI language as a search alias for the English label.
			var names := [_normal(item.code), _normal(item.name), _normal(item.display_name),
				_normal(tr("mods." + item.code))]
			if names.any(func(alias: String) -> bool: return alias.contains(term)):
				matches.append(item.code)
				if not first or term in names:
					first = item.code
	filtered.emit()

func _normal(value: String) -> String:
	return value.to_lower().replace(" ", "").replace("-", "")

func refresh_matches() -> String:
	# LineEdit can defer text_changed until after a fast Enter in the same frame.
	_filter(text)
	return first

func active() -> bool:
	return not _normal(text).is_empty()

func toggle_focus() -> void:
	if has_focus():
		release_focus()
	else:
		grab_focus()
		select_all()
