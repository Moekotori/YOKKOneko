extends Node
## Drive status changes synchronously without opening the network or the song library.
signal Progressed(received: int, total: int, checking: bool, source: String)
signal TransfersChanged(jobs: Array)
signal Saved(key: String, identity: String, title: String, visit_library: bool)
var chosen := Vector2i(-1, -1)
var mirror := ""
var _jobs: Array[Dictionary] = []
var _pane: Node

func _init(pane: Node) -> void:
	_pane = pane

func MirrorNames() -> PackedStringArray:
	return PackedStringArray(preload("res://pages/downloads/sample.gd").MIRRORS)

func GetMirror() -> String:
	return mirror

func SetMirror(value: String) -> void:
	mirror = value

func Install(index: int, map: int) -> bool:
	var song := _pane.get_node("%Song")
	var row: Dictionary = {"key": song._key, "title": song.get_node("%Title").text} if song.visible else _pane.get_node("%Catalog")._items[index]
	_jobs.append({"key": row.key, "title": row.title, "art": row.get("art"), "choice": Vector2i(index, map), "problem": "",
		"canceling": false, "browser": row.get("browser", false)})
	_publish()
	return true

func QueueArt() -> Dictionary:
	var art := {}
	for job: Dictionary in _jobs:
		if job.get("art"):
			art[job.key] = job.art
	return art

func _publish() -> void:
	TransfersChanged.emit(_jobs.duplicate(true))
	if _jobs and not _jobs[0].problem:
		chosen = _jobs[0].choice
		if not _jobs[0].browser:
			Progressed.emit(524288, 1048576, false, mirror if mirror else "Sayobot")

func finish() -> void:
	var job: Dictionary = _jobs.pop_front()
	Saved.emit(job.key, "local", job.title, false)
	_publish()

func fail(problem: String) -> void:
	_jobs[0].problem = problem
	_publish()

func RetryTransfer(key: String) -> void:
	assert(key == _jobs[0].key)
	_jobs[0].problem = ""
	_publish()

func RemoveTransfer(key: String) -> void:
	for i in _jobs.size():
		if _jobs[i].key == key:
			_jobs.remove_at(i)
			break
	_publish()

func ClearTransfers() -> void:
	_jobs.clear()
	_publish()
