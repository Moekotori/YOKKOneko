extends HBoxContainer
## One package row. Reuse the page's thumbnail and mirror the live transfer display.
signal remove(key: String)
signal retry(key: String)
const Style := preload("res://pages/downloads/style.gd")
var key := ""
var _tint := Style.DIM

func _ready() -> void:
	$Remove.pressed.connect(func() -> void: remove.emit(key))
	$Retry.pressed.connect(func() -> void: retry.emit(key))
	%Meter.add_theme_stylebox_override("background", Style.UI.panel(Color("484357"), 3))
	%Meter.add_theme_stylebox_override("fill", Style.UI.panel(Style.MINT, 3))

func present(job: Dictionary, number: int, texture: Texture2D) -> void:
	key = job.key
	var failed: bool = not job.problem.is_empty()
	var running := number == 1 and not failed
	_tint = Style.WARNING if failed else (Style.MINT if running else Style.DIM)
	$Order.text = "%02d" % number
	$Order.add_theme_color_override("font_color", _tint)
	$Cover.present(job.title, texture)
	$Info/Title.text = job.title
	$Info/Title.tooltip_text = job.title
	$Info/Context.text = job.get("context", "")
	$Info/Context.visible = not $Info/Context.text.is_empty()
	$Info/Context.tooltip_text = $Info/Context.text
	var state: String = job.problem if failed else ("downloading" if running else "queued")
	%State.text = "download.canceling" if job.canceling else Style.problem_key(state)
	%State.add_theme_color_override("font_color", _tint)
	%Meter.visible = running and not job.canceling
	if not %Meter.visible:
		%Meter.indeterminate = false
		%Speed.hide()
	$Remove.disabled = job.canceling
	$Remove.tooltip_text = "download.cancel" if running else "common.remove"
	$Retry.visible = failed
	var browser: bool = job.get("browser_retry", false)
	$Retry.text = "download.browser" if browser else "download.retry"
	$Retry.tooltip_text = "download.browser_note" if browser else ""
	_describe()
	queue_redraw()

func progress(message: String, value: float, indeterminate: bool, speed: String) -> void:
	%State.text = message
	%Meter.value = value
	%Meter.indeterminate = indeterminate
	%Speed.text = speed
	%Speed.visible = not speed.is_empty()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_describe()

func _describe() -> void:
	$Remove.accessibility_name = tr($Remove.tooltip_text) + " " + $Info/Title.text
	$Retry.accessibility_name = tr($Retry.text) + " " + $Info/Title.text

func _draw() -> void:
	if get_index() > 0:
		draw_line(Vector2(2, 0), Vector2(size.x - 4, 0), Color("ffffff14"), 1)
