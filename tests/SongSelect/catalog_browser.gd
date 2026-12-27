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

	func Filter(_text: String, _mode: int, _shelf: int, _order: int, _target: int, _pack: int, _kind: int, _chart: int) -> void:
		pass

	func FindLevel(_row: int, chart: int) -> int:
		return 1 if chart == 42 else 0

class UpdatingCatalog extends Catalog:
	var checking := true
	var partial := true
	var changed := false
	var DropAccepted := true

	func ScanDropped(paths: PackedStringArray, _add: bool, _skipped: int) -> void:
		source = paths[0]

	func LibraryChecking() -> bool: return checking
	func LibraryPartial() -> bool: return partial
	func LibraryChanged() -> bool: return changed
	func PrepareLibraryUpdate() -> bool: return true
	func StoreFocus() -> void: pass
	func SaveError() -> String: return ""
	func ActiveSource() -> String: return "library"
	func FocusGroup() -> int: return 0
	func FocusChart() -> int: return 42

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
	var updating := UpdatingCatalog.new()
	root.add_child(updating)
	var live := Browser.new()
	live.bind(updating, navigation, debounce)
	live.replay_requested.connect(func(path: String) -> void: events.append(path))
	events.clear()
	live.open_file("first.osr")
	live.poll()
	live.open_file("next.osr")
	updating.checking = false
	updating.changed = true
	live.poll()
	if not events.is_empty() or updating.source != "@update":
		push_error("Replay was matched against the partial library")
		quit(1)
		return
	updating.partial = false
	updating.changed = false
	updating.Scanned.emit("")
	live.filter("", updating.FocusGroup(), updating.FocusChart())
	updating.Listed.emit(2, 0)
	live.poll()
	updating.checking = true
	live.open_file("unchanged.osr")
	updating.checking = false
	live.poll()
	if events != ["next.osr", "unchanged.osr"]:
		push_error("Missing or repeated replay after library verification")
		quit(1)
		return
	events.clear()
	var files := {"songs": PackedStringArray(["pack.osz"]), "replay": "pair.osr",
		"skins": PackedStringArray(), "skipped": 0}
	for accepted in [false, true]:
		updating.DropAccepted = accepted
		live.drop_files(files)
		updating.Scanned.emit("")
		live.filter("", 0, 42)
		updating.Listed.emit(1, 0)
	if updating.source != "pack.osz" or events != ["pair.osr"]:
		push_error("A paired replay requires a successful drop and a ready list")
		quit(1)
		return
	print("Deferred selection and replay checks passed")
	quit()
