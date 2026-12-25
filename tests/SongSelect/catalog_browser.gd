extends SceneTree

const Browser := preload("res://pages/song_select/catalog_browser.gd")
const Navigation := preload("res://pages/song_select/navigation.gd")

class Catalog extends Node:
	signal Scanned(message: String)
	signal Listed(count: int, selected: int)
	var source := ""

	func IsReplayFile(path: String) -> bool:
		return path.ends_with(".osr")

	func Scan(path: String, _name: String) -> void:
		source = path

	func Filter(_text: String, _mode: int, _shelf: int, _order: int, _target: int, _pack: int, _kind: int) -> void:
		pass

	func FindLevel(_row: int, chart: int) -> int:
		return 1 if chart == 42 else 0

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var catalog := Catalog.new()
	var query := LineEdit.new()
	var debounce := Timer.new()
	for node in [catalog, query, debounce]:
		root.add_child(node)
	var browser := Browser.new()
	var navigation := Navigation.new()
	navigation.bind(query)
	browser.bind(catalog, navigation, debounce)
	var events: Array[String] = []
	browser.listed.connect(func(_count: int, _selected: int, level: int) -> void:
		events.append("list %d" % level))
	browser.replay_requested.connect(func(path: String) -> void: events.append(path))
	browser.start("initial.osr")
	if not browser.loading or catalog.source.is_empty() or catalog.source.ends_with(".osr"):
		push_error("A replay must wait for the initial library")
		quit(1)
		return
	catalog.Scanned.emit("")
	browser.filter("", 1, 42)
	browser.queue_filter("new search")
	catalog.Listed.emit(1, 0)
	browser.open_file("latest.osr")
	browser.filter("new search", 1, 42)
	catalog.Listed.emit(1, 0)
	catalog.Listed.emit(0, -1)
	if events != ["list 1", "list 1", "latest.osr", "list 0"] or browser.loading or browser.filtering:
		push_error("Replay should open once after the latest query finishes. Received %s" % [events])
		quit(1)
		return
	print("Deferred selection and replay checks passed")
	quit()
