class_name ElasticLines
extends Node2D
class SagState:
	var sag: float = 0.0
	var sag_vel: float = 0.0
const SHOW_THRESHOLD: float = 0.1
const ALPHA_FADE_LOW: float = 0.1
const ALPHA_FADE_HIGH: float = 0.22
const COLOR_RELAXED: Color = Color(1.0, 0.85, 0.1, 1.0)
const COLOR_TENSE: Color = Color(1.0, 0.15, 0.05, 1.0)
const WIDTH_RELAXED: float = 3.0
const WIDTH_TENSE: float = 1.5
const MAX_SAG: float = 35.0
const SAG_SPRING_K: float = 10.0
const SAG_DAMPING: float = 0.25
const BEZIER_SEGMENTS: int = 12
var _throw_controller: Node
var _camera: Camera2D
var _sag_states: Dictionary = {}
func setup(tc: Node, cam: Camera2D) -> void:
	_throw_controller = tc
	_camera = cam
func _physics_process(delta: float) -> void:
	if _throw_controller == null or _camera == null:
		return
	var tc: ThrowController = _throw_controller as ThrowController
	if not tc.has_elastic_pull():
		_sag_states.clear()
		return
	var leader: Stone = tc.get_leading_stone()
	if leader == null:
		return
	var max_dist: float = tc.get_cohesion_max_distance_px()
	if max_dist <= 0.0:
		return
	var stones: Array[Stone] = tc.get_stones()
	var active_ids: Dictionary = {}
	for stone: Stone in stones:
		if stone == leader:
			continue
		var gap: float = leader.position.x - stone.position.x
		var t: float = minf(gap / max_dist, 1.0)
		var tension: float = (1.0 - cos(PI * t)) / 2.0
		var sag_target: float = (1.0 - tension) * MAX_SAG
		var id: int = stone.get_instance_id()
		active_ids[id] = true
		var state: SagState
		if _sag_states.has(id):
			state = _sag_states[id] as SagState
		else:
			state = SagState.new()
			_sag_states[id] = state
		var spring_force: float = (sag_target - state.sag) * SAG_SPRING_K
		state.sag_vel += spring_force * delta
		state.sag_vel *= pow(SAG_DAMPING, delta)
		state.sag += state.sag_vel * delta
	var dead_ids: Array[int] = []
	for old_id: int in _sag_states:
		if not active_ids.has(old_id):
			dead_ids.append(old_id)
	for id: int in dead_ids:
		_sag_states.erase(id)
func _process(_delta: float) -> void:
	queue_redraw()
func _draw() -> void:
	if _throw_controller == null or _camera == null:
		return
	var tc: ThrowController = _throw_controller as ThrowController
	if not tc.has_elastic_pull():
		return
	var leader: Stone = tc.get_leading_stone()
	if leader == null:
		return
	var max_dist: float = tc.get_cohesion_max_distance_px()
	if max_dist <= 0.0:
		return
	var draw_scale: float = get_viewport().get_visible_rect().size.x / 640.0
	draw_set_transform(Vector2.ZERO, 0.0, Vector2(draw_scale, draw_scale))
	var leader_screen: Vector2 = _to_screen(leader.position)
	var stones: Array[Stone] = tc.get_stones()
	for stone: Stone in stones:
		if stone == leader:
			continue
		var gap: float = leader.position.x - stone.position.x
		var t: float = minf(gap / max_dist, 1.0)
		var tension: float = (1.0 - cos(PI * t)) / 2.0
		if tension < SHOW_THRESHOLD:
			continue
		var alpha: float = smoothstep(ALPHA_FADE_LOW, ALPHA_FADE_HIGH, tension)
		var color: Color = COLOR_RELAXED.lerp(COLOR_TENSE, tension)
		color.a = alpha
		var width: float = lerpf(WIDTH_RELAXED, WIDTH_TENSE, tension)
		var id: int = stone.get_instance_id()
		var sag: float = 0.0
		if _sag_states.has(id):
			sag = (_sag_states[id] as SagState).sag
		_draw_elastic(_to_screen(stone.position), leader_screen, sag, color, width)
func _to_screen(world_pos: Vector2) -> Vector2:
	return Vector2(world_pos.x - (_camera.position.x - 320.0), world_pos.y)
func _draw_elastic(p0: Vector2, p2: Vector2, sag: float, color: Color, width: float) -> void:
	var p1: Vector2 = (p0 + p2) * 0.5 + Vector2(0.0, sag)
	var points: PackedVector2Array = PackedVector2Array()
	for i: int in range(BEZIER_SEGMENTS + 1):
		var bt: float = float(i) / float(BEZIER_SEGMENTS)
		var inv: float = 1.0 - bt
		var pt: Vector2 = inv * inv * p0 + 2.0 * inv * bt * p1 + bt * bt * p2
		points.append(pt)
	draw_polyline(points, color, width, false)
