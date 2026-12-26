extends Control
## A single cursor follows either the keyboard or the pointer.
var motion := true:
	set(enabled):
		motion = enabled
		if not enabled and _slide and _slide.is_running():
			choose(_selected, true)
var _selected := 0
var selected_entry: Button:
	get: return entries[_selected]
const Typography := preload("res://pages/home/navigation_type.gd")
const QuaverLayout := preload("res://pages/home/quaver_layout.gd")
var _grid: QuaverLayout
@export_enum("Audiowide", "中文标题", "Outfit") var type_style := 0
var _slide: Tween
@onready var entries: Array[Button] = [$Play, $Editor, $Online, $Download]
@onready var _stroke: Color = $Cursor/Stroke.color
var _skin: Dictionary = {}

func apply_skin(art: Dictionary) -> void:
	if _grid:
		_grid.restore()
		_grid = null
	_skin = art
	$Logo.apply_skin(art)
	if art.has("main_layout"):
		_grid = QuaverLayout.new($Logo, $Cursor, entries, art)
	$Cursor/Stroke.color = art.get("accent", _stroke)
	for row in entries:
		for state in ["normal", "hover", "pressed", "hover_pressed"]:
			var color: Color = art.get("action", Color("18263fe6") if _grid else Color.TRANSPARENT)
			if state != "normal":
				color = art.get("action_hover", color.lightened(0.12) if _grid else color)
			var style := StyleBoxFlat.new()
			style.bg_color = color
			style.set_corner_radius_all(int(art.get("corner", 0)))
			row.add_theme_stylebox_override(state, style)
	choose(_selected, true)

func arrange_grid(area: Vector2, inset: Vector2) -> void:
	if _grid:
		_grid.arrange(area, inset)
		$Cursor.position = entries[_selected].position

func _ready() -> void:
	for i in entries.size():
		var row := entries[i]
		for state in ["normal", "hover", "pressed", "focus", "hover_pressed"]:
			row.add_theme_stylebox_override(state, StyleBoxEmpty.new())
		row.mouse_entered.connect(_hover.bind(i))
		row.focus_entered.connect(choose.bind(i))
		row.pressed.connect(choose.bind(i))
		row.get_node("Caption").pivot_offset = Vector2(0, row.size.y * 0.5)
	apply_type(type_style)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		# Child labels receive the same notification after the menu.
		apply_type.call_deferred(type_style)

func apply_type(style: int) -> void:
	type_style = style
	Typography.apply(entries, style)
	if _grid:
		_grid.refresh()
	choose(_selected, true)

func _hover(index: int) -> void:
	var owner := get_viewport().gui_get_focus_owner()
	if owner != null and owner != entries[index]:
		owner.release_focus()
	choose(index)

func choose(index: int, immediate := false) -> void:
	if index == _selected and not immediate:
		return
	_selected = index
	if _slide:
		_slide.kill()
	_slide = null
	if motion and not immediate:
		_slide = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
	if _grid:
		_pose($Cursor, "position", entries[index].position)
	else:
		_pose($Cursor, "position:y", entries[index].position.y)
	for i in entries.size():
		var caption := entries[i].get_node("Caption") as Control
		var selected := i == index
		var ink := Color("#12399f") if selected else Color("#365178")
		if _grid:
			ink = _skin.get("accent", Color("1fbbff")) if selected else _skin.get("action_text", Color("d9e3f4"))
		ink = _skin.get("accent" if selected else "action_text", _skin.get("action_text", ink))
		_pose(caption, "modulate", ink)
		if _grid:
			continue
		var offset := 83.0
		var scale_factor := 1.0
		if type_style == 0:
			offset = 86.0 if selected else 70.0
			scale_factor = 1.0 if selected else 0.82
		var text_width := maxf(1.0, caption.get_combined_minimum_size().x)
		var available := maxf(1.0, entries[i].size.x - offset - 12.0)
		scale_factor = minf(scale_factor, available / text_width)
		if selected:
			_pose($Cursor, "size:x", offset + text_width * scale_factor + 6.0)
		_pose(caption, "scale", Vector2.ONE * scale_factor)
		_pose(caption, "position:x", offset)

# Align text and underline before the first frame of a new locale or skin.
func _pose(item: Control, property: NodePath, value: Variant) -> void:
	if _slide:
		_slide.tween_property(item, property, value, 0.17)
	else:
		item.set_indexed(property, value)

func navigate(event: InputEventKey) -> bool:
	if $Logo.listening:
		if event.keycode in [KEY_UP, KEY_DOWN, KEY_ENTER, KEY_KP_ENTER]:
			$Logo.expand()
			return true
		return false
	if _grid and event.keycode in [KEY_UP, KEY_DOWN, KEY_LEFT, KEY_RIGHT]:
		var delta := _grid.columns if event.keycode in [KEY_UP, KEY_DOWN] and _grid.columns == 2 else 1
		if event.keycode in [KEY_LEFT, KEY_UP]:
			delta = -delta
		entries[posmod(_selected + delta, entries.size())].grab_focus()
		return true
	if event.keycode in [KEY_UP, KEY_DOWN]:
		var step := 1 if event.keycode == KEY_DOWN else -1
		entries[posmod(_selected + step, entries.size())].grab_focus()
		return true
	if event.keycode in [KEY_ENTER, KEY_KP_ENTER] and not event.echo:
		entries[_selected].pressed.emit()
		return true
	return false
