extends Panel

const UI := preload("res://pages/song_select/palette.gd")
const Song := preload("res://pages/dan/report_song.tscn")
const PAGE_SIZE := 4
var _songs: Array
var _first := 0
@onready var _songs_in := preload("res://components/motion/reveal.gd").new($Songs)

func _ready() -> void:
	$Previous.pressed.connect(_page.bind(-PAGE_SIZE))
	$Next.pressed.connect(_page.bind(PAGE_SIZE))
	for i in PAGE_SIZE:
		$Songs.add_child(Song.instantiate())

func present(data: Dictionary, songs: Array = []) -> void:
	_songs = data.get("songs", songs)
	visible = not _songs.is_empty()
	if not visible:
		return
	if data.is_empty():
		$Course.text = tr("dan.short")
		$Verdict.text = tr("dan.song_accuracy")
		$Verdict.modulate = Color.WHITE
		$Rule.text = tr("dan.setlist") % _songs.size()
	else:
		_challenge(data)
	$Course.tooltip_text = $Course.text
	$Verdict.tooltip_text = $Verdict.text
	$Rule.tooltip_text = $Rule.text
	_first = 0
	_page(0)

func _challenge(data: Dictionary) -> void:
	$Course.text = data.name
	$Verdict.text = tr("dan.verdict." + data.verdict)
	$Verdict.modulate = UI.RANKS.A if data.passed else UI.PINK
	var goal := (">" if data.get("strict", false) else "") + "%s%%" % String.num(data.target, 2).trim_suffix(".0")
	if data.get("sequential", false):
		goal = "%s   %.1f%%    ·    %02d / %02d" % [tr("dan.bms_gauge"), data.gauge, _songs.size(), data.stages]
	elif data.independent:
		goal += "    ·    " + tr("dan.progress") % [data.count, data.required]
		if data.completion != "Incomplete":
			goal += "    ·    " + tr("dan.verdict." + data.completion)
	else:
		goal += "    /    " + tr("dan.pause." + data.pause)
	$Rule.text = goal

func _page(step: int) -> void:
	if step:
		_songs_in.play()
	_first += step
	$Previous.visible = _first > 0
	$Next.visible = _first + PAGE_SIZE < _songs.size()
	for i in PAGE_SIZE:
		var slot := $Songs.get_child(i)
		slot.visible = _first + i < _songs.size()
		if slot.visible:
			slot.present(_songs[_first + i])
