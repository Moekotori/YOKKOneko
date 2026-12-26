extends RefCounted
## The real picker and the standalone fixture share the same Mod and judgement bindings.

static func bind(page: Control, mods: Control, judgement: Control) -> void:
	page.rate_requested.connect(mods.set_playback_rate)
	mods.applied.connect(page.show_mods)
	page.judgement_requested.connect(judgement.open.bind(mods.model))
	page.chart_changed.connect(func(chart: Dictionary) -> void:
		judgement.for_chart(chart, mods.model)
		page.set_judgement(judgement.model.Selection())
	)
	page.od_requested.connect(func(value: float, automatic: bool) -> void:
		judgement.quick_od(value, automatic)
		page.set_judgement(judgement.model.Selection())
	)
	judgement.closed.connect(func(_caption: String) -> void:
		page.process_mode = Node.PROCESS_MODE_INHERIT
		page.set_judgement(judgement.model.Selection())
	)
	page.set_judgement(judgement.model.Selection())
	page.show_mods(mods.summary())
