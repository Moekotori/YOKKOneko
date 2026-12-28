extends VBoxContainer
## Text is already localized by the owner. Only an explicit tab starts a shortcut column.
const MAX_WIDTH := 438.0
const MAX_LINES := 10

func present(message: String) -> void:
	var lines := message.strip_edges().split("\n", false, MAX_LINES)
	var start := 0
	while start < lines.size() and not lines[start].contains("\t"):
		start += 1
	var end := start
	while end < mini(lines.size(), MAX_LINES):
		if not _add_action(lines[end]):
			break
		end += 1
	var rows := end - start
	if rows and ($Actions.get_combined_minimum_size().x > MAX_WIDTH or (start > 1 and end < lines.size())):
		rows = 0
	$Actions.visible = rows > 0
	if $Actions.visible:
		# Preserve the order of a heading, a shortcut group and any explanatory text.
		if start:
			move_child($Actions, 1 if start == 1 else -1)
		lines = lines.slice(0, start) + lines.slice(end)
	var first := 0
	$Title.visible = not lines.is_empty() and (not $Actions.visible or start > 0)
	if $Title.visible:
		_fill($Title, lines[0], MAX_LINES if lines.size() == 1 else 3)
		first += 1
	$Details.visible = first < lines.size()
	if $Details.visible:
		_fill($Details, "\n".join(lines.slice(first)), maxi(1, MAX_LINES - first - rows))

func _add_action(line: String) -> bool:
	# Imported metadata can contain tabs too. Never allocate keys for an arbitrary list.
	if line.count("\t") != 1:
		return false
	var caption := line.get_slice("\t", 0).strip_edges()
	var keys := line.get_slice("\t", 1).strip_edges()
	if not caption or not keys or caption.length() > 60 or keys.length() > 48 or keys.count(" / ") > 2:
		return false
	var name_label := _label($Actions, &"TooltipLabel", caption)
	name_label.size_flags_horizontal = SIZE_EXPAND_FILL
	var shortcuts := HBoxContainer.new()
	shortcuts.add_theme_constant_override("separation", 6)
	shortcuts.size_flags_horizontal = SIZE_SHRINK_END
	$Actions.add_child(shortcuts)
	for key in keys.split(" / ", false):
		if shortcuts.get_child_count():
			_label(shortcuts, &"Divider", "/")
		var cap := _label(shortcuts, &"ShortcutKey", key)
		cap.custom_minimum_size.x = 29
		cap.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	return true

func _label(parent: Control, kind: StringName, value: String) -> Label:
	var label := Label.new()
	label.auto_translate_mode = AUTO_TRANSLATE_MODE_DISABLED
	label.theme_type_variation = kind
	label.text = value
	label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	parent.add_child(label)
	return label

func _fill(label: Label, value: String, limit: int) -> void:
	label.text = value.replace("\t", "   ")
	var width := label.get_combined_minimum_size().x
	label.max_lines_visible = limit
	label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	label.custom_minimum_size.x = minf(width, MAX_WIDTH)
	label.size.x = label.custom_minimum_size.x
	if width > MAX_WIDTH:
		label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
