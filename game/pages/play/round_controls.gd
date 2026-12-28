extends Control
## Round-only keys run before the lane handler, including Space during a long intro.
const Profile := preload("res://app/shortcuts.gd")
var _bridge: Node
var _offsets: Node
var _field: Control
var _solo := true
var _watching := false
var _skipping := false
var _hud := true
var _board := false
var _peek := false
var _bound := PackedInt32Array()
var _keys := Profile.new()
const Reveal := preload("res://components/motion/reveal.gd")
@onready var _board_in := Reveal.new($Board)
@onready var _notice_in := Reveal.new($Notice)

func setup(bridge: Node, offsets: Node, field: Control) -> void:
	_bridge = bridge
	_offsets = offsets
	_field = field
	$NoticeTime.timeout.connect($Notice.hide)
	$IntroSkip.pressed.connect(_skip_intro)

func prepare(keys: Profile, solo: bool, scores: Array, lanes: int, mania := false) -> void:
	_keys = keys
	_bound = keys.bound_keys(lanes, mania) if lanes in Profile.WIDTHS else PackedInt32Array()
	for action: String in Profile.ROUND:
		_bound.append_array(PackedInt32Array(keys.values[action]))
	_solo = solo
	var lines := PackedStringArray()
	for i in scores.size():
		var row: Dictionary = scores[i]
		lines.append("%d    %s    %07d    %.2f%%" % [i + 1, row.grade, row.score, row.accuracy])
	if lines.is_empty():
		$Board.display("%s\n%s", [&"select.scores", &"select.unplayed"])
	else:
		$Board.display("%s\n%s", [&"select.scores", "\n".join(lines)])

func running(active: bool, motion := true, watching := false, dan: Dictionary = {}) -> void:
	preload("res://components/motion/preference.gd").apply(self, motion)
	_watching = watching
	cancel()
	visible = active
	$DanHud.bind(_bridge, dan if active else {})
	$Notice.hide()
	if not active or not _solo:
		$IntroSkip.reset()
	elif not _skipping:
		$IntroSkip.present(_bridge.IntroSkipMs, not _watching, motion)
	_skipping = false
	if active:
		_sync()

func skipping() -> void:
	_skipping = true
	cancel()
	$IntroSkip.dismiss(true)

func _skip_intro() -> bool:
	return _solo and not _skipping and is_processing_input() and _bridge.SkipIntro()

func _sync() -> void:
	var shown := _hud or _peek
	_field.ShowHud(shown)
	var opening: bool = shown and _board and not $Board.visible
	$Board.visible = shown and _board
	if opening:
		_board_in.play(0.12, 0.14)
	$DanHud.visible = shown and $DanHud.active()
	if $IntroSkip.is_processing():
		$IntroSkip.visible = shown

func cancel() -> void:
	if _peek:
		_peek = false
		_sync()

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or _skipping:
		return
	if event is InputEventScreenTouch:
		if event.pressed and not event.canceled and $IntroSkip.covers(event.position) and _skip_intro():
			get_viewport().set_input_as_handled()
		return
	if not (event is InputEventMouseButton or event is InputEventKey) or event.is_echo():
		return
	var code := Profile.input_code(event)
	var key := code & ~Profile.MODIFIERS
	if event is InputEventMouseButton and (event.canceled or key in _bound):
		return
	if key == KEY_CTRL:
		_peek = event.pressed
		_sync()
	if not event.pressed:
		return
	var action := _keys.action(event, Profile.ROUND_EXTRA)
	if action in ["board", "toggle_hud"] or (key == KEY_TAB and key not in _bound and event.get_modifiers_mask() in [0, KEY_MASK_SHIFT]):
		if action == "toggle_hud" or (not action and event.shift_pressed):
			_hud = not _hud
		else:
			_board = not _board
		_sync()
	elif _solo and not _watching and (code in _keys.values.skip or (_keys.values.skip == [0] and
			(code == KEY_SPACE or (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_XBUTTON2)))):
		if not _skip_intro():
			return
	elif _solo and (action in ["offset_up", "offset_down"] or (key not in _bound and code in [KEY_EQUAL, KEY_PLUS, KEY_MINUS, KEY_KP_ADD, KEY_KP_SUBTRACT])):
		var step := -1 if action == "offset_down" or (not action and key in [KEY_MINUS, KEY_KP_SUBTRACT]) else 1
		var value: Variant = _offsets.adjust(step)
		if value == null:
			return
		$Notice.display("select.round_offset", [value])
		$Notice.show()
		_notice_in.play(0.56, 0.115)
		$NoticeTime.start()
	else:
		return
	get_viewport().set_input_as_handled()
