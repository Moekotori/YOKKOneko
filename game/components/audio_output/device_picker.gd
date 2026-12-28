extends "res://components/dropdown/field.gd"

const Endpoints := preload("res://components/audio_output/endpoints.gd")

func loading() -> void:
	clear()
	disabled = true
	text = tr("audio.loading")
	tooltip_text = ""

func populate(devices: Array, mode: int, current_id: String) -> void:
	clear()
	var match_index := -1
	for info in Endpoints.for_mode(devices, mode, tr("audio.default")):
		var index := item_count
		add_item(info.name)
		set_item_metadata(index, info.id)
		if info.id == current_id:
			match_index = index
	disabled = item_count == 0
	if disabled:
		add_item(tr("audio.missing"))
	elif match_index >= 0:
		select(match_index)
	elif current_id != "":
		select(-1)
		text = tr("audio.choose")
	tooltip_text = text
