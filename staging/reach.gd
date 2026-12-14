extends SkeletonModifier3D
## Two-bone reach for one arm toward a world-space point, blended by weight.
## Works with both the Mixamo rigs (Arm/ForeArm) and the local rigs (UpperArm/LowerArm).
@export var side := "Right"
var target := Vector3.ZERO
var weight := 0.0
var chain: Array[int] = []

func _ready() -> void:
	var sk := get_skeleton()
	for parts in [["Arm","ForeArm","Hand"],["UpperArm","LowerArm","Hand"]]:
		chain.clear()
		for part in parts:
			for i in sk.get_bone_count():
				if sk.get_bone_name(i).ends_with(side+part):
					chain.append(i)
					break
		if chain.size() == 3:
			return
	push_error("reach: no %s arm chain; turning off" % side)
	active = false


func _turn(bone: int, from: Vector3, to: Vector3) -> void:
	var sk := get_skeleton()
	var pose := sk.get_bone_global_pose(bone)
	var turn := Quaternion(from.normalized(),to.normalized())
	pose.basis = Basis(Quaternion.IDENTITY.slerp(turn,weight))*pose.basis
	sk.set_bone_global_pose(bone,pose)


func _process_modification() -> void:
	if weight <= 0.001:
		return
	var sk := get_skeleton()
	var to_local := sk.global_transform.affine_inverse()
	var goal: Vector3 = to_local * target
	var shoulder := sk.get_bone_global_pose(chain[0]).origin
	var elbow := sk.get_bone_global_pose(chain[1]).origin
	var wrist := sk.get_bone_global_pose(chain[2]).origin
	var a := shoulder.distance_to(elbow)
	var b := elbow.distance_to(wrist)
	var reach := goal - shoulder
	var d := clampf(reach.length(),0.05,(a+b)*0.98)
	var dir := reach.normalized()
	# Let the elbow drop down and slightly out, as a hand offers something.
	var pole := (to_local.basis * Vector3.DOWN).normalized()
	var bend := (pole - dir*pole.dot(dir)).normalized()
	var angle := acos(clampf((a*a + d*d - b*b)/(2*a*d),-1,1))
	var want_elbow := shoulder + dir*a*cos(angle) + bend*a*sin(angle)
	_turn(chain[0], elbow - shoulder, want_elbow - shoulder)
	elbow = sk.get_bone_global_pose(chain[1]).origin
	wrist = sk.get_bone_global_pose(chain[2]).origin
	_turn(chain[1], wrist - elbow, shoulder + dir*d - elbow)
