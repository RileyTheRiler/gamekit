extends RefCounted
## Local, seeded decisions. The caller owns actions and animation.
var rng := RandomNumberGenerator.new()
var now := 0.0
var facts := {}
var _events := {}
var _ready_at := {}
var _last := {}

func _init(initial_seed := -1):
	if initial_seed < 0:
		rng.randomize()
	else:
		rng.seed = initial_seed

func advance(seconds: float) -> void:
	now += maxf(0.0,seconds)
	for key in _events.keys():
		if _events[key] <= now:
			_events.erase(key)

func notify_event(key: String, lifetime := 6.0) -> void:
	if lifetime > 0:
		_events[key] = now + lifetime

func requires_met(required: Dictionary) -> bool:
	for key in required:
		if not facts.has(key) or facts[key] != required[key]:
			return false
	return true

## Choose one eligible action, preferring the highest priority then weighted variety.
## Ids identify actions within a channel. Events are consumed only on selection.
func choose(channel: String, options: Array) -> Dictionary:
	var eligible := []
	var priority := -INF
	var timers: Dictionary = _ready_at.get_or_add(channel,{})
	for item in options:
		var id: String = item.id
		if timers.get(id,0.0) > now or item.get("weight",1.0) <= 0:
			continue
		if item.has("event") and not _events.has(item.event):
			continue
		if not requires_met(item.get("when",{})):
			continue
		var rank := float(item.get("priority",0))
		if rank > priority:
			eligible.clear()
			priority = rank
		if rank == priority:
			eligible.append(item)
	if eligible.is_empty():
		return {}
	if eligible.size() > 1:
		var previous = _last.get(channel)
		var fresh := eligible.filter(func(item): return item.id != previous)
		if not fresh.is_empty():
			eligible = fresh
	var weights := PackedFloat32Array()
	for item in eligible:
		weights.append(item.get("weight",1.0))
	var result: Dictionary = eligible[rng.rand_weighted(weights)]
	_last[channel] = result.id
	timers[result.id] = now + maxf(0.0,result.get("cooldown",0.0))
	if result.has("event"):
		_events.erase(result.event)
	return result
