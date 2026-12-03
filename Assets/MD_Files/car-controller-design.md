---
name: car-controller-design
description: "How the current car controller (Assets/Scripts/CarMovement.cs) works, what was measured, and open ideas"
metadata:
  node_type: memory
  type: project
  originSessionId: 5ab888ac-81a1-48db-8bb5-d2a32b148546
  modified: 2026-11-22T18:28:53.833Z
---

The active car controller is `Assets/Scripts/CarMovement.cs` + `CarMovementSpeed.cs` (adapted from the user's old "Hummer" project; joystick input replaced). State as of 2026-11-04.

**Controls:** always drives forward; LMB = steer left, RMB = steer right, both = brake (`StopRigidBody`, uses `movementSpeed.stopingPower`).

**Speed profiles (`CarMovementSpeed`):** one band per profile: `maxSpeed` (compared to velocity.sqrMagnitude, so it is a SQUARED speed: 54 ≈ 7.3 m/s, 400 = 20 m/s), `acceleration`, `rotateSpeed` (deg/s), `stopingPower`, `overspeedBraking`, `driftTime`.
- `movementSpeed` = normal profile. `SetSpeedOverride(profile, duration)` / `ClearSpeedOverride()` swap in another profile for turbo pads, mud, ice etc. (duration <= 0 = until cleared). No trigger objects built yet.
- `recoverySpeed` = profile blended in after getting unstuck (`recoveryBlend` 0→1 over `recoveryTime`).

**Systems in FixedUpdate:** `TickRecovery` → `CheckOnGround` (9 down-rays, length `checkGroundSensitivity`, layer `groundMask`) → `TickAirborne` (`isAirborne` only after `airborneGraceTime`) → if !isAirborne: `UpdateStuckState`, `MoveRigidBodyFwd`, `ApplyDrift` → extra 10 m/s² gravity when raw `!onGround` → `ApplyRotation` (steer via MoveRotation, scaled by `airSteerMultiplier` in air; `ClampSafeAngles` limits tilt to `maxTiltAngle`; the `limitTilt` bool, default on and added 2026-11-22 at the user's request, turns the anti-flip clamp off. When it's off there's no way to recover from rolling over, since the ground rays point up and steering spins around the car's own up axis).
- Stuck: forward speed < `stuckSpeedThreshold` for `stuckDetectTime` → no thrust until the player steers `unstuckHeadingDelta` degrees. Latches forever with no input (and teleporting doesn't clear it).
- Drift: sideways velocity decays by exp(-dt/driftTime); grounded only.
- Air: `allowAirAcceleration` (off by default); speed cap uses horizontal speed only.

**Measured on the 20° test ramp (2026-10-28, Hummer (2) CircleColliders, TestScene4):** front and rear wheels each lose 2–3 m/s hitting the ramp foot; the rear hit pitches the car to ~28°; the 0.2 m ground rays then miss while wheels still touch, cutting thrust and adding extra gravity, so it slows 6.5 → 2.8 m/s ("stops then continues"); the jump landing killed all forward speed. Root factors: sphere colliders on the Rigidbody don't roll, they slide (default friction 0.6 = a brake), short ground rays, doubled gravity.
- Applied: `WheelSlide` physic material (friction 0.1, Minimum) on the 4 wheel spheres; `checkGroundSensitivity` 0.45; driving gated by `isAirborne` instead of raw `onGround`. Only on `Hummer (2) CircleColliders` in TestScene4, not on the prefab. Not re-measured yet.

**Open ideas (not approved/done):** extra gravity only when truly airborne or lower; stuck-state timeout; step assist (forward rays + lift); low friction may let the car slide back on slopes while braking; car is scaled 0.5 in the test scene.

**MiniCar (2026-12-03): `Assets/Prefabs/FromHammer/Car/MiniCar.prefab`, a variant of Hummer.**
- Size: scale 0.007427, 1.2 × ball diameter, about 5.1 cm; k = 0.01485 versus the TestScene4 car. Player layer, SmallObjectPhysics (contactOffset 0.0005), Continuous Dynamic, Interpolate, MiniCarXRay.mat (bias 0.01).
- Scaled values: maxSpeed 0.0883 (0.297 m/s), CoM y -0.0104, ground rays 0.00668, stuck 0.0074, extraAirGravity 0.149 (new field, default 10), stopingPower 0.074. Acceleration 529,558 (2.65 m/s²) = scaled net + measured friction.
- New CarMovement API: `ResetState()`, `BlockInputUntilRelease()`, `extraAirGravity`.

**Physics facts measured 2026-12-03:**
1. `Rigidbody.centerOfMass` is in world metres, NOT scaled by the transform. So the TestScene4 car (scale 0.5, about 1 m tall) has its CoM 0.7 m below its wheels, which works like a keel. That's the likely reason it "can't flip".
2. WheelSlide (0.1, Minimum) on the Green floor (0.4, Average) behaved like friction ≈ 0.24 (the average), not 0.1. Coasting decel is about 2.35 m/s²; cause not confirmed.
3. Gravity and friction don't scale with size. At scaled speed the mini car can't climb a 4.5 mm pipe (needs √(2gh) ≈ 0.3 m/s) or any slope ≥ 10° (1.7 m/s² vs 0.3 net drive). Froude scaling (v ∝ √size) fixes climbing, but the turn rate would need about 8× for the same turning radius in car lengths.

Related: [[test-course]], [[unity-mcp-notes]], [[hummer-jump-issue]], [[minicargolf-game-design]].
