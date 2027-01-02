extends Control
## Only explicit activation starts a round. Focus changes just select a song.

signal chosen(index: int)
signal play_requested(index: int, practice: bool)

const Row := preload("res://pages/dan/track.tscn")
const FULL := -1
const NO_CLICK := -2
var selected := 0
var _count := 0
var _independent := false
var _last_click := NO_CLICK
@onready var _rows := $Scroll/List

func _ready() -> void:
	$Full.pressed.connect(_click.bind(FULL))
	$Scroll.browsed.connect(_forget_click)

func _forget_click() -> void:
	_last_click = NO_CLICK

func clear() -> void:
	_forget_click()
	$Full.hide()
	$Scroll.clear()
	_count = 0
	for row in _rows.get_children():
		row.hide()

func populate(songs: Array, focus: int, independent: bool, motion: bool, duration: int) -> void:
	clear()
	_independent = independent
	_count = songs.size()
	for i in _count:
		if i >= _rows.get_child_count():
			var row := Row.instantiate()
			row.pressed.connect(_click.bind(i))
			row.challenge_requested.connect(_challenge.bind(i))
			_rows.add_child(row)
		_rows.get_child(i).present(songs[i], independent, independent and _count > 1)
	if _count:
		if not independent:
			$Full.present_course(duration)
		$Scroll.position.y = 0.0 if independent else size.y - $Scroll.size.y
		$Scroll.populate(_count, maxi(0, focus), motion)
		_choose(focus)

func song_slot() -> int:
	# The course uses its opener for artwork, audition and the launch ticket.
	return maxi(0, selected)

func action_label() -> String:
	if selected == FULL:
		return "dan.start"
	return "dan.start_song" if _independent else "dan.practice"

func activate(practice: bool) -> void:
	if _count:
		play_requested.emit(song_slot(), selected != FULL and (practice or not _independent))

func show_ratings(ratings: Array) -> void:
	for i in _count:
		_rows.get_child(i).show_rating(ratings[i] if i < ratings.size() else {})

func _click(i: int) -> void:
	if $Scroll.suppress_click() or i >= _count:
		return
	# Rows don't grab focus, so Enter would otherwise just dismiss the search.
	var focused := get_viewport().gui_get_focus_owner()
	if focused is LineEdit:
		focused.release_focus()
	var row := $Full if i == FULL else _rows.get_child(i)
	if i == _last_click and row.double_click:
		_forget_click()
		activate(true)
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
		var next := clampi(selected + step, 0 if _independent else FULL, _count - 1)
		$Scroll.reveal(maxi(0, next))
		if next != selected:
			_choose(next)

func confirm_practice(i: int, tween: Tween) -> void:
	_rows.get_child(i).confirm(tween)

func _choose(i: int) -> void:
	selected = i
	$Full.highlight(i == FULL)
	for j in _count:
		_rows.get_child(j).highlight(i == j)
	chosen.emit(song_slot())
