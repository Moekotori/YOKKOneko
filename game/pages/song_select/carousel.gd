extends Control

signal song_chosen(index: int)
signal level_chosen(index: int)
signal reset_requested
signal step_requested(delta: int)
signal drag_requested(delta: int)
signal play_requested

const CARD := preload("res://pages/song_select/song_card.tscn")
const LEVEL := preload("res://pages/song_select/level_card.tscn")
const SONG_STEP := 121
const LEVEL_STEP := 69
const WINDOW := 5
var _last := -1
var _active: BaseButton
var _skin: Dictionary
var _touch_id := -1
var _press := Vector2.ZERO
var _dragged := false
var _step_y := 0.0
var _pack_mode := false
var _folded := false
var _marker_y := -1.0
var _drag_time := 0
var _drag_velocity := 0.0
var _spring: Tween
var _motion := true
var _covers := PackedInt32Array()
var _pull := 0.0:
	set(value):
		_pull = value
		$Cards.position.y = value
		$Rows.position.y = value

func _ready() -> void:
	for i in 7:
		var card := CARD.instantiate()
		$Cards.add_child(card)
		card.hide()
		card.pressed.connect(_pick.bind(card, false))
	for i in WINDOW:
		var row := LEVEL.instantiate()
		$Rows.add_child(row)
		row.hide()
		row.pressed.connect(_pick.bind(row, true))
		row.activated.connect(play_requested.emit)
	$Reset.pressed.connect(reset_requested.emit)
	$More.pressed.connect(step_requested.emit.bind(1))
	$Less.pressed.connect(step_requested.emit.bind(-1))

func _pick(card: BaseButton, level: bool) -> void:
	if _dragged:
		return
	if level:
		level_chosen.emit(card.level)
	else:
		song_chosen.emit(card.row)

func empty_state(packs: bool, no_packs: bool) -> void:
	$Empty.text = "select.empty_pack" if packs else "select.empty"
	$Reset.set_icon("folder" if no_packs else "library")
	$Reset.set_caption("select.folder" if no_packs else "select.reset")

func allow_drag(enabled: bool) -> void:
	_touch_id = -1
	_dragged = false
	_settle()
	set_process_input(enabled)

func toggle_levels() -> void:
	_folded = not _folded

func expand_levels() -> void:
	_folded = false

func _settle() -> void:
	if _spring:
		_spring.kill()
	if _motion and not is_zero_approx(_pull):
		_spring = create_tween().set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
		_spring.tween_property(self, "_pull", 0.0, 0.29)
	else:
		_pull = 0.0

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree():
		return
	if event is InputEventScreenTouch or (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT):
		if event.pressed:
			if _touch_id >= 0 and event is InputEventMouseButton:
				return
			_dragged = false
			if _touch_id == -1 and get_global_rect().has_point(event.position):
				_touch_id = event.index if event is InputEventScreenTouch else -2
				_press = event.position
				_step_y = 0.0
				_drag_velocity = 0.0
				_drag_time = Time.get_ticks_msec()
		elif _touch_id == (event.index if event is InputEventScreenTouch else -2):
			# A completed card step must not turn into a second skip on release.
			var flick := absf(_step_y) > 18.0 and signf(_step_y) == signf(_drag_velocity)
			if _dragged and _motion and flick and Time.get_ticks_msec() - _drag_time < 72 and absf(_drag_velocity) > 1.05:
				drag_requested.emit(1 if _drag_velocity < 0 else -1)
			_touch_id = -1
			_settle()
	elif event is InputEventScreenDrag or event is InputEventMouseMotion:
		if _touch_id == -1 or _touch_id != (event.index if event is InputEventScreenDrag else -2):
			return
		if not _dragged and absf(event.position.y - _press.y) < 10.0:
			return
		_dragged = true
		if _spring:
			_spring.kill()
		var now := Time.get_ticks_msec()
		var delta_y: float = event.position.y - _press.y
		_drag_velocity = lerpf(_drag_velocity, delta_y / maxi(1, now - _drag_time), 0.35)
		_drag_time = now
		_press = event.position
		_step_y += delta_y
		var steps := clampi(roundi(_step_y / 106.0), -3, 3)
		if steps != 0:
			_step_y = clampf(_step_y - steps * 106.0, -53, 53)
			drag_requested.emit(-steps)
		if _motion:
			_pull = _step_y * 0.67

