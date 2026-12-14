extends SceneTree
const Slot = preload("res://addons/gamekit/story/save_slot.gd")
func _init():
	var base := "user://test-slot-"+str(Time.get_ticks_usec())
	var s = Slot.new(base)
	assert(s.load_text()=="")
	assert(s.save_text("first") and s.save_text("second") and s.save_text("third"))
	var reopened = Slot.new(base)
	assert(reopened.load_text()=="third")
	var f = FileAccess.open(base+str(reopened.latest),FileAccess.WRITE)
	f.store_string("truncated")
	f.close()
	assert(reopened.load_text()=="second" and reopened.recovered)
	assert(reopened.save_text("replacement") and reopened.load_text()=="replacement")
	for i in 2:
		DirAccess.remove_absolute(base+str(i))
	print("PASS save rotation, restart and corruption recovery")
	quit()
