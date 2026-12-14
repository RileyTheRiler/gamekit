extends SkeletonModifier3D
## Aim the right arm and hand at a target node (a torch, a lamp) while the idle clip plays underneath.
## Set `target` before adding it under a Skeleton3D. Expects Mixamo-style bone names.
var target: Node3D
var chain: Array[int] = []

func _ready() -> void:
	var sk := get_skeleton()
	for part in ["RightArm","RightForeArm","RightHand","RightHandIndex1"]:
		for bone in sk.get_bone_count():
			if sk.get_bone_name(bone).ends_with(part):
				chain.append(bone)
				break
	if chain.size() != 4:
		push_error("hold_prop: no Mixamo-style right arm chain; turning off")
		active = false


func _process_modification() -> void:
	var sk := get_skeleton()
	var local := sk.global_basis.inverse() * target.global_basis
	for i in 3:
		var pose := sk.get_bone_global_pose(chain[i])
		var axis := sk.get_bone_global_pose(chain[i+1]).origin - pose.origin
		var aim := local * Vector3(-0.33,-0.93,0.24)
		if i == 1:
			aim = local * Vector3(-0.28,0.14,0.95)
		elif i == 2:
			aim = sk.to_local(target.global_position)-pose.origin
		pose.basis = Basis(Quaternion(axis.normalized(),aim.normalized()))*pose.basis
		sk.set_bone_global_pose(chain[i],pose)
