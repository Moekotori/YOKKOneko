extends PanelContainer

signal cancelled
signal confirmed

func _ready() -> void:
	%Cancel.pressed.connect(cancelled.emit)
	%Confirm.pressed.connect(confirmed.emit)

func focus_cancel() -> void:
	%Cancel.grab_focus()
