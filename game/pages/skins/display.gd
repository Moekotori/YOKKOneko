extends Control

signal adjusted
signal overview_requested
var _stage_cover := false

func _ready() -> void:
	$Top.value_changed.connect(_adjust.bind($Bottom))
	$Bottom.value_changed.connect(_adjust.bind($Top))
	$Cut.value_changed.connect(_update_amount)
	$Tilt.value_changed.connect(_update_amount)
	$Center.pressed.connect(adjusted.emit)
	$Center.pressed.connect(overview_requested.emit)
	$Plain.pressed.connect(adjusted.emit)
	$Mute.pressed.connect(adjusted.emit)
	$Variants.item_selected.connect(func(_index: int) -> void: adjusted.emit())

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_labels()
		for i in $Variants.item_count:
			var variant: Variant = $Variants.get_item_metadata(i)
			if variant is String:
				$Variants.set_item_text(i, tr("skins.cover") % variant)

func configure(values: Dictionary, variants: PackedStringArray) -> void:
	$Variants.clear()
	$Variants.add_item("skins.cover_default")
	for variant in variants:
		$Variants.add_item(tr("skins.cover") % variant)
		$Variants.set_item_metadata($Variants.item_count - 1, variant)
	_stage_cover = values.stage_cover
	if _stage_cover:
		$Variants.add_item("skins.hide_stage_cover")
	if values.variant == -1 and _stage_cover:
		$Variants.select($Variants.item_count - 1)
	else:
		$Variants.select(values.variant if values.variant >= 0 and values.variant <= variants.size() else 0)
	$Top.set_value_no_signal(values.top)
	$Bottom.set_value_no_signal(values.bottom)
	$Cut.set_value_no_signal(values.cut)
	$Tilt.set_value_no_signal(values.get("tilt", 0))
	$Center.sync(values.center)
	$Plain.sync(values.plain)
	$Mute.sync(values.mute)
	_labels()

func values() -> Dictionary:
	var variant := maxi(0, $Variants.selected)
	if _stage_cover and variant == $Variants.item_count - 1:
		variant = -1
	return {"tilt": int($Tilt.value), "cut": $Cut.value, "top": int($Top.value), "bottom": int($Bottom.value), "center": $Center.button_pressed,
		"plain": $Plain.button_pressed, "variant": variant, "mute": $Mute.button_pressed, "stage_cover": _stage_cover}

func set_busy(busy: bool) -> void:
	$Top.editable = not busy
	$Bottom.editable = not busy
	$Cut.editable = not busy
	$Tilt.editable = not busy
	$Variants.disabled = busy or $Variants.item_count <= 1
	$Center.disabled = busy
	$Plain.disabled = busy
	$Mute.disabled = busy

func _adjust(amount: float, other: HSlider) -> void:
	other.set_value_no_signal(minf(other.value, 90 - amount))
	_labels()
	adjusted.emit()

func _update_amount(_amount: float) -> void:
	_labels()
	adjusted.emit()

func _labels() -> void:
	$TiltAmount.text = "%d%%" % $Tilt.value
	$Tilt.accessibility_name = "%s %d%%" % [tr("skins.tilt"), $Tilt.value]
	$TopAmount.text = "%d%%" % $Top.value
	$BottomAmount.text = "%d%%" % $Bottom.value
	$Top.accessibility_name = tr("skins.top_amount") % $Top.value
	$Bottom.accessibility_name = tr("skins.bottom_amount") % $Bottom.value
	$Amount.text = tr("skins.amount") % $Cut.value if $Cut.value > 0 else "skins.original"
