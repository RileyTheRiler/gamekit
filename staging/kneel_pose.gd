extends SkeletonModifier3D
## Fold a character's legs into a kneel on top of the idle clip, keeping its breathing.
## Raise `weight` from 0 to 1 to kneel. Expects Mixamo-style bone names.
var chains := []
var weight := 0.0

func _ready() -> void:
	var sk := get_skeleton()
	for side in ["Left","Right"]:
		var chain: Array[int] = []
		var parts := ["UpLeg","Leg","Foot","ToeBase"] if sk.find_bone(side+"UpperLeg") < 0 else ["UpperLeg","LowerLeg","Foot"]
		for part in parts:
			for i in sk.get_bone_count():
				if sk.get_bone_name(i).ends_with(side+part):
					chain.append(i)
					break
		if chain.size() != parts.size():
			push_error("kneel_pose: no Mixamo-style %s leg chain; turning off" % side)
			active = false
			return
		chains.append(chain)


func _process_modification() -> void:
	var sk := get_skeleton()
	var actor := sk.get_parent_node_3d()
	while actor != null and not actor.has_meta("kneeling"):
		actor = actor.get_parent_node_3d()
	if actor == null:
		return
	var local := sk.global_basis.inverse() * actor.global_basis
	var directions := [Vector3(0,-1,0.47),Vector3(0,-0.02,-1),Vector3(0,-0.24,-1)]
	for chain in chains:
		for i in chain.size()-1:
			var pose := sk.get_bone_global_pose(chain[i])
			var bone := sk.get_bone_global_pose(chain[i+1]).origin - pose.origin
			var target: Vector3 = local * directions[i]
			var turn := Quaternion(bone.normalized(),target.normalized())
			pose.basis = Basis(Quaternion.IDENTITY.slerp(turn,weight))*pose.basis
			sk.set_bone_global_pose(chain[i],pose)
