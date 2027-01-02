extends RefCounted
## Use the actual chart picker so the next round loads its own BMS layout.

static func apply(page: Node, index: int, theme: String, deadline: int) -> bool:
	var picker := page.get_node("SkinPicker")
	var tree := page.get_tree()
	page.get_node("Select").bars.get_node("Header/Skins").pressed.emit()
	while picker._busy and Time.get_ticks_msec() < deadline:
		await tree.process_frame
	if picker._busy or not picker.visible or picker.list.item_count <= index \
			or picker.list.get_item_metadata(index).name != theme:
		return false
	if picker.list.is_selected(index):
		picker.close()
	else:
		picker.list.select(index)
		picker.list.item_selected.emit(index)
		while picker._busy and Time.get_ticks_msec() < deadline:
			await tree.process_frame
		if picker._busy or picker.get_node("%Apply").disabled:
			return false
		picker.get_node("%Apply").pressed.emit()
		while picker._busy and Time.get_ticks_msec() < deadline:
			await tree.process_frame
	return not picker.visible
