extends BaseButton

signal activated
const UI := preload("res://pages/song_select/palette.gd")
var level := -1
var _data: Dictionary
var _selected := false
var _motion := true
var _tone := Color.WHITE
var _move: Tween
var _panel: StyleBoxFlat
var _hover := UI.panel(Color("ffffff12"), 15)
var _light: Tween
var _entry: Tween
var _offset := 0.0:
	set(value):
		_offset = value
		queue_redraw()
var _over := 0.0:
	set(value):
		_over = value
		_hover.bg_color = Color(_tone, 0.115 * value)
		$Name.position.x = (255.0 if _data.get("scratch", false) else 216.0) + value * 7
		queue_redraw()
var _fill := 1.0:
	set(value):
		_fill = value
		queue_redraw()

func _ready() -> void:
	mouse_entered.connect(_highlight.bind(1.0))
	mouse_exited.connect(_highlight.bind(0.0))
	button_down.connect(queue_redraw)
	button_up.connect(queue_redraw)

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and event.pressed and event.double_click and _selected:
		accept_event()
		activated.emit()

func _highlight(value: float) -> void:
	if _light:
		_light.kill()
	if _motion:
		_light = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_light.tween_property(self, "_over", value, 0.16)
	else:
		_over = value

func configure(item: Dictionary, index: int, selected: bool, motion: bool, skin: Dictionary = {}) -> void:
	var fresh: bool = _data.get("index", -1) != item.index
	_data = item
	level = index
	_motion = motion
	_selected = selected
	_tone = UI.chart_tone(item.level, item.unit, item.keys)
	$Name.text = item.version
	$Name.position.x = (255.0 if item.get("scratch", false) else 216.0) + _over * 7
	$Name.size.x = 472.0 - $Name.position.x
	$Name.add_theme_font_size_override("font_size", 21 if item.version.length() > 18 else 23)
	tooltip_text = "%dK   /   %s    ·    %s" % [item.keys, item.version, tr("select.double_play")] if item.version.length() > 18 else ""
	if item.get("star_system", ""):
		tooltip_text += ("\n" if tooltip_text else "") + "%s  %.2f" % [item.star_system, item.level]
		if item.source_level > 0:
			tooltip_text += "    ·    %s  %.2f" % [item.source_unit, item.source_level]
	if fresh or not motion:
		if _light:
			_light.kill()
		_over = 1.0 if is_hovered() else 0.0
		if _entry:
			_entry.kill()
		if motion:
			_entry = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
			_entry.tween_property(self, "_fill", 1.0, 0.38).from(0.0)
		else:
			_fill = 1.0
	$Name.self_modulate = skin.get("level_text", Color.WHITE)
	if skin.has("selection_layout"):
		var radius := int(skin.selection_layout["Difficulty.CornerRadius"])
		_panel = UI.panel(skin.level_selected if selected else skin.level_paper, radius, _tone if selected else Color.TRANSPARENT)
	elif selected:
		_panel = UI.panel(Color("262338f2").lerp(_tone, 0.19), 16, _tone, 2, Color(_tone, 0.24), 10)
	else:
		_panel = UI.panel(Color("25273cea"), 16, Color("e9edff12"))
	queue_redraw()

func retire(animate: bool, order: int) -> void:
	if not visible or disabled:
		return
	if _move:
		_move.kill()
	disabled = true
	mouse_filter = MOUSE_FILTER_IGNORE
	if not animate:
		hide()
		return
	_move = create_tween().set_parallel().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_IN)
	_move.tween_property(self, "modulate:a", 0, 0.105).set_delay(order * 0.008)
	_move.tween_property(self, "position:x", position.x + 46, 0.135)
	_move.chain().tween_callback(hide)

func place(target: Vector2, stagger: int, glide: float, height_scale := 1.0) -> void:
	if _move:
		_move.kill()
	show()
	disabled = false
	mouse_filter = MOUSE_FILTER_STOP
	_offset = glide if _motion else 0.0
	pivot_offset = Vector2(12, 31 if height_scale == 1 else 0)
	scale.y = height_scale
	if not _motion:
		position = target
		modulate.a = 1.0
		return
	var delay := 0.0
	if stagger >= 0:
		position = target + Vector2(66, -13)
		modulate.a = 0.0
		delay = 0.028 * (stagger + 1)
	_move = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
	_move.tween_property(self, "position", target, 0.24).set_delay(delay)
	_move.tween_property(self, "modulate:a", 1.0, 0.15).set_delay(delay)
	if stagger >= 0:
		_move.tween_property(self, "scale:y", height_scale, 0.29).from(0.76 * height_scale).set_delay(delay)
	if not is_zero_approx(glide):
		_move.tween_property(self, "_offset", 0.0, 0.22).set_trans(Tween.TRANS_BACK)

func _draw() -> void:
	if _data.is_empty():
		return
	var box := Rect2(Vector2.ZERO, size)
	draw_style_box(_panel, box)
	if _over > 0.0:
		draw_style_box(_hover, box)
	if is_pressed():
		draw_rect(Rect2(7, 9, 4, 44), _tone)
	if _selected:
		draw_set_transform(Vector2(0, _offset))
		draw_colored_polygon(PackedVector2Array([Vector2(-35, 16), Vector2(-11, 31), Vector2(-35, 46), Vector2(-29, 31)]), _tone)
		draw_colored_polygon(PackedVector2Array([Vector2(-38, 11), Vector2(-5, 31), Vector2(-38, 51), Vector2(-28, 31)]), Color(_tone, 0.15))
		draw_set_transform(Vector2.ZERO)
		draw_rect(Rect2(3, 12, 3, 38), Color(_tone, 0.65))
	UI.badge(self, Rect2(16, 13, 98, 36), _data)
	UI.icon(self, "piano", Vector2(151, 31), 26, UI.LIGHT)
	var disc: bool = _data.get("scratch", false)
	var mode: String = _data.layout if disc else "%dK" % _data.keys
	draw_string(get_theme_font("body", "Song"), Vector2(171, 39), mode, HORIZONTAL_ALIGNMENT_LEFT, 80 if disc else 43, 18 if disc else 21, UI.PINK if disc else UI.LIGHT)
	for i in 10:
		var x := 494 + i * 12
		var color := _tone if i < roundi(_data.level) else Color("edeaff1c")
		color.a *= clampf(_fill * 12.0 - i, 0, 1)
		draw_colored_polygon(PackedVector2Array([Vector2(x, 40), Vector2(x + 8, 40), Vector2(x + 14, 22), Vector2(x + 6, 22)]), color)
	UI.rank(self, _data.grade, Vector2(699, 31), 35)
