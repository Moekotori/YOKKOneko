extends RefCounted
## Share the song picker's settings, mix, Mod and judgement bindings with its preview.
const Tuning := preload("res://app/play_tuning.gd")

static func bind_mixer(page: Control, tuning: Tuning) -> void:
	page.popups.tuning = tuning
	page.popups.mixer.mix_changed.connect(func(music: int, hits: int) -> void:
		if tuning.write({"music": music, "hits": hits}, "") != OK:
			page.popups.refresh_mixer()
			page.show_status("studio.save_error")
	)

static func bind_settings(page: Control, drawer: Control, judgement: Control,
		show_settings: Callable, refresh: Callable) -> void:
	drawer.judgement_model = judgement.model
	judgement.tree_exiting.connect(func() -> void:
		if is_instance_valid(drawer) and drawer.judgement_model == judgement.model:
			drawer.judgement_model = null
	, Object.CONNECT_ONE_SHOT)
	page.settings_requested.connect(func() -> void:
		show_settings.call()
		await drawer.hidden
		page.process_mode = Node.PROCESS_MODE_INHERIT
		page.set_judgement(judgement.model.Selection())
		refresh.call()
	)

static func bind(page: Control, mods: Control, judgement: Control, scroll: Node) -> void:
	page.info.bind_scroll(scroll)
	page.chart_changed.connect(scroll.select_chart)
	page.rate_requested.connect(mods.set_playback_rate)
	page.exact_rate_requested.connect(mods.set_exact_rate)
	page.info.match_rate_requested.connect(mods.set_exact_rate)
	page.bpm_requested.connect(mods.set_target_bpm)
	page.clear_mods_requested.connect(mods.clear_mods)
	page.sv_chart_changed.connect(mods.select_sv_chart)
	page.nsv_requested.connect(mods.toggle_nsv)
	mods.scroll_changed.connect(page.update_scroll_mod)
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
