extends SceneTree
## Standalone check for the UI module. No game data or assets needed.
const Box := preload("res://addons/gamekit/ui/dialogue_box.gd")
var picked := -1


func _initialize() -> void:
	run.call_deferred()


func run() -> void:
	var box := Box.new()
	root.add_child(box)
	var portrait := GradientTexture1D.new()
	box.speaker(box.left,"Guide",portrait)
	box.speaker(box.right,"")
	if box.right.visible or box.left.get_node("Face").texture != portrait:
		return fail("speaker slots")
	box.actions.add_child(Label.new())
	var first := box.numbered(0,"Wait",func(): picked = 0)
	var second := box.numbered(1,"Leave",func(): picked = 1)
	first.disabled = true
	box.focus_first()
	if not second.has_focus() or box.activate(0) or box.activate(2) or box.activate(-1):
		return fail("focus or disabled action")
	if not box.activate(1) or picked != 1 or not second.text.begins_with("2."):
		return fail("numbered action")
	box.hide()
	if box.activate(1):
		return fail("hidden actions")
	box.show()
	box.clear_actions()
	box.speaker(box.left,"")
	if box.actions.get_child_count() or box.activate(0) or box.left.get_node("Face").texture:
		return fail("stale dialogue")
	await Box.fade_in(box,0.01).finished
	if not box.modulate.is_equal_approx(Color.WHITE):
		return fail("fade")
	print("PASS dialogue box")
	quit()


func fail(reason: String) -> void:
	push_error(reason)
	quit(1)
