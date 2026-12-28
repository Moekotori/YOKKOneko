extends Node
## Stateless styling hook. The viewport still owns hover delay, hit testing and dismissal.
const THEME := preload("res://components/tooltip/theme.tres")
const CONTENT := preload("res://components/tooltip/content.tscn")
const LAYER := preload("res://components/tooltip/layer.tscn")

func _enter_tree() -> void:
	get_tree().node_added.connect(_added)

func _exit_tree() -> void:
	get_tree().node_added.disconnect(_added)

func _added(node: Node) -> void:
	if node is PopupPanel and node.theme_type_variation == &"TooltipPanel":
		node.theme = THEME
		node.ready.connect(_prepare.bind(node), CONNECT_ONE_SHOT)

func _prepare(popup: PopupPanel) -> void:
	var source := popup.get_parent() as Control
	if not source or not popup.get_child_count():
		return
	var body := popup.get_child(0) as Control
	var message := ""
	if body is Label and body.theme_type_variation == &"TooltipLabel":
		message = body.atr(body.text)
		# Some labelled buttons supply just the binding, e.g. the settings tabs.
		if source is BaseButton and (message == "Enter" or (message.begins_with("Ctrl+") and message.length() <= 8)):
			var caption: String = source.text if source is Button else source.accessibility_name
			if caption:
				message = source.atr(caption) + "\t" + message
		# PopupPanel includes hidden children in its minimum size.
		body.clip_text = true
		body.max_lines_visible = 1
		body.hide()
		body = CONTENT.instantiate()
	# Embedded windows rasterize at the design size. Draw on the page canvas so
	# glyphs stay sharp at fractional scales. Native and nested windows keep their own coordinates.
	if popup.is_embedded() and source.get_viewport() == get_tree().root:
		popup.add_theme_stylebox_override("panel", StyleBoxEmpty.new())
		popup.min_size = Vector2i.ONE
		var layer := LAYER.instantiate()
		layer.custom_viewport = source.get_viewport()
		popup.add_child(layer)
		layer.attach(source, body)
	elif not body.get_parent():
		popup.add_child(body)
	if not message.is_empty():
		body.present(message)
