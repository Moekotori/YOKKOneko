extends Control

signal song_chosen(index: int)
signal level_chosen(index: int)
signal reset_requested
signal step_requested(delta: int)
signal drag_requested(pixels: float)
signal seek_requested(fraction: float)
signal window_changed
signal options_requested(row: int, level: int)

const CARD := preload("res://pages/song_select/song_card.tscn")
const Levels := preload("res://pages/song_select/difficulty_window.gd")
const Scroll := preload("res://pages/song_select/carousel_scroll.gd")
const SONG_STEP := 121
const GAP := Scroll.GAP
const LIST_X := 60.0
var _last := -1
var _active: BaseButton
var _following: BaseButton
var _drag := preload("res://pages/song_select/carousel_drag.gd").new()
var _scroll := Scroll.new()
var _cards: Array[BaseButton] = []
var _window := -1
var _anchor: BaseButton
var _pack_mode := false
var viewport_row: int:
	get: return roundi(_scroll.target)
var levels_folded := false
var _marked: BaseButton:
	get: return $Rows.marked
var _motion := true
var _covers := PackedInt32Array()
var _level_ids := PackedInt32Array()

func _ready() -> void:
	_drag.grabbed.connect(_grab)
	_drag.dragged.connect(drag_requested.emit)
	_drag.sought.connect(seek_requested.emit)
	_drag.options_requested.connect(options_requested.emit)
	_drag.released.connect(_settle)
	for i in 2 * Scroll.MAX_SPAN + 1:
		var card := CARD.instantiate()
		_cards.append(card)
		$Cards.add_child(card)
		card.hide()
		card.pressed.connect(_pick.bind(card, false))
		card.gui_input.connect(_options.bind(card, false))
		card.item_rect_changed.connect(_card_moved.bind(card))
	for row in $Rows.get_children():
		row.press_invalidated.connect(cancel_drag)
		row.pressed.connect(_pick.bind(row, true))
		row.gui_input.connect(_options.bind(row, true))
	$Reset.pressed.connect(reset_requested.emit)
	$More.pressed.connect(step_requested.emit.bind(1))
	$Less.pressed.connect(step_requested.emit.bind(-1))
	clear()

func _options(event: InputEvent, button: BaseButton, difficulty: bool) -> void:
	if event is InputEventMouseButton and event.pressed and not event.canceled and event.button_index == MOUSE_BUTTON_RIGHT:
		button.accept_event()
		var target := Vector2i(-1, button.level) if difficulty else Vector2i(button.row, -1)
		if is_processing_input():
			_drag.begin_seek(button.get_global_transform() * event.position, self, target)

func begin_seek(point: Vector2) -> void:
	if is_processing_input() and is_visible_in_tree():
		_drag.begin_seek(point, self)

func _pick(card: BaseButton, level: bool) -> void:
	if _drag.suppress_click:
		return
	if level:
		level_chosen.emit(card.level)
	else:
		song_chosen.emit(card.row)

func empty_state(collections: bool, return_to_songs: bool) -> void:
	$Empty.text = "select.empty"
	if collections:
		$Empty.text = "select.no_collections" if return_to_songs else "select.empty_collection"
	$Reset.set_icon("back" if return_to_songs else "library")
	$Reset.set_caption("select.return_songs" if return_to_songs else "select.reset")

func allow_drag(enabled: bool) -> void:
	cancel_drag()
	set_process_input(enabled)

func _notification(what: int) -> void:
	if what in [NOTIFICATION_WM_WINDOW_FOCUS_OUT, NOTIFICATION_APPLICATION_FOCUS_OUT,
			NOTIFICATION_APPLICATION_PAUSED, NOTIFICATION_DISABLED] \
			or (what == NOTIFICATION_VISIBILITY_CHANGED and not is_visible_in_tree()):
		cancel_drag()

func cancel_drag() -> void:
	_drag.cancel()

func page_step() -> int:
	return maxi(1, floori(size.y / (2.0 * SONG_STEP)))

