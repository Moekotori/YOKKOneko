extends ScrollContainer
## Reuse one page of cards. The project stretches a 1920-wide canvas even in a
## small window, so choose the number of columns using the actual window width.
signal inspect(index: int)
signal download(index: int)
signal visit(index: int)
const Card := preload("res://pages/downloads/offer.tscn")
var _stride := 0
var _anchor := -1

func _ready() -> void:
	get_window().size_changed.connect(_layout)
	resized.connect(_layout)
	_layout()

func _exit_tree() -> void:
	get_window().size_changed.disconnect(_layout)
	if get_tree().process_frame.is_connected(_restore_scroll):
		get_tree().process_frame.disconnect(_restore_scroll)

func _layout() -> void:
	var window := get_window().size
	var columns := 4 if window.x >= 1920 else (3 if window.x >= 1280 else 2)
	var count := 7 if window.y >= 1200 else (6 if window.y >= 800 else 5)
	var gap: int = %Rows.get_theme_constant("v_separation")
	var height := clampi(floori((size.y + gap) / count) - gap, 90, 168)
	if scroll_vertical > 0 and _stride > 0 and (_stride != height + gap or columns != %Rows.columns):
		if not get_tree().process_frame.is_connected(_restore_scroll):
			_anchor = roundi(float(scroll_vertical) / _stride) * %Rows.columns
			get_tree().process_frame.connect(_restore_scroll, CONNECT_ONE_SHOT)
	%Rows.columns = columns
	_stride = height + gap
	for card in %Rows.get_children():
		card.fit(columns, height)

func _restore_scroll() -> void:
	if _anchor >= 0:
		scroll_vertical = floori(float(_anchor) / %Rows.columns) * _stride
		_anchor = -1

func present(rows: Array, motion: bool) -> void:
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
	_layout()

func art(index: int) -> Texture2D:
	return %Rows.get_child(index).art()

func available(index: int) -> bool:
	return %Rows.get_child(index).visible

func set_art(index: int, texture: Texture2D) -> void:
	%Rows.get_child(index).set_art(texture)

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
	for card in %Rows.get_children():
		card.reset()
