extends Node
## F6 preview. Demo adjustments stay in memory and never touch the player's profile.

var _selected := ""

func _ready() -> void:
	var menu := $PauseMenu
	var picker: Control = menu.skin_picker
	picker.requested.connect(func() -> void:
		picker.listed([{"id": "sample", "name": "Blue Signal", "author": "YOKKO", "format": "4K"}], _selected, "")
	)
	picker.chosen.connect(func(id: String) -> void:
		_selected = id
		picker.applied("")
	)
	menu.bind_keys(preload("res://app/shortcuts.gd").new())
	$Scroll.bind(preload("res://bridge/ScrollSpeedBridge.cs").new(), [menu.speed], false)
	var snapshot := {"title": "Blue Signal", "artist": "YOKKO", "version": "Insane", "keys": 4,
		"identity": "sample", "suggestion": 14, "at": 62350, "end": 154000, "watch": false, "automatic": false}
	$Offsets.bind(preload("res://app/play_tuning.gd").new(false), null, $OffsetPanel, menu)
	$Offsets.round_chart(snapshot)
	$Offsets.paused(snapshot, true)
	menu.present(snapshot,
		preload("res://assets/home/blue-signal.png"), {},
		preload("res://app/play_tuning.gd").LIMITS.resume_ms[2], "", true)
