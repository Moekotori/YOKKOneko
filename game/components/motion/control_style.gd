extends Node
## Stateless styling hook for native controls, including dynamically created rows.
## Allocate the feedback only on first use. Custom menu buttons own their animation.
const PopupFade := preload("res://components/motion/popup_fade.gd")
const Feedback := preload("res://components/motion/control_feedback.gd")
const KEY := &"_control_feedback"

func _enter_tree() -> void:
	get_tree().node_added.connect(_added)

func _exit_tree() -> void:
	get_tree().node_added.disconnect(_added)

func _added(node: Node) -> void:
	if node is Window:
		if not node is FileDialog and node.theme_type_variation != &"TooltipPanel" and not node.is_node_ready():
			node.ready.connect(_window_ready.bind(node), CONNECT_ONE_SHOT)
		return
	if node is Button or node is LineEdit or node is Slider:
		if "motion" in node or "motion_enabled" in node or "_motion" in node:
			return
	elif not (node is BaseButton and not node.get_script()):
		return
	# A duplicated row copies metadata, but needs its own connections.
	if node.has_meta(KEY) and node.get_meta(KEY).target == node:
		return
	var start := _start.bind(node, false)
	if node.focus_entered.is_connected(start):
		return
	node.focus_entered.connect(start)
	node.mouse_entered.connect(start)
	if node is BaseButton:
		node.button_down.connect(_start.bind(node, true))
	elif node is Slider:
		node.drag_started.connect(_start.bind(node, true))

func _window_ready(window: Window) -> void:
	if window.is_embedded():
		window.add_child(PopupFade.new(), false, Node.INTERNAL_MODE_BACK)

func _start(control: Control, down: bool) -> void:
	var start := _start.bind(control, false)
	control.focus_entered.disconnect(start)
	control.mouse_entered.disconnect(start)
	if control is BaseButton:
		control.button_down.disconnect(_start.bind(control, true))
	elif control is Slider:
		control.drag_started.disconnect(_start.bind(control, true))
	control.set_meta(KEY, Feedback.new(control, down))
