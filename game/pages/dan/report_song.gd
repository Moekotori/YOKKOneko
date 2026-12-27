extends Control

const UI := preload("res://pages/song_select/palette.gd")

func present(song: Dictionary) -> void:
	$Title.text = "%02d    %s" % [song.number, song.title] if song.title else tr("dan.untitled") % song.number
	$Title.tooltip_text = $Title.text
	var judged: bool = song.accuracy >= 0
	$Metric/Accuracy.text = "%.2f%%" % song.accuracy if judged else "—"
	$Miss.text = "MISS   %d" % song.miss if judged else "MISS   —"
	$Miss.modulate = UI.PINK if song.miss else UI.MUTED
