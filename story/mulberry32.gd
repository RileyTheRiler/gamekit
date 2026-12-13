extends RefCounted
## Mulberry32, bit-for-bit the same as the common JavaScript mulberry32 (Math.imul version).
## Seeded runs in Godot and in the browser draw the same numbers in the same order.

const MASK := 0xFFFFFFFF

var a: int


func _init(seed: int) -> void:
	a = seed & MASK


## Low 32 bits of x * y, like Math.imul, without overflowing 64-bit ints.
static func imul(x: int, y: int) -> int:
	x &= MASK
	y &= MASK
	var hi := ((x >> 16) * y) & 0xFFFF
	return ((hi << 16) + (x & 0xFFFF) * y) & MASK


func next() -> float:
	a = (a + 0x6D2B79F5) & MASK
	var t := imul(a ^ (a >> 15), a | 1)
	t = ((t + imul(t ^ (t >> 7), t | 61)) & MASK) ^ t
	return float((t ^ (t >> 14)) & MASK) / 4294967296.0
