extends RefCounted
## Keep the source visible even when a long skin name is clipped.

static func title_for(item: Dictionary, counts: Dictionary, include_source: bool) -> String:
	var title := "[%s]  %s" % [item.format, item.name]
	var number := int(counts.get(title, 0)) + 1
	counts[title] = number
	var prefix := "[%s]  " % item.format if include_source else ""
	return prefix + ("%d · " % number if number > 1 else "") + item.name