func reset_browse(fold_levels := false) -> void:
	set_process(false)
	_scroll.reset()
	_anchor = null
	levels_folded = fold_levels

func prepare_refresh(count: int, difficulty_only: bool, same_selection: bool) -> void:
	if count == 0:
		reset_browse()
	elif not difficulty_only and viewport_row >= 0:
		# The cards still describe the previous batch, even if the preview is offscreen.
		for card in _cards:
			if card.visible and card.row == _window:
				_anchor = card
				break
	# Another rating batch can arrive between button down and button up.
	if same_selection and _drag.pending_tap:
		return
	_drag.cancel(_anchor != null)

func toggle_levels() -> void:
	reset_browse(not levels_folded)

func browse(step: float, current: int, count: int) -> void:
	if not _start_scroll(step, current, count, true):
		return
	_scroll.wheel(step, count)
	_update_scroll()

func drag(pixels: float, current: int, count: int) -> void:
	if not _start_scroll(-pixels, current, count):
		return
	_scroll.drag(pixels / get_global_transform().get_scale().y, count)
	_update_scroll()

func pan(rows: float, current: int, count: int) -> void:
	if not _start_scroll(rows, current, count, true):
		return
	# The trackpad already supplies a continuous gesture and its own momentum.
	_scroll.drag(-rows * _scroll.pitch, count)
	_update_scroll()

func seek(row: int, current: int, count: int) -> void:
	if not _start_scroll(row - current, current, count):
		return
	_scroll.seek(row)
	_update_scroll()

func _start_scroll(direction: float, current: int, count: int, wheel := false) -> bool:
	if viewport_row >= 0:
		return true
	if count < 2 or clampf(current + direction, 0.0, count - 1) == current:
		return false
	if not wheel:
		levels_folded = true
	_scroll.begin(current, _cards, not levels_folded and _marked != null)
	return true

func _settle(flick: int) -> void:
	if viewport_row >= 0:
		if flick:
			_scroll.fling(flick * _drag.flick_speed() / get_global_transform().get_scale().y)
		else:
			_scroll.release(0)
		_update_scroll()

func _grab() -> void:
	if viewport_row < 0:
		return
	# Tapping to brake a fling must not activate the song under the finger.
	if _scroll.coasting():
		_drag.suppress_click = true
	_scroll.stop()
	_update_scroll()

func _process(delta: float) -> void:
	_scroll.advance(delta)
	_update_scroll()

func _update_scroll() -> void:
	if not _motion:
		_scroll.snap()
	set_process(_scroll.moving())
	if _window != _scroll.window_row():
		window_changed.emit()
		return
	for card in _cards:
		if card.visible:
			card.position.y = _scroll.top(card.row)
			var height := _scroll.height(card.row)
			if card.size.y != height:
				card.fit_height(height)
			var opacity := _scroll.opacity(card.row)
			if card.modulate.a != opacity:
				card.modulate.a = opacity
	_fit_levels()

func _input(event: InputEvent) -> void:
	if is_visible_in_tree():
		_drag.handle(event, self, _motion)

func select_difficulty(catalog: Node, difficulty: int, info: Dictionary, chart: Dictionary, resolve: Callable) -> bool:
	# Returning from a scrolled window also needs to recenter the song cards.
	if levels_folded or (_window >= 0 and viewport_row < 0):
		return false
	# All visible levels are already in the outstanding rating request.
	var slot := _covers.find(_active.chart) if _active else -1
	if slot < 0 or not $Rows.select_visible(difficulty, chart):
		return false
	_covers[slot] = chart.index
	catalog.KeepCovers(_covers, chart.index)
	_bind_card(_active, catalog, _active.row, info, true, true, resolve)
	_show_count(difficulty, info.count)
	return true

func _bind_card(card: BaseButton, catalog: Node, row: int, data: Dictionary,
		selected: bool, expanded: bool, resolve: Callable) -> void:
	var art: Texture2D = resolve.call(data)
	var pending: bool = not art and catalog.ThumbnailPending(data.index)
	card.configure(row, data, selected, art, _motion, expanded, pending)

