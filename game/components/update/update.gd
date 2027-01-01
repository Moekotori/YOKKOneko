extends VBoxContainer

const IssueText := preload("res://components/issue_text.gd")

@onready var card: PanelContainer = $Card
@onready var badge: Button = $Version
@onready var heading: Label = %Heading
@onready var notes: Label = %Notes
@onready var action: Button = %Action
@onready var meter: ProgressBar = %Meter
@onready var status: Label = %Status

const Motion := preload("res://components/motion/preference.gd")
const PageTurn := preload("res://components/transitions/page_turn.gd")
@onready var _entry := preload("res://components/motion/reveal.gd").new(card)
var _model: Node
var _installed := ""
var _available := ""
var _size := 0
var _phase := "idle"
var _dismissed := false

func bind(model: Node) -> void:
	_model = model
	_installed = model.Initialize()
	if _installed.is_empty():
		hide()
		return
	model.Checked.connect(_checked)
	model.Transferred.connect(_progress)
	model.Prepared.connect(_prepared)
	model.Failed.connect(_failed)
	badge.pressed.connect(_toggle)
	%Later.pressed.connect(_collapse)
	action.pressed.connect(_run)
	badge.text = "v" + _installed
	_check()

func _toggle() -> void:
	if card.visible:
		_collapse()
		return
	_dismissed = false
	card.show()
	_entry.play(0.12, 0.18)
	if _phase == "idle":
		_check()

func _collapse() -> void:
	_dismissed = true
	PageTurn.popover(card, Motion.of(self).enabled)
	card.hide()
	badge.release_focus()

func _check() -> void:
	_phase = "checking"
	_available = ""
	badge.text = "v" + _installed
	heading.text = "v" + _installed
	status.display("update.checking")
	%Scroll.hide()
	meter.hide()
	action.hide()
	_model.CheckNow()

func _checked(version: String, changes: String, bytes: int) -> void:
	_available = version
	_size = bytes
	if version.is_empty():
		_phase = "idle"
		badge.text = "v" + _installed
		status.display("update.current")
		return
	_phase = "available"
	heading.text = "v%s  →  v%s" % [_installed, version]
	notes.text = changes
	%Scroll.visible = not changes.is_empty()
	notes.show()
	action.text = "update.get"
	_translate()
	action.show()
	if not _dismissed and not card.visible:
		card.show()
		_entry.play(0.12, 0.18)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and _available:
		_translate()

func _translate() -> void:
	badge.text = tr("update.badge") % _available
	if _phase == "available" and action.text == "update.get":
		status.display("update.size", [String.humanize_size(_size)])

func _run() -> void:
	match _phase:
		"available":
			_phase = "loading"
			action.text = "update.pause"
			meter.show()
			_progress(0, _size)
			_model.DownloadUpdate()
		"loading":
			_model.PauseTransfer()
		"ready":
			_model.RestartUpdated()
		"error":
			_check()

func _progress(done: int, total: int) -> void:
	meter.value = float(done) / maxf(1.0, total)
	status.display("%s / %s" % [String.humanize_size(done), String.humanize_size(total)])

func _prepared() -> void:
	_phase = "ready"
	meter.value = 1
	status.display("update.ready")
	action.text = "update.restart"

func _failed(paused: bool, reason: String) -> void:
	if paused:
		_phase = "available"
		status.display("update.paused")
		action.text = "update.resume"
	else:
		_phase = "error"
		if reason:
			status.display("update.reason", [IssueText.new(reason)])
		else:
			status.display("update.failed")
		action.text = "update.retry"
	action.show()
