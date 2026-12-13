class_name Stone
extends Area2D
const BOOST_EFFECT_SCENE: PackedScene = preload ("res://scenes/visual_effects/boost_effect/boost_effect.tscn")
signal bounced(world_pos: Vector2, impact_speed: float)
signal sank(distance_m: float)
signal surf_started()
signal hit_obstacle(world_pos: Vector2)
@export var water_y: float = 304.0
var launch_speed: float
var launch_angle_deg: float
var stone_gravity: float
var max_speed: float
var bounce_speed_damping: float
var bounce_damping_variance: float
var damping_rng: RandomNumberGenerator = RandomNumberGenerator.new()
var bounce_flat_speed_loss: float
var bounce_angle_optimal_deg: float
var bounce_stabilization: float
var bounce_sink_angle_low_deg: float
var bounce_window_low_deg: float
var bounce_window_high_deg: float
var bounce_sink_angle_high_deg: float
var bounce_angle_penalty_low: float
var bounce_angle_penalty_high: float
var air_drag_coeff: float
var min_bounce_speed: float
var impulse_angle_deg: float
var sank_from_bad_angle: bool = false
var spawn_index: int = 0
var layer_viewport_index: int = 0
var surf_boost_speed: float
var surf_pending: bool = false
var _is_surfing: bool = false
var cohesion_accel_x: float = 0.0
var cohesion_velocity_floor_x: float = 0.0
var slipstream_max_dist_px: float = 0.0
var slipstream_spread_ratio: float = 0.0
var obstacle_speed_multiplier: float
var vine_speed_multiplier: float
var spin: float
var spin_decay_air: float
var spin_decay_bounce_base: float
var spin_decay_bounce_slope: float
var spin_min: float
var grapple_angle_deg: float
var is_bird_grabbed: bool = false
var carrier_bird: Bird = null
var bird_target_pos: Vector2 = Vector2.ZERO
var _bird_grab_start_pos: Vector2 = Vector2.ZERO
var _bird_grab_timer: float = 0.0
const BIRD_CATCH_SNAP_DURATION: float = 0.35
var _grapple_active: bool = false
var _grapple_anchor: Vector2
var _grapple_length: float
var _grapple_release_angle_rad: float
var is_saw_active: bool = false
var collectible_speed_boost: float
const OBSTACLE_IMMUNITY_DURATION: float = 0.3
var _obstacle_immunity_timer: float = 0.0
const POST_IMPULSE_FORCE_MULTIPLIER: float = 1.8
var _post_impulse_bounce: bool = false
const ANGLE_FACTOR: float = 2.0
const SPIN_RATE: float = 0.15
const SPIN_MAX_ANGULAR_VEL: float = 24.0
const SPIN_MIN_SCALE_RATIO: float = 0.5
const SPIN_MAX_ROTATION_OFFSET: float = 0.25
const SPIN_MIN_DAMPING: float = 0.82
const WATER_JET_MAX_ANGLE_DEG: float = 75.0
const MAX_UPWARD_SPEED_PX_S: float = 500.0
var _velocity: Vector2 = Vector2.ZERO
var _is_active: bool = false
var _start_x: float = 0.0
var _spin_angle: float = 0.0
var _base_sprite_scale_x: float = 0.0
var _physics_position: Vector2 = Vector2.ZERO
var _prev_physics_position: Vector2 = Vector2.ZERO
@onready var _sprite: Sprite2D = $Sprite2D
@onready var _glow_trail: Line2D = $GlowTrail
@onready var _trail: Line2D = $Trail
@onready var _slipstream_effect: SlipstreamEffect = $SlipstreamEffect
@onready var _vine_line: Line2D = $VineLine
var trail_enabled: bool = true
var trail_max_points: int = 8
var trail_color_gradient: Gradient
var trail_speed_stops_ms: PackedFloat32Array = PackedFloat32Array([3.0, 5.0, 7.0, 9.0, 11.0, 13.0])
var trail_speed_blend_window_ms: float = 0.6
var trail_width_head: float = 5.0
var trail_width_tail: float = 0.0
var trail_width_fast_multiplier: float = 1.5
var trail_glow_width_multiplier: float = 4.0
var trail_glow_alpha: float = 0.18
var _trail_positions: Array[Vector2] = []
var _trail_speeds: Array[float] = []
var _trail_gradient: Gradient = Gradient.new()
func _ready() -> void:
	_sprite.material = _sprite.material.duplicate()
	_base_sprite_scale_x = _sprite.scale.x
	_apply_stone_color()
	SettingsManager.stone_color_changed.connect(_apply_stone_color)
	area_entered.connect(_on_area_entered)
	trail_color_gradient = Gradient.new()
	var _ramp_colors: Array[Color] = [
		Color(0.484, 0.513, 0.62, 0.784),
		Color(0.082, 0.417, 0.462, 0.784),
		Color(0.559, 0.186, 0.6, 0.784),
		Color(0.716, 0.257, 0.199, 0.784),
		Color(0.86, 0.631, 0.138, 0.784),
		Color(1.0, 1.0, 1.0, 0.784),
	]
	var _ramp_n: int = mini(trail_speed_stops_ms.size(), _ramp_colors.size())
	trail_color_gradient.set_color(0, _ramp_colors[0])
	trail_color_gradient.set_offset(0, 0.0)
	trail_color_gradient.set_color(1, _ramp_colors[1])
	trail_color_gradient.set_offset(1, 1.0 / float(maxi(_ramp_n - 1, 1)))
	for _i: int in range(2, _ramp_n):
		trail_color_gradient.add_point(float(_i) / float(maxi(_ramp_n - 1, 1)), _ramp_colors[_i])
	_trail_gradient.remove_point(1)
	_trail_gradient.set_color(0, Color.TRANSPARENT)
	_trail_gradient.set_offset(0, 0.0)
	_trail.gradient = _trail_gradient
	_glow_trail.gradient = _trail_gradient
	_glow_trail.modulate = Color(1.0, 1.0, 1.0, trail_glow_alpha)
	var curve: Curve = Curve.new()
	var tail_ratio: float = trail_width_tail / trail_width_head if trail_width_head > 0.0 else 0.0
	curve.add_point(Vector2(0.0, 1.0))
	curve.add_point(Vector2(1.0, tail_ratio))
	_trail.width_curve = curve
	_trail.width = trail_width_head
	_glow_trail.width_curve = curve
	_glow_trail.width = trail_width_head * trail_glow_width_multiplier
	_trail.visible = false
	_glow_trail.visible = false
