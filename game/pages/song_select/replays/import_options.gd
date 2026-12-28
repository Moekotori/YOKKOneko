extends VBoxContainer
## Source controls and paginated import diagnostics. No playback or ranking state.
signal browse(folder: bool)
signal scan
signal automatic
signal folders
signal issues
signal pending(search: String, first: int, count: int)
const Row := preload("res://pages/song_select/replays/row.tscn")
const PAGE := 4
var _first := 0
@onready var _results_in := preload("res://components/motion/reveal.gd").new(%Rows)

func _ready() -> void:
	%Files.pressed.connect(browse.emit.bind(false))
	%Directory.pressed.connect(browse.emit.bind(true))
	%Scan.pressed.connect(scan.emit)
	%Auto.pressed.connect(automatic.emit)
	%Sources.pressed.connect(folders.emit)
	%Issues.pressed.connect(issues.emit)
	%Prev.pressed.connect(_request.bind(-PAGE))
	%Next.pressed.connect(_request.bind(PAGE))
	%Search.text_changed.connect(func(_text: String) -> void: $SearchDelay.start())
	$SearchDelay.timeout.connect(_request.bind(0))

func show_auto(enabled: bool) -> void:
	%Auto.text = "replays.auto_on" if enabled else "replays.auto_off"

func started() -> void:
	%Scan.text = "replays.stop"
	%Issues.hide()
	%Status.display("replays.scanning")
	%Files.disabled = true
	%Directory.disabled = true

func progress(done: int, total: int) -> void:
	%Status.display("replays.progress", [done, total])

func report(data: Dictionary) -> void:
	%Scan.text = "replays.scan"
	%Files.disabled = false
	%Directory.disabled = false
	%Issues.visible = data.has("failure") or not data.get("issues", []).is_empty()
	if data.has("failure"):
		%Status.display(data.failure)
		return
	%Summary.display("replays.summary", [data.ready, data.total])
	%Status.display("replays.result", [data.added, data.duplicates, data.skipped],
		"replays.limit" if data.limited else "")
	$Pending.visible = data.total > data.ready
	if $Pending.visible:
		_request(0)

func stopped() -> void:
	%Scan.text = "replays.scan"
	%Files.disabled = false
	%Directory.disabled = false
	%Status.display("replays.stopped")

func _request(step: int) -> void:
	_first = maxi(0, _first + step) if step else 0
	pending.emit(%Search.text, _first, PAGE)

func unmatched(rows: Array, total: int) -> void:
	while %Rows.get_child_count() < rows.size():
		%Rows.add_child(Row.instantiate())
	for i in %Rows.get_child_count():
		var item := %Rows.get_child(i)
		if i < rows.size():
			item.present(rows[i])
		else:
			item.hide()
	%Prev.disabled = _first == 0
	%Next.disabled = _first + PAGE >= total
	%Counter.text = "%d / %d" % [1 + floori(float(_first) / PAGE), maxi(1, ceili(float(total) / PAGE))]
	$Pending/Hint.text = "replays.match_hint" if total else "replays.no_matches"
	_results_in.play()
