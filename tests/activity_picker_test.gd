extends SceneTree
const Picker := preload("res://addons/gamekit/staging/activity_picker.gd")
func _init():
	var p := Picker.new(14)
	var pair := [{"id":"a"},{"id":"b"}]
	var first := p.choose("work",pair)
	assert(p.choose("work",pair).id != first.id)
	assert(Picker.new(14).choose("work",pair) == first)
	var urgent := {"id":"reply","priority":5,"event":"call","when":{"awake":true},"cooldown":4}
	p.notify_event("call")
	assert(p.choose("social",[urgent]).is_empty())
	p.facts.awake = true
	assert(p.choose("social",pair+[urgent]) == urgent)
	assert(p.choose("social",[urgent]).is_empty())
	p.notify_event("call",1.0)
	assert(p.choose("social",[urgent]).is_empty())
	p.advance(5)
	assert(p.choose("social",[urgent]).is_empty())
	p.notify_event("call")
	assert(p.choose("social",[urgent]) == urgent)
	assert(p.choose("work",[{"id":"never","weight":0}]).is_empty())
	print("PASS activity selection, conditions, event consumption, cooldown and replay")
	quit()
