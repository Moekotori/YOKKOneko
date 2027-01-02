extends Node
## Forward management commands through the same catalog as song selection.
signal scan_requested(path: String, add: bool)
signal mount_requested(paths: PackedStringArray)
signal add_requested
signal download_requested
const PanelView := preload("res://pages/library/library.gd")
var _catalog: Node
var _panel: PanelView

func bind(catalog: Node, panel: PanelView) -> void:
	_catalog = catalog
	_panel = panel
	_catalog.Scanned.connect(_scanned)
	if _catalog.has_signal("LibraryUpdateAvailable"):
		_catalog.LibraryUpdateAvailable.connect(_changed)
	$Refresh.timeout.connect($Inventory.RefreshMounted.bind(catalog))
	_panel.dismissed.connect($Refresh.stop)
	$Locations.Found.connect(_found)
	$Inventory.Counted.connect(_panel.update_source)
	$Inventory.JacketLoaded.connect(_panel.set_cover)
	_panel.source_selected.connect($Inventory.SelectSource)
	_panel.dismissed.connect($Locations.Cancel)
	_panel.dismissed.connect($Inventory.Cancel)
	_panel.browse.connect(_open)
	_panel.remove_requested.connect(_remove)
	_panel.mount.connect(mount_requested.emit)
	_panel.search_requested.connect(_search)
	_panel.enable_discovery(OS.has_feature("windows"))
	_panel.add_requested.connect(add_requested.emit)
	_panel.download_requested.connect(download_requested.emit)

func _scanned(_message: String) -> void:
	if _panel.visible:
		_discover()

func _changed() -> void:
	if _panel.visible and $Refresh.is_stopped():
		$Refresh.start()

func open() -> void:
	_panel.present()
	_discover()

func _discover() -> void:
	var sources: PackedStringArray = _catalog.Folders()
	var active: String = _catalog.ActiveSource()
	var merged: Dictionary = _catalog.LibrarySummary() if active == "@all" and not _catalog.LibraryPartial() else {}
	_panel.set_sources(sources, active, merged)
	$Locations.Find(sources, "")
	$Inventory.LoadSources(_catalog, _panel.selected_index())

func _search(folder: String) -> void:
	$Locations.Find(_catalog.Folders(), folder)

func _found(locations: Array) -> void:
	var available: Array[Dictionary] = []
	for location: Dictionary in locations:
		if location.index < 0:
			available.append(location)
		else:
			_panel.update_source(location.index, {"client": location.name})
	_panel.set_available(available)

func _remove(path: String) -> void:
	var index: int = _catalog.Folders().find(path)
	if index >= 0:
		_catalog.RemoveFolder(index)
		_open("@restore")

func _open(path: String) -> void:
	scan_requested.emit(path, false)