func _apply_stone_color() -> void:
	var gradient: Gradient = (_sprite.texture as GradientTexture2D).gradient
	var color: Color = SettingsManager.stone_color
	gradient.set_color(0, color)
	gradient.set_color(1, Color(color, 0.0))
func set_outline(color: Color) -> void:
	var mat: ShaderMaterial = _sprite.material as ShaderMaterial
	mat.set_shader_parameter("outline_color", color)
	mat.set_shader_parameter("show_outline", true)
func clear_outline() -> void:
	(_sprite.material as ShaderMaterial).set_shader_parameter("show_outline", false)
func launch(start_pos: Vector2) -> void:
	position = start_pos
	_physics_position = start_pos
	_prev_physics_position = start_pos
	_velocity = Vector2(
		launch_speed * cos(deg_to_rad(launch_angle_deg)),
		-launch_speed * sin(deg_to_rad(launch_angle_deg))
	)
	_is_active = true
	_start_x = position.x
	_obstacle_immunity_timer = 0.0
	_spin_angle = 0.0
	surf_pending = false
	_is_surfing = false
	_grapple_active = false
	_vine_line.visible = false
	is_saw_active = true
	is_bird_grabbed = false
	carrier_bird = null
	_bird_grab_timer = 0.0
	_trail_positions.clear()
	_trail_speeds.clear()
	while _trail_gradient.get_point_count() > 1:
		_trail_gradient.remove_point(_trail_gradient.get_point_count() - 1)
	_trail_gradient.set_color(0, Color.TRANSPARENT)
	_trail_gradient.set_offset(0, 0.0)
	_trail.clear_points()
	_trail.visible = trail_enabled
	_glow_trail.clear_points()
	_glow_trail.visible = false
func apply_impulse(speed_bonus: float) -> void:
	var angle: float = deg_to_rad(impulse_angle_deg)
	var new_speed: float = _velocity.length() + speed_bonus
	_velocity.x = new_speed * cos(angle)
	_velocity.y = new_speed * sin(angle)
	_post_impulse_bounce = true
