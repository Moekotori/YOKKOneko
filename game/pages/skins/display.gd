extends Control

signal adjusted
var _stage_cover := false

func _ready() -> void:
	$Top.value_changed.connect(_adjust.bind($Bottom))
	$Bottom.value_changed.connect(_adjust.bind($Top))
	$Center.pressed.connect(adjusted.emit)
	$Plain.pressed.connect(adjusted.emit)
	$Mute.pressed.connect(adjusted.emit)
	$Variants.item_selected.connect(func(_index: int) -> void: adjusted.emit())

func configure(values: Dictionary, variants: PackedStringArray) -> void:
	$Variants.clear()
	$Variants.add_item("skins.cover_default")
	for variant in variants:
		$Variants.add_item(tr("skins.cover") % variant)
	_stage_cover = values.stage_cover
	if _stage_cover:
		$Variants.add_item("skins.hide_stage_cover")
	if values.variant == -1 and _stage_cover:
		$Variants.select($Variants.item_count - 1)
	else:
		$Variants.select(values.variant if values.variant >= 0 and values.variant <= variants.size() else 0)
	$Top.set_value_no_signal(values.top)
	$Bottom.set_value_no_signal(values.bottom)
	$Center.set_pressed_no_signal(values.center)
	$Plain.set_pressed_no_signal(values.plain)
	$Mute.set_pressed_no_signal(values.mute)
	_labels()

func values() -> Dictionary:
	var variant := maxi(0, $Variants.selected)
	if _stage_cover and variant == $Variants.item_count - 1:
		variant = -1
	return {"top": int($Top.value), "bottom": int($Bottom.value), "center": $Center.button_pressed,
		"plain": $Plain.button_pressed, "variant": variant, "mute": $Mute.button_pressed, "stage_cover": _stage_cover}

func set_busy(busy: bool) -> void:
	$Top.editable = not busy
	$Bottom.editable = not busy
	$Variants.disabled = busy or $Variants.item_count <= 1
	$Center.disabled = busy
	$Plain.disabled = busy
	$Mute.disabled = busy

func _adjust(amount: float, other: HSlider) -> void:
	other.set_value_no_signal(minf(other.value, 90 - amount))
	_labels()
	adjusted.emit()

func _labels() -> void:
	$TopLabel.text = tr("skins.top_amount") % $Top.value
	$BottomLabel.text = tr("skins.bottom_amount") % $Bottom.value