func present(catalog: Node, count: int, position_index: int, difficulty: int, info: Dictionary, skin: Dictionary, motion: bool, resolve: Callable, samples: Array) -> void:
	_skin = skin
	_motion = motion
	var packs := info.has("kind")
	if packs != _pack_mode:
		clear()
		_pack_mode = packs
	if _last != info.get("id", -1) or info.get("count", 0) <= 1:
		_folded = false
	$Empty.visible = count == 0
	$Reset.visible = count == 0
	var total: int = 0 if _folded else info.get("count", 0)
	var visible_levels := mini(WINDOW, total)
	var overflow := total > WINDOW
	$Less.visible = overflow and difficulty > 0
	$More.visible = overflow and difficulty < total - 1
	$Count.visible = overflow
	var start := clampi(difficulty - 2, 0, maxi(0, total - WINDOW))
	var level_height := visible_levels * LEVEL_STEP
	var v2: Dictionary = skin.get("selection_layout", {})
	var row_height := 112.0
	var gap := 9.0
	var level_step := float(LEVEL_STEP)
	var level_start := 119.0
	var center := roundf((size.y - level_height - 112) * 0.5)
	# Only add the outer pair if both cards fit clear of the top search and footer.
	var span := 3 if count >= 7 and center >= 304.0 else 2
	var pitch := minf(SONG_STEP, floorf((center - 5.0) / span))
	if count < 5:
		center += clampf((2 * position_index + 1 - count) * 60.5, -115.0, 115.0)
	if not v2.is_empty():
		gap = minf(v2["List.Gap"] / scale.y, size.y * 0.035)
		row_height = clampf(v2["List.SingleDifficultyRowHeight" if total == 1 else "Mapset.Height"] / scale.y, 72, maxf(72, size.y * 0.28))
		level_step = minf(v2["Difficulty.Height"] / scale.y + gap, (size.y - row_height - gap * 2) / maxi(1, visible_levels))
		level_height = roundi(visible_levels * level_step)
		center = (size.y - level_height - row_height) * 0.5
		level_start = row_height + gap
		pitch = row_height + gap
		span = mini(3, (count - 1) / 2) if count >= 5 else 3
	$Count.text = "%d/%d" % [difficulty + 1, total]
	$Count.position = Vector2(4, center + 104 + level_height / 2.0 - 8)
	$Less.position = Vector2(8, $Count.position.y - 49)
	$More.position = Vector2(8, $Count.position.y + 43)
	var wanted := {}
	_covers.clear()
	for delta in range(-span, span + 1):
		var row := position_index + delta
		if count >= 5 and (v2.is_empty() or count >= 7):
			row = posmod(row, count)
		if row < 0 or row >= count:
			continue
		var top := center + delta * pitch
		if delta > 0:
			top += level_start + level_height - pitch
		if not v2.is_empty() and (top + row_height <= 0 or top >= size.y):
			continue
		if v2.is_empty() and (top < -52 or top > size.y - 55):
			continue
		var data: Dictionary = info if delta == 0 else catalog.Row(row)
		wanted[data.id] = [row, delta, top, data]
		_covers.push_back(data.index)
	var free: Array = []
	var retained := {}
	var rating_ids := PackedInt32Array()
	if count > 0:
		rating_ids.append(info.index)
	for card in $Cards.get_children():
		if card.visible and wanted.has(card.group):
			retained[card.group] = card
		else:
			card.hide()
			free.push_back(card)
	retain_covers(catalog, info.get("index", -1), samples)
	for id in wanted:
		var spec: Array = wanted[id]
		var distance := absi(spec[1])
		var fresh := not retained.has(id)
		var card: BaseButton = free.pop_back() if fresh else retained[id]
		var target := Vector2(60 + (37 + distance * 22 + distance * distance * 4 if distance else 0), spec[2])
		if not v2.is_empty():
			target.x = 60
		var opacity := 1.0 if distance == 0 else (0.94 if distance == 1 else 0.81)
		card.show()
		if distance == 0:
			_active = card
		var banner: Texture2D = resolve.call(spec[3]) if v2.get("List.ShowBanners", 1) else null
		card.configure(spec[0], spec[3], distance == 0, banner, _skin, motion)
		card.z_index = 1 if distance == 0 else 0
		card.folded = _folded and distance == 0
		card.place(target, row_height if distance == 0 else pitch - gap, opacity, fresh, distance * 0.038 if _last == -1 else 0.0)
	for i in WINDOW:
		var row := $Rows.get_child(i)
		if i >= visible_levels:
			row.retire(motion and _folded, WINDOW - i)
			continue
		var entering: bool = _last != info.id or not row.visible or row.disabled
		var level := start + i
		var chosen := level == difficulty
		var item: Dictionary = catalog.Level(position_index, level)
		row.configure(item, level, chosen, motion, skin)
		if not chosen:
			rating_ids.append(item.index)
		var target := Vector2(91 if chosen or not v2.is_empty() else 118, center + level_start + i * level_step)
		var glide := _marker_y - target.y if chosen and not entering and _marker_y >= 0 else 0.0
		row.place(target, i if entering else -1, glide, (level_step - gap) / 62.0 if not v2.is_empty() else 1.0)
		if chosen:
			_marker_y = target.y
	_last = info.get("id", -1)
	if catalog.has_method("RequestStars"):
		for spec: Array in wanted.values():
			for id: int in spec[3].get("rating_ids", PackedInt32Array()):
				if not rating_ids.has(id):
					rating_ids.append(id)
		catalog.RequestStars(rating_ids)

func update_stars(catalog: Node, position_index: int, difficulty: int) -> void:
	if _pack_mode:
		return
	for row in $Rows.get_children():
		if row.visible and not row.disabled:
			row.configure(catalog.Level(position_index, row.level), row.level, row.level == difficulty, _motion, _skin)
	for card in $Cards.get_children():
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
	if not _skin.get("selection_layout", {}).get("List.ShowBanners", 1):
		return
	if _pack_mode or not _skin.has("row"):
		for card in $Cards.get_children():
			if card.visible and card.chart == index:
				card.set_jacket(texture)

func clear() -> void:
	_covers.clear()
	_last = -1
	_marker_y = -1
	_folded = false
	_touch_id = -1
	if _spring:
		_spring.kill()
	_pull = 0.0
	for card in $Cards.get_children():
		card.hide()
		card.set_jacket(null)
	for row in $Rows.get_children():
		row.hide()
