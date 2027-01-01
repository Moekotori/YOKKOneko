extends HBoxContainer

@export var caption: String

func present(data: Dictionary) -> void:
	$Caption.text = caption
	$Score.text = str(data.score)
	$Accuracy.text = "%.2f%%" % data.accuracy
	$Combo.display("trial.combo", [data.combo])
	$Miss.display("trial.miss", [data.miss])
