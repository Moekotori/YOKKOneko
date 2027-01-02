extends SceneTree
## Hold thumbnail delivery across a list refresh, a difficulty change and card reuse.

const FIRST := preload("res://assets/home/blue-signal.png")
const SECOND := preload("res://assets/home/waterfall-cute.png")
const RECORD := preload("res://pages/song_select/record.svg")

class Catalog extends "res://dev/song_select_preview.gd":
	var pending := true

	func _ready() -> void:
		_rows = _songs("", 0, 0, -1)

	func ThumbnailPending(_index: int) -> bool:
		return pending

	func thumbnail(_data: Dictionary) -> Texture2D:
		return null

var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_errors += 1

func _run() -> void:
	var catalog := Catalog.new()
	root.add_child(catalog)
	var list := preload("res://pages/song_select/carousel.tscn").instantiate()
	list.theme = preload("res://pages/song_select/theme.tres")
	root.add_child(list)
	var song := catalog.Row(0).duplicate()
	list.present(catalog, 1, 0, 0, song, false, catalog.thumbnail, [])
	var jacket: TextureRect = list._active.get_node("Jacket")
	var surface := jacket.material as ShaderMaterial
	_check(jacket.texture != null and jacket.texture != RECORD and not surface.get_shader_parameter("missing"),
			"Fallback flashed while loading")
	list.jacket(song.index, FIRST)
	list.present(catalog, 1, 0, 0, song, false, catalog.thumbnail, [])
	_check(jacket.texture == FIRST, "Refresh dropped the displayed thumbnail")
	var chart := catalog.Level(0, 1)
	song.index = chart.index
	_check(list.select_difficulty(catalog, 1, song, chart, catalog.thumbnail), "Difficulty not visible")
	_check(jacket.texture == FIRST, "Difficulty change flashed the fallback")
	list.jacket(chart.index, SECOND)
	list.jacket(0, FIRST)
	_check(jacket.texture == SECOND, "Old difficulty replaced the new cover")
	catalog._rows.pop_front()
	list.present(catalog, 1, 0, 0, catalog.Row(0), false, catalog.thumbnail, [])
	list.jacket(chart.index, SECOND)
	_check(list._active.get_node("Jacket") == jacket and jacket.texture != SECOND and jacket.texture != RECORD,
			"Recycled card showed another song or the record")
	list.jacket(10, null)
	var print_key: Vector4 = surface.get_shader_parameter("landscape")
	_check(jacket.texture != RECORD and surface.get_shader_parameter("missing") and print_key.x >= 0,
			"Failed thumbnail should show a landscape")
	catalog.pending = false
	var previous := catalog.Row(0)
	catalog._rows.pop_front()
	list.present(catalog, 1, 0, 0, catalog.Row(0), false, catalog.thumbnail, [])
	_check(jacket.texture != RECORD and surface.get_shader_parameter("missing")
			and surface.get_shader_parameter("landscape") != print_key, "Recycled landscape was not updated")
	list.present(catalog, 1, 0, 0, previous, false, catalog.thumbnail, [])
	_check(surface.get_shader_parameter("landscape") == print_key, "Revisiting changed the landscape")
	list.jacket(previous.index, FIRST)
	_check(jacket.texture == FIRST and not surface.get_shader_parameter("missing"), "Artwork lost priority")
	print("Jacket checks: ", _errors, " errors")
	quit(int(_errors != 0))
