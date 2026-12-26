extends SceneTree
## Simulated reports stay local to the panel. No keyboard is required.
class Sensor extends Node:
	signal Configuration(master, continuous, ap, down, up)
	signal Motion(depth, peak)
	signal Unavailable
	var selected := -1
	func Begin(_keys: PackedInt32Array, lane: int) -> void:
		selected = lane
	func Stop() -> void:
		selected = -1

var errors := 0

func _check(ok: bool, note: String) -> void:
	if not ok:
		printerr(note)
		errors += 1

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var panel = preload("res://pages/settings/key_test/travel_panel.tscn").instantiate()
	var sensor := Sensor.new()
	root.add_child(sensor)
	root.add_child(panel)
	panel.bind(sensor)
	panel.begin(PackedInt32Array([KEY_D, KEY_F, KEY_J, KEY_K]), true)
	sensor.Configuration.emit(true, false, PackedInt32Array([120, 120, 120, 120]),
		PackedInt32Array([110, 0, 0, 0]), PackedInt32Array([110, 0, 0, 0]))
	var keys := panel.get_node("Keys") as GridContainer
	var live := panel.get_node("Card/Body/Live/Value") as Label
	var peak := panel.get_node("Card/Body/Live/Peak") as Label
	_check(sensor.selected == 0 and keys.get_child(0).text.ends_with("RT") and keys.get_child(1).text == "F",
		"Read per-key configuration")
	sensor.Motion.emit(12, 226)
	_check(live.text == "0.12 mm" and peak.text == "2.26 mm", "Display raw motion and peak separately")
	sensor.Motion.emit(0, 226)
	_check(live.text == "0.00 mm", "A real zero is visible")
	sensor.Motion.emit(-1, 226)
	_check(live.text != "0.00 mm" and peak.text == "2.26 mm", "Missing sample keeps peak only")
	keys.get_child(2).pressed.emit()
	_check(sensor.selected == 2 and peak.text == "—", "Selecting another key clears history")
	sensor.Motion.emit(320, 323)
	sensor.Unavailable.emit()
	_check(live.text == "—" and peak.text == "—", "Device loss clears old values")
	panel.stop()
	_check(sensor.selected == -1 and keys.get_child(2).disabled, "Stop releases the reader")
	print("Key travel panel: %d errors" % errors)
	quit(1 if errors else 0)
