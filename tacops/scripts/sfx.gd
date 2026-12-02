class_name Sfx
## Procedurally generated sound effects (no audio files / licences needed).

static var _cache := {}


static func _noise(duration: float, decay: float, tone: float = 0.0, rate: int = 22050) -> AudioStreamWAV:
	var n := int(duration * rate)
	var data := PackedByteArray()
	data.resize(n * 2)
	var rng := RandomNumberGenerator.new()
	rng.seed = 7
	for i in n:
		var t := float(i) / rate
		var env := exp(-t * decay)
		var s := rng.randf_range(-1.0, 1.0) * (1.0 - tone) + sin(t * TAU * 140.0) * tone
		data.encode_s16(i * 2, int(clampf(s * env, -1.0, 1.0) * 30000))
	var w := AudioStreamWAV.new()
	w.format = AudioStreamWAV.FORMAT_16_BITS
	w.mix_rate = rate
	w.data = data
	return w


static func get_stream(id: String) -> AudioStreamWAV:
	if not _cache.has(id):
		match id:
			"shot": _cache[id] = _noise(0.25, 22.0, 0.15)
			"heavy": _cache[id] = _noise(0.5, 10.0, 0.3)
			"hit": _cache[id] = _noise(0.08, 40.0, 0.8)
			"click": _cache[id] = _noise(0.05, 80.0)
			"beep": _cache[id] = _noise(0.15, 6.0, 1.0)
			_: _cache[id] = _noise(0.1, 30.0)
	return _cache[id]


static func play(parent: Node, id: String, pos: Vector3 = Vector3.INF, vol_db: float = 0.0) -> void:
	if DisplayServer.get_name() == "headless":
		return
	if pos == Vector3.INF:
		var p := AudioStreamPlayer.new()
		p.stream = get_stream(id)
		p.volume_db = vol_db
		parent.add_child(p)
		p.finished.connect(p.queue_free)
		p.play()
	else:
		var p3 := AudioStreamPlayer3D.new()
		p3.stream = get_stream(id)
		p3.volume_db = vol_db
		p3.unit_size = 12.0
		parent.add_child(p3)
		p3.global_position = pos
		p3.finished.connect(p3.queue_free)
		p3.play()
