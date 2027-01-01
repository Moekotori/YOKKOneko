extends VBoxContainer
## Inline chooser keeps the insertion point visible on small screens.
signal chosen(field: String)

const GROUPS := [
	{"PP": "PP", "MaxPP": "hud.token_max_pp", "UR": "UR", "CPS": "CPS", "BPM": "BPM", "Rate": "hud.rate",
		"Time": "hud.clock", "Duration": "hud.token_duration", "Remaining": "hud.remaining",
		"Progress": "hud.percent", "Health": "hud.health", "Player": "hud.token_player"},
	{"Title": "hud.token_title", "Artist": "hud.token_artist", "Creator": "hud.token_creator",
		"DifficultyName": "hud.token_diff", "Keys": "hud.token_keys", "Stars": "hud.token_stars",
		"Source": "hud.token_source", "RankedStatus": "hud.token_status", "CircleSize": "CS",
		"OD": "OD", "HPDrain": "HP", "ApproachRate": "AR"},
	{"Score": "hud.score", "Accuracy": "hud.accuracy", "Ceiling": "hud.ceiling", "Combo": "hud.combo",
		"MaxCombo": "hud.max_combo", "Judgement": "hud.rating", "Perfect": "Perfect", "Great": "Great",
		"Good": "Good", "Ok": "OK", "Meh": "Meh", "Miss": "Miss"},
	{"TargetAcc": "hud.target_acc", "Margin": "hud.margin", "PeakKPS": "hud.peak",
		"LeftKPS": "L KPS", "CenterKPS": "C KPS", "RightKPS": "R KPS",
		"RecentUR": "hud.recent", "MeanMs": "hud.mean", "TailMs": "hud.tail",
		"Attempts": "hud.attempts", "RunTime": "hud.run", "Retries": "hud.retries"}
]
var _group := 0
@onready var _grid := $Scroll/Grid
@onready var _grid_in := preload("res://components/motion/reveal.gd").new(_grid)

func _ready() -> void:
	for i in GROUPS.size():
		$Groups.get_child(i).pressed.connect(_show_group.bind(i))
	var first: Button = _grid.get_child(0)
	for i in GROUPS[0].size():
		var button := first if i == 0 else first.duplicate() as Button
		if i:
			_grid.add_child(button)
		button.pressed.connect(_pick.bind(i))
	_show_group(0)

func _show_group(index: int) -> void:
	if index != _group:
		_grid_in.play(0.36, 0.14)
	_group = index
	for i in GROUPS.size():
		$Groups.get_child(i).set_pressed_no_signal(i == index)
	var fields: Dictionary = GROUPS[index]
	var names := fields.keys()
	for i in names.size():
		var button: Button = _grid.get_child(i)
		var token: String = names[i]
		var label: String = fields[token]
		button.get_node("Label").text = label
		button.get_node("Token").text = "{%s}" % token
		button.tooltip_text = tr(label) + "    {" + token + "}"
		button.accessibility_name = button.tooltip_text
	$Scroll.scroll_vertical = 0

func _pick(index: int) -> void:
	chosen.emit(GROUPS[_group].keys()[index])
