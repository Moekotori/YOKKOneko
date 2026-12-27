extends Control
## Keep visible difficulties under the pointer. Only an offscreen choice scrolls the list.

const LEVEL := preload("res://pages/song_select/level_card.tscn")
const LIMIT := 5
const STEP := 68
var marked: BaseButton
var _first := -1
var _height := 0.0

func _ready() -> void:
	# At most one screen of outgoing rows can still be visible during a burst.
	for i in LIMIT * 2:
		var row := LEVEL.instantiate()
		row.hide()
		add_child(row)

func clear() -> void:
	_first = -1
	collapse(false)

func collapse(animate: bool) -> void:
	marked = null
	for row in get_children():
		row.retire(animate and row.get_index() < LIMIT, LIMIT - row.get_index())

func select_visible(difficulty: int, chart: Dictionary) -> bool:
	var slot := difficulty - _first
	if not marked or slot < 0 or slot >= LIMIT:
		return false
	var row := get_child(slot)
	if not row.visible or row.disabled or row.level != difficulty:
		return false
	var marker: Vector2 = marked.marker_center()
	marked.deselect()
	row.select_from(chart, marker)
	marked = row
	return true

func fit_between(top: float, bottom: float) -> void:
	# The two moving cards define both the visible area and the hit area.
	position.y = top
	offset_bottom = offset_top + clampf(bottom - top, 0.0, _height)

func present(catalog: Node, song: int, difficulty: int, total: int, left: float,
		motion: bool, rating_ids: PackedInt32Array, replacing: bool) -> void:
	var count := mini(total, LIMIT)
	_height = count * STEP
	var start := difficulty - floori(LIMIT * 0.5) if _first < 0 else clampi(_first, difficulty - LIMIT + 1, difficulty)
	start = clampi(start, 0, total - count)
	var shift := start - _first
	var marker := Vector2.INF
	if motion and marked and marked.level != difficulty:
		marker = marked.marker_center()
	var travel := 0.0 if replacing else INF
	if motion and marked and total > LIMIT and absi(shift) == 1:
		travel = _advance(start, shift)
	elif not motion or shift != 0 or total <= LIMIT:
		for i in range(LIMIT, get_child_count()):
			get_child(i).retire(false, 0)
	_first = start
	for i in LIMIT:
		var row := get_child(i)
		if i >= count:
			row.retire(false, 0)
			continue
		var level := start + i
		var chosen := level == difficulty
		var item: Dictionary = catalog.Level(song, level)
		row.configure(item, level, chosen, motion, replacing)
		if chosen:
			marked = row
		else:
			rating_ids.append(item.index)
		var target := Vector2(left, i * STEP)
		var entering: bool = is_inf(travel) and (not row.visible or row.disabled)
		row.place(target, i if entering else -1, marker if chosen else Vector2.INF,
			i == count - 1, travel)

func _advance(start: int, shift: int) -> float:
	# Keep the signed offset. On reversal the list may still be moving the other way.
	var travel := clampf(get_child(0).position.y + shift * STEP, -LIMIT * STEP, LIMIT * STEP)
	var incoming := start + LIMIT - 1 if shift > 0 else start
	var spare := get_child(-1)
	for i in range(LIMIT, get_child_count()):
		var row := get_child(i)
		if row.visible and row.level == incoming:
			spare = row
			break
		if not row.visible:
			spare = row
	if shift > 0:
		move_child(get_child(0), LIMIT - 1)
	move_child(spare, LIMIT - 1 if shift > 0 else 0)
	for i in range(LIMIT, get_child_count()):
		var row := get_child(i)
		if not row.visible:
			continue
		var edge: float = (row.level - start) * STEP
		if edge + travel > -STEP and edge + travel < LIMIT * STEP:
			row.slide_out(edge, travel)
		else:
			row.retire(false, 0)
	return travel

func update_stars(catalog: Node, song: int, difficulty: int, motion: bool) -> void:
	for row in get_children():
		if row.visible and not row.disabled:
			row.configure(catalog.Level(song, row.level), row.level, row.level == difficulty, motion)