func _card_moved(card: BaseButton) -> void:
	# Explicit selections animate separately. During browsing both edges move
	# together, so fit the rows just once after positioning the entire window.
	if _window < 0 and (card == _active or card == _following):
		_fit_levels()

func _fit_levels() -> void:
	if not _active or not _marked:
		return
	var bottom := _following.position.y - GAP if _following else INF
	$Rows.fit_between(_active.position.y + _active.size.y, bottom)
	if $Count.visible:
		$Count.position = Vector2(4, $Rows.position.y + ($Rows.size.y - $Count.size.y) * 0.5)
		$Less.position = Vector2(8, $Count.position.y - 49)
		$More.position = Vector2(8, $Count.position.y + 43)

func _show_count(difficulty: int, total: int) -> void:
	var overflow := total > Levels.LIMIT
	$Less.visible = overflow and difficulty > 0
	$More.visible = overflow and difficulty < total - 1
	$Count.visible = overflow
	if overflow:
		$Count.text = "%d/%d" % [difficulty + 1, total]

func present(catalog: Node, count: int, position_index: int, difficulty: int, info: Dictionary,
		motion: bool, resolve: Callable, samples: Array, scrolling := false) -> void:
	_motion = motion
	var packs := info.has("kind")
	if packs != _pack_mode:
		clear()
		_pack_mode = packs
	var changed: bool = _last != info.get("id", -1)
	$Empty.visible = count == 0
	$Reset.visible = count == 0
	var browsing := viewport_row >= 0
	var total: int = 0 if levels_folded or info.get("standalone", false) else info.get("count", 0)
	var level_height := mini(Levels.LIMIT, total) * Levels.STEP
	_scroll.fit(size.y, count, level_height)
	if _anchor:
		var row: int = -1 if packs else catalog.LocateChart(_anchor.chart).x
		_scroll.reanchor(position_index, row if row >= 0 else _window, _anchor.position.y, count)
		_anchor = null
	if browsing and not motion:
		_scroll.snap()
		set_process(false)
	_window = _scroll.window_row() if browsing else -1
	var anchor := _window if browsing else position_index
	var row_height := Scroll.CARD_HEIGHT
	var center := roundf((size.y - level_height - row_height) * 0.5)
	# Only add the outer pair if both cards fit clear of the top search and footer.
	var span := 3 if count >= 7 and center >= 304.0 else 2
	var pitch := minf(SONG_STEP, floorf(center / span))
	if browsing:
		span = _scroll.span
		pitch = _scroll.pitch
	elif count < 5:
		center += clampf((2 * anchor + 1 - count) * 60.5, -115.0, 115.0)
	# Only a viewport shift guarantees unchanged row identities. Search batches,
	# settings and explicit selections always refresh data, even at the same index.
	var folding := levels_folded and _marked != null
	var previous: Dictionary[int, BaseButton] = {}
	if scrolling:
		for card in _cards:
			if card.visible:
				previous[card.row] = card
	var wanted := {}
	_covers.clear()
	for delta in range(-span, span + 1):
		var row := anchor + delta
		if row < 0 or row >= count:
			continue
		var top := center + delta * pitch
		if browsing:
			top = _scroll.top(row)
		elif delta > 0:
			top += row_height + level_height + GAP - pitch
		if not browsing and (top < -52 or top > size.y - 55):
			continue
		var data: Dictionary
		if not previous.has(row) or (row == position_index and folding):
			data = info if row == position_index else catalog.Row(row)
		wanted[row] = [row, delta, top, data]
		_covers.push_back(previous[row].chart if data.is_empty() else data.index)
	var free: Array = []
	var retained := {}
	var keep_tap := not scrolling and _drag.pending_tap
	for card in _cards:
		var row: int = card.row
		if card.visible and keep_tap:
			row = _matching_row(card, wanted)
			if row < 0 and card.button_pressed:
				cancel_drag()
		if card.visible and wanted.has(row) and (scrolling or wanted[row][3].id == card.group):
			retained[row] = card
		else:
			card.hide()
			free.push_back(card)
	retain_covers(catalog, info.get("index", -1), samples)
	_active = null
	_following = null
	for id in wanted:
		var spec: Array = wanted[id]
		var distance := absi(spec[1])
		var fresh := not retained.has(id)
		var card: BaseButton = free.pop_back() if fresh else retained[id]
		var target := Vector2(LIST_X, spec[2])
		card.show()
		var selected: bool = spec[0] == position_index
		var opacity := 1.0 if selected or distance < 2 else 0.94
		var height := row_height if selected else pitch - GAP
		if browsing:
			height = _scroll.height(id)
			opacity = _scroll.opacity(id)
		if selected:
			_active = card
		elif spec[0] == position_index + 1:
			_following = card
		if not spec[3].is_empty():
			_bind_card(card, catalog, spec[0], spec[3], selected, selected and total > 0, resolve)
		card.z_index = 1 if distance == 0 else 0
		card.place(target, height, opacity, fresh, spec[1], _last == -1, browsing)
	# Only a recycled header during free scrolling brings its rows in already open.
	var replacing: bool = browsing and (changed or not _marked)
	if changed:
		$Rows.clear()
	_show_count(difficulty, total if _active else 0)
	if total > 0 and _active:
		if not scrolling or replacing:
			_level_ids.clear()
			_level_ids.append(info.index)
			$Rows.present(catalog, position_index, difficulty, total, LIST_X, motion, _level_ids, replacing)
		_fit_levels()
	else:
		_level_ids.clear()
		if not scrolling or _marked:
			$Rows.collapse(motion and levels_folded and not browsing)
	_last = info.get("id", -1)
	if catalog.has_method("RequestStars"):
		var rating_ids := _level_ids.duplicate()
		if _active and _active.standalone:
			rating_ids.append(_active.chart)
		for card in _cards:
			if card.visible and card.standalone and card != _active:
				rating_ids.append(card.chart)
		var pattern_count := rating_ids.size()
		if count and rating_ids.is_empty():
			rating_ids.append(info.index)
		for card in _cards:
			if not card.visible:
				continue
			for id: int in card.rating_ids:
				if not rating_ids.has(id):
					rating_ids.append(id)
		catalog.RequestStars(rating_ids, pattern_count)

