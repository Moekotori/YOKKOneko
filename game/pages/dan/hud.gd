extends Control
## Poll a single published integer. Never infer song changes from render time.

const UI := preload("res://pages/song_select/palette.gd")
var _round: Node
var _info: Dictionary
var _stage := 0

func _ready() -> void:
	$Update.timeout.connect(_refresh)

func bind(bridge: Node, info: Dictionary) -> void:
	$Update.stop()
	_info = info
	_stage = 0
	_round = bridge
	if not active():
		hide()
		return
	$Update.start()
	_refresh()

func active() -> bool:
	return not _info.is_empty()

func _refresh() -> void:
	var stage: int = _round.DanStage()
	if stage == _stage:
		return
	var i := absi(stage) - 1
	if i < 0 or i >= _info.songs.size():
		return
	_stage = stage
	var song: Dictionary = _info.songs[i]
	var total: int = _info.required if _info.independent else _info.songs.size()
	var title: String = song.title if song.title else tr("dan.untitled") % song.number
	$Song.text = "%02d / %02d    %s" % [song.number, total, title]
	$Course.modulate = UI.PINK if _info.invalid else UI.RANKS.S
	if _info.invalid:
		$Course.text = tr("dan.verdict.Paused")
	elif stage < 0:
		$Course.text = tr("dan.up_next") + "    ·    " + tr("dan.pause." + _info.pause)
	else:
		$Course.text = "%s%%    /    %s" % [String.num(_info.target, 2).trim_suffix(".0"), _info.name]
