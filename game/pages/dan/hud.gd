extends Control
## Read the published stage and gauge. Never infer song changes from render time.

const UI := preload("res://pages/song_select/palette.gd")
var _round: Node
var _info: Dictionary
var _stage := 0
var _gauge := -1

func _ready() -> void:
	$Update.timeout.connect(_refresh)

func bind(bridge: Node, info: Dictionary) -> void:
	$Update.stop()
	_info = info
	_stage = 0
	_gauge = -1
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
	var gauge := roundi(_round.DanGauge() * 1000.0) if _info.get("sequential", false) else -1
	if stage == _stage and gauge == _gauge:
		return
	var i := absi(stage) - 1
	if i < 0 or i >= _info.songs.size():
		return
	if stage != _stage:
		_stage = stage
		var song: Dictionary = _info.songs[i]
		var total: int = _info.required if _info.independent else _info.songs.size()
		total = _info.get("stages", total)
		var title: String = song.title if song.title else tr("dan.untitled") % song.number
		$Song.text = "%02d / %02d    %s" % [song.number, total, title]
	_gauge = gauge
	$Course.modulate = UI.PINK if _info.invalid else UI.RANKS.S
	if _info.invalid:
		$Course.text = tr("dan.verdict.Paused")
	elif _info.get("sequential", false):
		$Course.text = "%.1f%%    /    %s" % [gauge / 10.0, _info.name]
		if gauge <= 300:
			$Course.modulate = UI.PINK
	elif stage < 0:
		$Course.text = tr("dan.up_next") + "    ·    " + tr("dan.pause." + _info.pause)
	else:
		$Course.text = (">" if _info.get("strict", false) else "") + "%s%%    /    %s" % [
				String.num(_info.target, 2).trim_suffix(".0"), _info.name]