func release_surf(boost_direction: Vector2 = Vector2.ZERO, extra_speed_px: float = 0.0) -> void:
	if not _is_surfing:
		return
	_is_surfing = false
	var current_speed: float = absf(_velocity.x)
	var new_speed: float = current_speed + surf_boost_speed + extra_speed_px
	if boost_direction == Vector2.ZERO:
		_velocity.x = new_speed * cos(deg_to_rad(20.0))
		_velocity.y = -new_speed * sin(deg_to_rad(20.0))
	else:
		var angle: float = atan2(-boost_direction.y, boost_direction.x)
		angle = clampf(angle, 0.0, deg_to_rad(WATER_JET_MAX_ANGLE_DEG))
		_velocity = Vector2(cos(angle), -sin(angle)) * new_speed
	var emit_speed: float = current_speed
	if _post_impulse_bounce:
		emit_speed *= POST_IMPULSE_FORCE_MULTIPLIER
		_post_impulse_bounce = false
	bounced.emit(_physics_position, emit_speed)
func start_grapple(anchor: Vector2) -> void:
	_grapple_active = true
	_grapple_anchor = anchor
	_grapple_length = (_physics_position - anchor).length()
	_grapple_release_angle_rad = deg_to_rad(grapple_angle_deg)
	_vine_line.visible = true
func stop_grapple() -> void:
	_grapple_active = false
	_vine_line.visible = false
func is_grappling() -> bool:
	return _grapple_active
func is_surfing() -> bool:
	return _is_surfing
func bird_grab_start(bird: Bird, target: Vector2) -> void:
	is_bird_grabbed = true
	carrier_bird = bird
	bird_target_pos = target
	_bird_grab_start_pos = _physics_position
	_bird_grab_timer = 0.0
	surf_pending = false
	_is_surfing = false
	stop_grapple()
	_trail_positions.clear()
	_trail_speeds.clear()
	_trail.clear_points()
	_glow_trail.clear_points()
func bird_release(release_vel: Vector2) -> void:
	is_bird_grabbed = false
	carrier_bird = null
	_velocity = release_vel
	_physics_position = position
	_prev_physics_position = position
func force_surf_fail() -> void:
	if not _is_surfing:
		return
	_is_surfing = false
func get_velocity() -> Vector2:
	return _velocity
func get_energy_speed_ms() -> float:
	var v_ms: float = _velocity.length() / GameManager.PIXELS_PER_METER
	var h_m: float = maxf(0.0, water_y - position.y) / GameManager.PIXELS_PER_METER
	var g_ms2: float = stone_gravity / GameManager.PIXELS_PER_METER
	return sqrt(v_ms * v_ms + 2.0 * g_ms2 * h_m)
func restore_physics_position() -> void:
	position = _physics_position
func get_distance_m() -> float:
	return maxf(0.0, _physics_position.x - _start_x) / GameManager.PIXELS_PER_METER
func get_spin() -> float:
	return spin
func _physics_process(delta: float) -> void:
	position = _physics_position
	_prev_physics_position = _physics_position
	_slipstream_effect.target_max_dist = slipstream_max_dist_px
	_slipstream_effect.spread_ratio = slipstream_spread_ratio
	if not _is_active:
		return
	if is_bird_grabbed:
		_bird_grab_timer = minf(_bird_grab_timer + delta, BIRD_CATCH_SNAP_DURATION)
		var t: float = smoothstep(0.0, 1.0, _bird_grab_timer / BIRD_CATCH_SNAP_DURATION)
		position = _bird_grab_start_pos.lerp(bird_target_pos, t)
		_physics_position = position
		return
	if _obstacle_immunity_timer > 0.0:
		_obstacle_immunity_timer -= delta
	_apply_air_drag(delta)
	if _grapple_active:
		_integrate_grapple(delta)
	elif _is_surfing:
		_integrate_surf(delta)
	else:
		_integrate_flight(delta)
	if not _is_active:
		_physics_position = position
		return
	_spin_angle += minf(_velocity.x * SPIN_RATE, SPIN_MAX_ANGULAR_VEL) * delta
	rotation = _velocity.angle() / ANGLE_FACTOR
	_sprite.rotation = sin(_spin_angle) * SPIN_MAX_ROTATION_OFFSET
	if trail_enabled:
		_update_trail(_velocity.length())
	_physics_position = position
func _process(_delta: float) -> void:
	position = _prev_physics_position.lerp(_physics_position, Engine.get_physics_interpolation_fraction())
	_sprite.scale.x = _base_sprite_scale_x * lerpf(SPIN_MIN_SCALE_RATIO, 1.0, absf(cos(_spin_angle)))
	_slipstream_effect.position = position
	_slipstream_effect.stone_world_y = position.y
	if trail_enabled and _trail_positions.size() > 0:
		var n: int = _trail_positions.size()
		var pts: PackedVector2Array = PackedVector2Array()
		pts.resize(n)
		pts[0] = Vector2.ZERO
		for i: int in range(1, n):
			pts[i] = (_trail_positions[i] - position).rotated(-rotation)
		_trail.points = pts
		_glow_trail.points = pts
	if _grapple_active:
		_vine_line.points = PackedVector2Array([
			Vector2.ZERO,
			(_grapple_anchor - position).rotated(-rotation)
		])
