extends SceneTree
func _initialize():
	run.call_deferred()
func run():
	var menu = preload("res://addons/gamekit/ui/pause_menu.gd").new()
	root.add_child(menu)
	menu.describe = func(i): return "Existing" if i <= 1 else ""
	menu.open()
	assert(paused and menu.visible)
	menu.browse(true)
	assert(menu.rows.get_child_count()==8)
	menu._select(1,true,true)
	assert(menu.page=="confirm_save")
	menu.back()
	assert(menu.page=="save")
	menu.back()
	menu.back()
	assert(not paused and not menu.visible)
	menu.open(true)
	assert(menu.page=="load" and menu.rows.get_child(4).disabled)
	menu.back()
	assert(not paused)
	print("PASS pause, manual slots, overwrite cancellation and title browser")
	quit()
