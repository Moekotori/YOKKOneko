extends Control
## Adjustments use the track's space. Neither the main menu nor its hit areas move.

const PageTurn := preload("res://components/transitions/page_turn.gd")
var _transition: Tween
@onready var _inset: float = $Sheet.offset_left

func _ready() -> void:
	hidden.connect(_stop)

func _stop() -> void:
	if _transition:
		_transition.kill()
		_transition = null
		$Jacket.position.x = 0.0
		$Sheet.position.x = _inset
		$Sheet.modulate.a = 1.0
		$Jacket.modulate.a = 1.0

func display(open: bool, motion: bool) -> void:
	var animate := motion and is_visible_in_tree()
	if animate:
		PageTurn.popover($Jacket if open else $Sheet/Surface, true)
	_stop()
	$Jacket.visible = not open
	$Sheet.visible = open
	var content: Control = $Sheet if open else $Jacket
	var x := _inset if open else 0.0
	if animate:
		_transition = create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_transition.tween_property(content, "modulate:a", 1.0, 0.19).from(0.0)
		_transition.tween_property(content, "position:x", x, 0.26).from(x + (36.0 if open else -22.0))