func _matching_row(card: BaseButton, wanted: Dictionary) -> int:
	# Keep the button under the pointer even when earlier results shift its row.
	for row in wanted:
		var data: Dictionary = wanted[row][3]
		if data.id == card.group and (not card.standalone or data.index == card.chart):
			return row
	return -1

func update_stars(catalog: Node, position_index: int, difficulty: int) -> void:
	if _pack_mode:
		return
	$Rows.update_stars(catalog, position_index, difficulty, _motion)
	for card in _cards:
		if card.visible:
			card.update_stars(catalog.Row(card.row))

func retain_covers(catalog: Node, active: int, samples: Array) -> void:
	var visible_ids := _covers.duplicate()
	for track in samples:
		visible_ids.push_back(track.index)
	catalog.KeepCovers(visible_ids, active)

func beat(phase: float) -> void:
	if _active and _active.visible:
		_active.beat(phase)

func jacket(index: int, texture: Texture2D) -> void:
	for card in _cards:
		if card.visible and card.chart == index:
			card.set_jacket(texture)

func clear() -> void:
	reset_browse()
	_window = -1
	_covers.clear()
	_level_ids.clear()
	_last = -1
	_active = null
	_following = null
	# Until the next result arrives the list is pending, even after an empty search.
	$Empty.hide()
	$Reset.hide()
	_show_count(0, 0)
	$Rows.clear()
	cancel_drag()
	for card in _cards:
		card.hide()
		card.set_jacket(null)
