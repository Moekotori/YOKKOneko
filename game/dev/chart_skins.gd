extends RefCounted
## Standalone previews use the same picker without accessing the player's skin library.

const DEFAULT := {"top": 0, "bottom": 0, "center": false, "plain": false,
	"tilt": 0, "variant": 0, "mute": false, "stage_cover": false}
var _keys := 4
var _selected := {}
var _cut := 0.0
var _layouts := {}
var _picker: Control

func bind(picker: Control) -> void:
	_picker = picker
	picker.requested.connect(_list)
	picker.preview_requested.connect(_preview)
	picker.chosen.connect(_apply)

func open(chart: Dictionary, motion: bool) -> void:
	_keys = chart.get("keys", 4)
	_picker.open(motion)

func _list() -> void:
	var label := "%dK" % _keys
	_picker.listed([{"id": "sample", "name": "Blue Signal", "author": "YOKKO", "format": label, "keys": [_keys]}], _keys, label)
	_picker.preview.ShowDefault(_keys)
	_preview(_selected.get(_keys, ""))

func _preview(id: String) -> void:
	_picker.previewed(id, _cut, _layouts.get(_keys, DEFAULT), PackedStringArray(), "")

func _apply(cut: float, top: int, bottom: int, center: bool, plain: bool, variant: int, mute: bool, tilt: int) -> void:
	_selected[_keys] = _picker.browser.active.info.id
	_cut = cut
	_layouts[_keys] = {"top": top, "bottom": bottom, "center": center, "plain": plain,
		"tilt": tilt, "variant": variant, "mute": mute, "stage_cover": false}
	_picker.applied("")
