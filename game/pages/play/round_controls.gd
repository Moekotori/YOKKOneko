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

func setup(bridge: Node, offsets: Node, field: Control) -> void:
	_bridge = bridge
	_offsets = offsets
	_field = field
	$NoticeTime.timeout.connect($Notice.hide)
	$IntroSkip.pressed.connect(_skip_intro)

func prepare(keys: Profile, solo: bool, scores: Array, lanes: int) -> void:
	_bound = keys.bound_keys(lanes) if lanes in Profile.WIDTHS else PackedInt32Array()
	for action: String in Profile.ROUND:
		_bound.append(keys.values[action][0])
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
	$Board.visible = shown and _board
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
	if event is InputEventMouseButton:
		if event.pressed and event.button_index == MOUSE_BUTTON_XBUTTON2 and _skip_intro():
			get_viewport().set_input_as_handled()
		return
	if not event is InputEventKey or event.echo:
		return
	var key := Profile.physical(event)
	if key == KEY_CTRL:
		_peek = event.pressed
		_sync()
	if not event.pressed or event.is_command_or_control_pressed() or event.alt_pressed:
		return
	if key == KEY_TAB and key not in _bound:
		if event.shift_pressed:
			_hud = not _hud
		else:
			_board = not _board
		_sync()
	elif _solo and not _watching and key == KEY_SPACE:
		if not _skip_intro():
			return
	elif _solo and key not in _bound and key in [KEY_EQUAL, KEY_PLUS, KEY_MINUS, KEY_KP_ADD, KEY_KP_SUBTRACT]:
		var step := -1 if key in [KEY_MINUS, KEY_KP_SUBTRACT] else 1
		var value: Variant = _offsets.adjust(step)
		if value == null:
			return
		$Notice.display("select.round_offset", [value])
		$Notice.show()
		$NoticeTime.start()
	else:
		return
	get_viewport().set_input_as_handled()
