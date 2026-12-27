extends Control
## Only explicit activation starts a round. Focus changes just select a song.

signal chosen(index: int)
signal play_requested(index: int, practice: bool)

const Row := preload("res://pages/dan/track.tscn")
var selected := 0
var _count := 0
@onready var _rows := $Scroll/List

func clear() -> void:
	_count = 0
	for row in _rows.get_children():
		row.hide()

func populate(songs: Array, focus: int, independent: bool) -> void:
	clear()
	_count = songs.size()
	for i in _count:
		if i >= _rows.get_child_count():
			var row := Row.instantiate()
			row.pressed.connect(play_requested.emit.bind(i, true))
			row.challenge_requested.connect(play_requested.emit.bind(i, false))
			_rows.add_child(row)
		_rows.get_child(i).present(songs[i], independent, independent and _count > 1)
	$Scroll.scroll_vertical = 0
	_choose(focus)

func move(step: int) -> void:
	if _count:
		_choose(clampi(selected + step, 0, _count - 1))

func confirm_practice(i: int, tween: Tween) -> void:
	# Highlight a direct click without starting a new preview on the way out.
	_highlight(i)
	_rows.get_child(i).confirm(tween)

func _highlight(i: int) -> void:
	selected = i
	for j in _count:
		_rows.get_child(j).highlight(i == j)

func _choose(i: int) -> void:
	_highlight(i)
	_follow.call_deferred(i)
	chosen.emit(i)

func _follow(i: int) -> void:
	if selected == i and i < _count:
		$Scroll.ensure_control_visible(_rows.get_child(i))
