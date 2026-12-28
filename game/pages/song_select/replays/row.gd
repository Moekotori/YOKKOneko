extends HBoxContainer
## An import diagnostic. Playable recordings appear only on their chart's leaderboard.
func present(data: Dictionary) -> void:
	$Game.text = data.game
	$Track.text = data.title if data.title else data.name
	if data.difficulty:
		$Track.text += "    ·    " + data.difficulty
	$Track.tooltip_text = data.name
	$Missing.text = "replays.missing" if data.status == 1 else "replays.incompatible"
	show()