func _apply_air_drag(delta: float) -> void:
	var speed: float = _velocity.length()
	if speed > 0.0:
		_velocity -= _velocity.normalized() * (air_drag_coeff * speed * speed * delta)
func _integrate_surf(delta: float) -> void:
	_velocity.y = 0.0
	_velocity.x += cohesion_accel_x * delta
	_velocity.x = maxf(_velocity.x, cohesion_velocity_floor_x)
	if _velocity.length() > max_speed:
		_velocity = _velocity.normalized() * max_speed
	position += _velocity * delta
	position.y = water_y
	if absf(_velocity.x) < min_bounce_speed:
		_force_sink()
func _integrate_grapple(delta: float) -> void:
	_velocity.y += stone_gravity * delta
	_velocity.x += cohesion_accel_x * delta
	_velocity.x = maxf(_velocity.x, cohesion_velocity_floor_x)
	if _velocity.length() > max_speed:
		_velocity = _velocity.normalized() * max_speed
	_velocity.y = maxf(_velocity.y, -MAX_UPWARD_SPEED_PX_S)
	position += _velocity * delta
	var to_stone: Vector2 = position - _grapple_anchor
	var dist: float = to_stone.length()
	if dist > 0.0:
		position = _grapple_anchor + to_stone.normalized() * _grapple_length
		var radial: Vector2 = to_stone.normalized()
		_velocity -= radial * _velocity.dot(radial)
	if position.y >= water_y:
		stop_grapple()
		position.y = water_y
		_bounce_or_sink()
		return
	to_stone = position - _grapple_anchor
	var angle: float = atan2(to_stone.x, to_stone.y)
	if angle >= _grapple_release_angle_rad:
		stop_grapple()
func _integrate_flight(delta: float) -> void:
	_velocity.y += stone_gravity * delta
	_velocity.x += cohesion_accel_x * delta
	_velocity.x = maxf(_velocity.x, cohesion_velocity_floor_x)
	if _velocity.length() > max_speed:
		_velocity = _velocity.normalized() * max_speed
	_velocity.y = maxf(_velocity.y, -MAX_UPWARD_SPEED_PX_S)
	position += _velocity * delta
	if position.y >= water_y:
		position.y = water_y
		_bounce_or_sink()
func _update_trail(speed: float) -> void:
	_trail_positions.push_front(position)
	_trail_speeds.push_front(speed / GameManager.PIXELS_PER_METER)
	if _trail_positions.size() > trail_max_points:
		_trail_positions.pop_back()
		_trail_speeds.pop_back()
	var n: int = _trail_positions.size()
	if _trail_gradient.get_point_count() != n:
		while _trail_gradient.get_point_count() > 1:
			_trail_gradient.remove_point(_trail_gradient.get_point_count() - 1)
		_trail_gradient.set_offset(0, 0.0)
		_trail_gradient.set_color(0, Color.TRANSPARENT)
		for i: int in range(1, n):
			_trail_gradient.add_point(float(i) / float(maxi(n - 1, 1)), Color.TRANSPARENT)
	for i: int in range(n):
		var col: Color = trail_color_gradient.sample(_speed_to_gradient_t(_trail_speeds[i]))
		col.a *= 1.0 - float(i) / float(maxi(n - 1, 1))
		_trail_gradient.set_color(i, col)
	var w: float = trail_width_head * lerpf(1.0, trail_width_fast_multiplier, _speed_to_gradient_t(_trail_speeds[0]))
	_trail.width = w
	_glow_trail.width = w * trail_glow_width_multiplier
	var points: PackedVector2Array = PackedVector2Array()
	points.resize(n)
	for i: int in range(n):
		points[i] = (_trail_positions[i] - position).rotated(-rotation)
	_trail.points = points
	_glow_trail.points = points
func _speed_to_gradient_t(speed_ms: float) -> float:
	var n: int = trail_speed_stops_ms.size()
	if n < 2:
		return 0.0
	if speed_ms <= trail_speed_stops_ms[0]:
		return 0.0
	if speed_ms >= trail_speed_stops_ms[n - 1]:
		return 1.0
	var half_w: float = trail_speed_blend_window_ms * 0.5
	for i: int in range(1, n):
		var threshold: float = trail_speed_stops_ms[i]
		if speed_ms <= threshold + half_w:
			if speed_ms >= threshold - half_w:
				var t_before: float = float(i - 1) / float(n - 1)
				var t_after: float = float(i) / float(n - 1)
				return lerpf(t_before, t_after, smoothstep(threshold - half_w, threshold + half_w, speed_ms))
			else:
				return float(i - 1) / float(n - 1)
	return 1.0
