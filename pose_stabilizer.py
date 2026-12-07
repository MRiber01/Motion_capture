from dataclasses import dataclass
from math import exp, hypot, isfinite, tau


_ACQUIRE_VISIBILITY = 0.65
_KEEP_VISIBILITY = 0.50
_OCCLUSION_GRACE = 0.12
_MIN_CUTOFF = 0.9
_SPEED_GAIN = 12.0
_SPEED_FLOOR = 0.08
_VELOCITY_CUTOFF = 2.0


@dataclass
class _Joint:
    position: dict
    raw: tuple
    last_seen: float
    velocity: tuple = (0.0, 0.0)
    pending_jump: tuple | None = None


def _alpha(cutoff, dt):
    return 1.0 - exp(-tau * cutoff * dt)


def _lerp(start, target, weight):
    return start + (target - start) * weight


class PoseStabilizer:
    """Reduce small landmark fluctuations while following intentional motion."""

    def __init__(self):
        self._joints = {}

    def update(self, measurements, captured_at, aspect_ratio):
        self._joints = {
            name: joint for name, joint in self._joints.items()
            if captured_at - joint.last_seen <= _OCCLUSION_GRACE
        }

        for measurement in measurements:
            name = measurement["name"]
            x, y, z = (measurement[axis] for axis in "xyz")
            visibility = measurement["visibility"]
            if not all(map(isfinite, (x, y, z, visibility))):
                continue

            joint = self._joints.get(name)
            if joint is None:
                if visibility >= _ACQUIRE_VISIBILITY:
                    self._joints[name] = _Joint(measurement.copy(), (x, y), captured_at)
                continue

            if visibility <= _KEEP_VISIBILITY:
                joint.pending_jump = None
                continue

            dt = max(captured_at - joint.last_seen, 0.001)
            dx = (x - joint.raw[0]) * aspect_ratio
            dy = y - joint.raw[1]
            jump_limit = max(0.08, 3.5 * dt)

            # A large displacement needs a second nearby observation.
            if hypot(dx, dy) > jump_limit:
                pending = joint.pending_jump
                if pending is None or hypot((x - pending[0]) * aspect_ratio, y - pending[1]) > jump_limit:
                    joint.pending_jump = (x, y)
                    continue

            velocity_weight = _alpha(_VELOCITY_CUTOFF, dt)
            vx = _lerp(joint.velocity[0], dx / dt, velocity_weight)
            vy = _lerp(joint.velocity[1], dy / dt, velocity_weight)
            speed = max(0.0, hypot(vx, vy) - _SPEED_FLOOR)
            weight = _alpha(_MIN_CUTOFF + _SPEED_GAIN * speed, dt)

            joint.position = {
                **measurement,
                "x": _lerp(joint.position["x"], x, weight),
                "y": _lerp(joint.position["y"], y, weight),
                "z": _lerp(joint.position["z"], z, weight),
            }
            joint.raw = (x, y)
            joint.velocity = (vx, vy)
            joint.last_seen = captured_at
            joint.pending_jump = None

        return [joint.position for joint in self._joints.values()]
