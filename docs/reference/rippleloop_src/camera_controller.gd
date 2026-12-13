extends Node
@export var camera_lerp_speed: float = 5.0
@export var offset_lerp_speed: float = 1.5
@export var max_lookahead: float = 300.0
@export var max_lookbehind: float = -300.0
@export var equilibrium_speed: float = 4.0
@export var low_speed_threshold: float = 1.5
@export var high_speed_threshold: float = 6.5
@export var trailing_stone_margin: float = 10.0
@export var leader_right_margin: float = 60.0
@export var floor_blend_window: float = 200.0
@export var floor_boost_px: float = 200.0
var _camera: Camera2D
var _throw_controller: Node
var _current_offset: float = 0.0
var _is_active: bool = false
var _spawn_floor_x: float = 0.0
var _physics_x: float = 0.0
var _prev_physics_x: float = 0.0
func setup(camera: Camera2D, throw_controller: Node) -> void:
	_camera = camera
	_throw_controller = throw_controller
func set_active(active: bool) -> void:
	_is_active = active
	if active:
		_physics_x = _camera.position.x
		_prev_physics_x = _physics_x
		_current_offset = 0.0
func set_spawn_floor(x: float) -> void:
	_spawn_floor_x = x
func physics_update(delta: float) -> void:
	if not _is_active:
		_physics_x = _camera.position.x
		_prev_physics_x = _physics_x
		return
	_prev_physics_x = _physics_x
	_camera.position.x = _physics_x
	_step(delta)
	_physics_x = _camera.position.x
func render_update() -> void:
	if _is_active:
		_camera.position.x = lerpf(_prev_physics_x, _physics_x, Engine.get_physics_interpolation_fraction())
func _step(delta: float) -> void:
	var leading: Stone = _throw_controller.get_leading_stone()
	if leading == null:
		return
	var vp_w: float = 640.0
	var speed_x: float = leading.get_velocity().x / GameManager.PIXELS_PER_METER
	var base_offset: float
	if speed_x <= low_speed_threshold:
		base_offset = max_lookbehind
	elif speed_x >= high_speed_threshold:
		base_offset = max_lookahead
	elif speed_x < equilibrium_speed:
		var speed_t: float = (speed_x - low_speed_threshold) / (equilibrium_speed - low_speed_threshold)
		base_offset = lerpf(max_lookbehind, 0.0, speed_t)
	else:
		var speed_t: float = (speed_x - equilibrium_speed) / (high_speed_threshold - equilibrium_speed)
		base_offset = lerpf(0.0, max_lookahead, speed_t)
	var base_target_x: float = leading.position.x + base_offset
	var min_reachable_x: float = leading.position.x + max_lookbehind - vp_w / 2.0
	var last_stone_x: float = leading.position.x
	for stone: Stone in _throw_controller.get_stones():
		if stone == leading:
			continue
		if stone.position.x < min_reachable_x:
			continue
		if stone.position.x < last_stone_x:
			last_stone_x = stone.position.x
	var target_x: float = base_target_x
	if last_stone_x < leading.position.x:
		var trailing_desired_x: float = last_stone_x + vp_w / 2.0 - trailing_stone_margin
		target_x = maxf(leading.position.x + max_lookbehind, minf(leading.position.x + max_lookahead, minf(base_target_x, trailing_desired_x)))
	var min_camera_x: float = maxf(leading.position.x - (vp_w / 2.0 - leader_right_margin), _spawn_floor_x)
	target_x = maxf(target_x, min_camera_x)
	_current_offset = lerpf(_current_offset, target_x - leading.position.x,
			1.0 - exp(-offset_lerp_speed * delta))
	var cam_target: float = leading.position.x + _current_offset
	var gap: float = _camera.position.x - min_camera_x
	var t: float = clampf(gap / floor_blend_window, 0.0, 1.0)
	var effective_target: float = cam_target + floor_boost_px * (1.0 - t)
	_camera.position.x = lerpf(_camera.position.x, effective_target,
			1.0 - exp(-camera_lerp_speed * delta))
