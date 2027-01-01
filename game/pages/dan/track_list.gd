extends Control
## Only explicit activation starts a round. Focus changes just select a song.

signal chosen(index: int)
signal play_requested(index: int, practice: bool)

const Row := preload("res://pages/dan/track.tscn")
var selected := 0
var _count := 0
var _last_click := -1
@onready var _rows := $Scroll/List

func _ready() -> void:
	$Scroll.browsed.connect(_forget_click)

func _forget_click() -> void:
	_last_click = -1

func clear() -> void:
	_forget_click()
	$Scroll.clear()
	_count = 0
	for row in _rows.get_children():
		row.hide()

func populate(songs: Array, focus: int, independent: bool, motion: bool) -> void:
	clear()
	_count = songs.size()
	for i in _count:
		if i >= _rows.get_child_count():
			var row := Row.instantiate()
			row.pressed.connect(_click.bind(i))
			row.challenge_requested.connect(_challenge.bind(i))
			_rows.add_child(row)
		_rows.get_child(i).present(songs[i], independent, independent and _count > 1)
	if _count:
		$Scroll.populate(_count, focus, motion)
		_choose(focus)

func show_ratings(ratings: Array) -> void:
	for i in _count:
		_rows.get_child(i).show_rating(ratings[i] if i < ratings.size() else {})

func _click(i: int) -> void:
	if $Scroll.suppress_click() or i >= _count:
		return
	if i == _last_click and _rows.get_child(i).double_click:
		_forget_click()
		play_requested.emit(i, true)
		return
	_last_click = i
	if i != selected:
		_choose(i)

func _challenge(i: int) -> void:
	if not $Scroll.suppress_click() and i < _count:
		_forget_click()
		play_requested.emit(i, false)

func move(step: int) -> void:
	if _count:
		_forget_click()
		var next := clampi(selected + step, 0, _count - 1)
		$Scroll.reveal(next)
		if next != selected:
			_choose(next)

func confirm_practice(i: int, tween: Tween) -> void:
	_rows.get_child(i).confirm(tween)

func _choose(i: int) -> void:
	selected = i
	for j in _count:
		_rows.get_child(j).highlight(i == j)
	chosen.emit(i)
