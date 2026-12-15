extends Button
## Frames are the original YOKKO kbn.gif, including its alternating 120/130 ms delays.
const MESSAGES := ["mascot.combo", "mascot.headphones", "mascot.listen", "mascot.breeze"]
var _index := 0
var _reaction: Tween
var motion := true:
	set(value):
		motion = value
		if is_node_ready():
			if value:
				$Sprite.play()
			else:
				$Sprite.pause()

func _ready() -> void:
	pressed.connect(react)
	$Sprite.play()
	$Bubble.hide()

func react() -> void:
	if _reaction:
		_reaction.kill()
	$Bubble/Text.text = MESSAGES[_index]
	_index = (_index + 1) % MESSAGES.size()
	$Bubble.show()
	$Bubble.modulate.a = 1.0
	_reaction = create_tween()
	if motion:
		_reaction.tween_property($Sprite, "position:y", -34.0, 0.14).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_reaction.tween_property($Sprite, "position:y", 0.0, 0.36).set_trans(Tween.TRANS_BOUNCE).set_ease(Tween.EASE_OUT)
	_reaction.tween_interval(1.6)
	_reaction.tween_property($Bubble, "modulate:a", 0.0, 0.16)
	_reaction.tween_callback($Bubble.hide)
