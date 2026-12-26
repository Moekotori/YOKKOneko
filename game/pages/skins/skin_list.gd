extends RefCounted
## Keep the source visible even when a long skin name is clipped.

static func add(list: ItemList, item: Dictionary, counts: Dictionary) -> int:
	var title := "[%s]  %s" % [item.format, item.name]
	var number := int(counts.get(title, 0)) + 1
	counts[title] = number
	if number > 1:
		title = "[%s]  %d · %s" % [item.format, number, item.name]
	var row := list.add_item(title)
	list.set_item_metadata(row, item)
	list.set_item_tooltip(row, title + ("  ·  " + item.author if item.author else ""))
	return row
