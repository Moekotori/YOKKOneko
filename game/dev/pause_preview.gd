extends Node
## F6 preview. Demo adjustments stay in memory and never touch the player's profile.

var _skins := preload("res://dev/chart_skins.gd").new()

func _unhandled_key_input(event: InputEvent) -> void:
	if event is InputEventKey and $PauseMenu.navigate(event):
		get_viewport().set_input_as_handled()

func _ready() -> void:
	var menu := $PauseMenu
	_skins.bind(menu.skin_picker)
	menu.skin_picker.scroll = $Scroll
	menu.bind_keys(preload("res://app/shortcuts.gd").new())
	$Scroll.bind(preload("res://bridge/ScrollSpeedBridge.cs").new(), [menu.speed], false)
	var snapshot := {"title": "Blue Signal", "artist": "YOKKO", "version": "Insane", "keys": 4,
		"identity": "sample", "suggestion": 14, "at": 62350, "end": 154000, "watch": false, "automatic": false,
		"accuracy": 98.47, "combo": 236, "miss": 2, "pauses": 1, "retries": 3,
		"note_density": PackedByteArray([
			0,0,0,8,13,18,23,15,21,20,17,29,14,8,18,37,43,55,40,58,45,38,30,44,56,77,50,43,36,42,51,50,
			64,43,70,80,61,48,51,40,22,6,0,0,21,28,39,35,29,43,50,46,42,67,68,55,69,74,68,67,55,21,0,32,
			49,36,37,33,49,46,45,54,69,63,93,85,77,81,78,88,69,74,86,95,79,89,96,100,94,75,82,95,81,55,50,21,
			8,6,0,0,28,35,32,46,54,41,53,69,54,46,55,42,58,62,48,61,44,50,69,56,42,34,17,10,0,7,0,0])}
	$Offsets.bind(preload("res://app/play_tuning.gd").new(false), null, $OffsetPanel, menu)
	$Offsets.round_chart(snapshot)
	$Offsets.paused(snapshot, true)
	menu.present(snapshot,
		preload("res://assets/home/blue-signal.png"),
		preload("res://app/play_tuning.gd").LIMITS.resume_ms[2], "", true)
