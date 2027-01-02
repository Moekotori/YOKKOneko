extends Control

signal moment_requested(time_ms: int, practice: bool)
signal editing_changed(value: bool)
const Layout := preload("res://pages/play/results/board/layout.gd")
const NAMES := ["board.score", "board.accuracy", "board.combo", "board.grades", "board.timing",
	"board.history", "board.lanes", "board.holds"]
var layout: Layout
var editing := false
var reveal := 1.0:
	set(value):
		reveal = value
		if visible or value >= 1.0:
			_reveal_sheet(value)

const Reveal := preload("res://components/motion/reveal.gd")
@onready var _left_end: float = $Summary.offset_right
@onready var _surface_y: float = $Summary.position.y
@onready var _tools_in := Reveal.new($Toolbar)
@onready var _heading_in := Reveal.new($Header)

func _reveal_sheet(t: float) -> void:
	# Move only the backing panels. Tile transforms belong to the layout editor.
	var left := ease(clampf(t / 0.64, 0.0, 1.0), 0.3)
	var right := ease(clampf((t - 0.07) / 0.64, 0.0, 1.0), 0.3)
	$Summary.position.y = _surface_y + 22.0 * (1.0 - left)
	$Breakdown.position.y = _surface_y + 22.0 * (1.0 - right)
	$Breakdown.modulate.a = right
	for tile in layout.items:
		var origin: Vector2 = tile.position / $Canvas.size
		var delay := 0.06 + origin.x * 0.22 + origin.y * 0.26
		tile.modulate.a = ease(clampf((t - delay) / 0.46, 0.0, 1.0), 0.45)
	$Canvas/Timing.growth = ease(clampf((t - 0.29) / 0.62, 0.0, 1.0), 0.34)
	$Canvas/History.trace = ease(clampf((t - 0.32) / 0.68, 0.0, 1.0), 0.56)

func set_cover(texture: Texture2D) -> void:
	$Header/Cover.texture = texture

func _ready() -> void:
	layout = Layout.new($Canvas)
	_group_surfaces()
	$Handles.layout = layout
	$Handles.selection_changed.connect(_inspector)
	for caption: String in NAMES:
		%Pick.add_item(caption)
	%Pick.item_selected.connect($Handles.choose)
	$Header/Edit.pressed.connect(edit)
	%Smaller.pressed.connect($Handles.adjust.bind(-0.05))
	%Larger.pressed.connect($Handles.adjust.bind(0.05))
	%Visibility.pressed.connect($Handles.toggle)
	%Reset.pressed.connect(func() -> void:
		layout.reset()
		$Handles.choose(0)
	)
	%Cancel.pressed.connect(cancel)
	%Save.pressed.connect(save)
	$Canvas/History.moment_requested.connect(moment_requested.emit)

func present(result: Dictionary, performer: String, failure_heading: String) -> void:
	$Header/Heading.present(result)
	var context := PackedStringArray()
	for value: String in [result.get("artist", ""), result.get("layout", ""), result.get("version", ""), performer]:
		if value:
			context.append(value.replace("\n", " "))
	$Header/Context.text = "    ·    ".join(context)
	var message := ""
	if result.get("score_warning", "") or result.get("warning", ""):
		message = "studio.score_failed" if result.get("score_warning", "") else "studio.trace_failed"
	elif failure_heading and not result.get("watched", false):
		message = failure_heading
	elif result.get("goal_reached", 0.0) > 0.0:
		message = tr("goals.reached") % result.goal_reached
	$Header/Notice.text = message
	for item: Control in layout.items:
		item.present(result)

func edit() -> void:
	_set_editing(true)
	$Handles.choose(0)
	$Handles.grab_focus()

func cancel() -> void:
	if editing:
		layout.cancel()
		_set_editing(false)

func save() -> void:
	if layout.save(true) == OK:
		_set_editing(false)
	else:
		$Help.text = "studio.save_error"

func _group_surfaces() -> void:
	# A moved panel may span both columns. Keep its whole area on one surface.
	$Breakdown.visible = not editing and layout.fits_columns(_left_end, $Breakdown.offset_left)
	$Summary.offset_right = _left_end if $Breakdown.visible else $Canvas.size.x

func _set_editing(active: bool) -> void:
	editing = active
	_group_surfaces()
	var changed: bool = $Toolbar.visible != active
	$Header.visible = not active
	$Handles.visible = active
	$Toolbar.visible = active
	$Help.visible = active
	if changed:
		(_tools_in if active else _heading_in).play()
	$Help.text = "board.drag_hint"
	$Canvas.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED if active else Control.FOCUS_BEHAVIOR_INHERITED
	editing_changed.emit(active)
	if not active and is_visible_in_tree():
		$Header/Edit.grab_focus()

func _inspector() -> void:
	var index: int = $Handles.selected
	var item := layout.items[index]
	%Pick.select(index)
	%Scale.text = "%d%%" % roundi(item.scale.x * 100)
	%Visibility.disabled = item.visible and layout.visible_count() == 1
	%Visibility.text = "board.hide" if item.visible else "board.show"

func handle(event: InputEvent) -> bool:
	if not editing:
		return false
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_XBUTTON1 and event.pressed:
		cancel()
		return true
	if not event is InputEventKey or not event.pressed:
		return false
	if event.keycode == KEY_ESCAPE:
		cancel()
		return true
	if event.is_command_or_control_pressed() and event.keycode == KEY_S:
		save()
		return true
	return $Handles.handle(event)

func clear() -> void:
	cancel()
	$Header/Heading.clear()
	for item: Control in layout.items:
		item.present({})