func _on_area_entered(area: Area2D) -> void:
	if not _is_active:
		return
	if is_bird_grabbed:
		return
	if area.is_in_group("collectible"):
		_apply_speed_boost(area)
		return
	if area.is_in_group("vine"):
		if is_saw_active:
			(area as Vine).cut(global_position.y - area.global_position.y)
			return
		if _obstacle_immunity_timer > 0.0:
			return
		_obstacle_immunity_timer = OBSTACLE_IMMUNITY_DURATION
		_velocity.x *= vine_speed_multiplier
		return
	if not area.is_in_group("obstacle"):
		return
	if _obstacle_immunity_timer > 0.0:
		return
	_obstacle_immunity_timer = OBSTACLE_IMMUNITY_DURATION
	hit_obstacle.emit(position)
	if obstacle_speed_multiplier <= 0.0:
		_force_sink()
		return
	var speed_out: float = _velocity.length() * obstacle_speed_multiplier
	var angle_out: float = atan2(absf(_velocity.y), _velocity.x)
	_velocity.x = speed_out * cos(angle_out)
	_velocity.y = -speed_out * sin(angle_out)
func _apply_speed_boost(_area: Area2D) -> void:
	var new_speed: float = _velocity.length() + collectible_speed_boost
	_velocity.x = new_speed * cos(deg_to_rad(20.0))
	_velocity.y = -new_speed * sin(deg_to_rad(20.0))
	SoundManager.play_collectible()
	var boost: BoostEffect = BOOST_EFFECT_SCENE.instantiate() as BoostEffect
	add_child(boost)
	boost.launch(_velocity.angle())
func force_sink() -> void:
	_force_sink()
func _force_sink() -> void:
	stop_grapple()
	_is_active = false
	_trail_positions.clear()
	_trail_speeds.clear()
	_trail.clear_points()
	_trail.visible = false
	_glow_trail.clear_points()
	_glow_trail.visible = false
	sank.emit(get_distance_m())
func _bounce_or_sink() -> void:
	if surf_pending:
		surf_pending = false
		_is_surfing = true
		_velocity.y = 0.0
		position.y = water_y
		surf_started.emit()
		return
	var speed_in: float = _velocity.length()
	if speed_in < min_bounce_speed:
		_force_sink()
		return
	var angle_reflected: float = atan2(absf(_velocity.y), _velocity.x)
	var angle_optimal: float = deg_to_rad(bounce_angle_optimal_deg)
	var impact_angle_deg: float = rad_to_deg(angle_reflected)
	if impact_angle_deg < bounce_sink_angle_low_deg or impact_angle_deg > bounce_sink_angle_high_deg:
		sank_from_bad_angle = true
		_force_sink()
		return
	var angle_penalty: float = _get_impact_angle_penalty(impact_angle_deg)
	var angle_out: float = lerpf(angle_reflected, angle_optimal, bounce_stabilization)
	angle_out = clampf(angle_out, deg_to_rad(5.0), deg_to_rad(75.0))
	var damping: float = bounce_speed_damping
	if bounce_damping_variance > 0.0:
		damping = clampf(damping_rng.randfn(bounce_speed_damping, bounce_damping_variance), 0.0, 1.0)
	var speed_out: float = maxf(0.0, speed_in * damping * (1.0 - angle_penalty) - bounce_flat_speed_loss)
	_velocity.x = speed_out * cos(angle_out)
	_velocity.y = -speed_out * sin(angle_out)
	var emit_speed: float = speed_in
	if _post_impulse_bounce:
		emit_speed *= POST_IMPULSE_FORCE_MULTIPLIER
		_post_impulse_bounce = false
	bounced.emit(position, emit_speed)
func _get_impact_angle_penalty(impact_angle_deg: float) -> float:
	if impact_angle_deg < bounce_window_low_deg:
		return bounce_angle_penalty_low * inverse_lerp(bounce_window_low_deg, bounce_sink_angle_low_deg, impact_angle_deg)
	if impact_angle_deg > bounce_window_high_deg:
		return bounce_angle_penalty_high * inverse_lerp(bounce_window_high_deg, bounce_sink_angle_high_deg, impact_angle_deg)
	return 0.0
