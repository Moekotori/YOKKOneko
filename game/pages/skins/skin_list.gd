extends RefCounted
## Keep the source visible even when a long skin name is clipped.

static func source(item: Dictionary) -> String:
	return "DEFAULT" if item.format == "YOKKO" else item.format

static func title_for(item: Dictionary, counts: Dictionary, include_source: bool) -> String:
	var label := source(item)
	var title := "[%s]  %s" % [label, item.name]
	var number := int(counts.get(title, 0)) + 1
	counts[title] = number
	var prefix := "[%s]  " % label if include_source or item.format == "YOKKO" else ""
	return prefix + ("%d · " % number if number > 1 else "") + item.name
