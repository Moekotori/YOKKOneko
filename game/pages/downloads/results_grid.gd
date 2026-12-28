extends ScrollContainer
## Reuse one page of cards. The project stretches a 1920-wide canvas even in a
## small window, so choose the number of columns using the actual window width.
signal inspect(index: int)
signal download(index: int)
signal visit(index: int)
const Card := preload("res://pages/downloads/offer.tscn")
var _compact := false
var _motion := true
@onready var _layout_in := preload("res://components/motion/reveal.gd").new(%Rows)
var _stride := 0
var _anchor := -1
var _pending_rows := 0

func _ready() -> void:
	get_window().size_changed.connect(_layout)
	resized.connect(_layout)
	_layout()

func _exit_tree() -> void:
	get_window().size_changed.disconnect(_layout)
	if get_tree().process_frame.is_connected(_restore_scroll):
		get_tree().process_frame.disconnect(_restore_scroll)

func set_compact(value: bool) -> void:
	if _compact != value and _motion:
		_layout_in.play(0.52, 0.145)
	_compact = value
	%Rows.add_theme_constant_override("v_separation", 11 if value else 16)
	_layout()

func _layout() -> void:
	$Gutter.stop()
	var window := get_window().size
	var columns := 3 if window.x >= 1440 else 2
	var count := 4
	if _compact:
		columns = 4 if window.x >= 1920 else (3 if window.x >= 1152 else 2)
		count = 7 if window.y >= 1000 else 6
	var gap: int = %Rows.get_theme_constant("v_separation")
	var available: float = size.y + gap - $Gutter.get_theme_constant("margin_top") - $Gutter.get_theme_constant("margin_bottom")
	var height := clampi(floori(available / count) - gap, 94 if _compact else 154, 128 if _compact else 194)
	if scroll_vertical > 0 and _stride > 0 and (_stride != height + gap or columns != %Rows.columns):
		if not get_tree().process_frame.is_connected(_restore_scroll):
			_anchor = roundi(float(scroll_vertical) / _stride) * %Rows.columns
			get_tree().process_frame.connect(_restore_scroll, CONNECT_ONE_SHOT)
	%Rows.columns = columns
	_stride = height + gap
	for card in %Rows.get_children():
		card.fit(columns, height, _compact)
	# The first results can arrive while the parent container still has zero height.
	if _pending_rows > 0 and available > gap and is_visible_in_tree():
		var visible_rows := ceili((available - gap) / _stride)
		for i in mini(_pending_rows, columns * visible_rows):
			%Rows.get_child(i).reveal(minf(0.075, floorf(float(i) / columns) * 0.016))
		_pending_rows = 0

func _restore_scroll() -> void:
	if _anchor >= 0:
		scroll_vertical = floori(float(_anchor) / %Rows.columns) * _stride
		_anchor = -1

func present(rows: Array, motion: bool) -> void:
	$Gutter.motion = motion
	_motion = motion
	if not motion:
		_layout_in.finish()
	_anchor = -1
	scroll_vertical = 0
	for i in maxi(rows.size(), %Rows.get_child_count()):
		if i == %Rows.get_child_count():
			var entry := Card.instantiate()
			%Rows.add_child(entry)
			entry.inspect.connect(inspect.emit)
			entry.requested.connect(download.emit)
			entry.source_requested.connect(visit.emit)
		var card := %Rows.get_child(i)
		if i < rows.size():
			card.present(rows[i], motion)
		else:
			card.reset()
	_pending_rows = rows.size() if motion else 0
	_layout()

func art(index: int) -> Texture2D:
	return %Rows.get_child(index).art()

func available(index: int) -> bool:
	return %Rows.get_child(index).visible

func set_art(index: int, texture: Texture2D) -> void:
	%Rows.get_child(index).set_art(texture)

func show_job(index: int, state: String, busy: bool) -> void:
	%Rows.get_child(index).show_job(state, busy)

func lock(busy: bool) -> void:
	for card in %Rows.get_children():
		card.lock(busy)

func focus_card(index: int) -> void:
	var previous := scroll_vertical
	var card := %Rows.get_child(index) as Control
	var on_screen := get_global_rect().intersects(card.get_global_rect())
	card.grab_focus()
	# Follow-focus must not snap a partially visible row to the edge on return.
	if on_screen:
		scroll_vertical = previous

func saved(index: int, hide_installed: bool) -> void:
	var card := %Rows.get_child(index)
	if hide_installed:
		card.hide()
	else:
		card.mark_saved(true)

func clear() -> void:
	_anchor = -1
	_pending_rows = 0
	for card in %Rows.get_children():
		card.reset()
