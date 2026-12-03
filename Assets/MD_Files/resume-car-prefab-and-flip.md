---
name: resume-car-prefab-and-flip
description: "REMIND at the start of the next session, even if the user opens with another topic - work on why the car still can't flip (prefab part done 2026-12-03)"
metadata:
  node_type: memory
  type: project
  originSessionId: 5ab888ac-81a1-48db-8bb5-d2a32b148546
  modified: 2026-11-22T18:45:38.239Z
---

**At the start of the next session, remind the user of the open car point (flip), even if they start talking about something else. They asked for this explicitly on 2026-11-22.**

1. **Car prefab: DONE 2026-12-03.** I applied the tuned car from TestScene4 (`Hummer (2) CircleColliders (1)`) to `Assets/Prefabs/FromHammer/Car/Hummer.prefab`: 4 WheelSlide sphere wheels instead of box wheels, GettingHitColliders removed, MoreDrivingColliders added (inactive), Rigidbody without the FreezeRotationY lock, limitTilt off, checkGroundSensitivity 0.45. Not applied: scale 0.5, name, position, active state. A trap I hit: stale overrides for renamed fields (`accelerationNormalSpeed` → `acceleration` via FormerlySerializedAs) took over once the live override was applied, so the instance's acceleration jumped 4.5M → 8.5M. I removed the stale overrides and saved TestScene4. Side effects not fixed yet; the user was told: in TestScene4 the inactive leftovers `Hummer (2) CircleColliders` now has 8 spheres and `Hummer (1)` has spheres plus boxes; in TestScene3_Hammer/Terrian the active `Hummer (1)` now has sphere wheels plus its own box colliders.
2. **Car still can't flip.** With the new `limitTilt` off, the car feels better, but the user still feels it can't actually roll over. Work on this together. These are my guesses, none verified yet:
   - `ApplyRotation` calls `myRigidBody.MoveRotation` every FixedUpdate. On a dynamic body that may override physics roll and pitch from collisions each step.
   - `centerOfMass` may be set low.
   - The extra 10 m/s² gravity when not grounded.
   - Collider shape.

   **Update 2026-12-03:** verified that `centerOfMass` is in world metres (not scaled). The TestScene4 car's CoM (0,-0.7,0) sits 0.7 m below its wheels at scale 0.5, so this is almost certainly the cause. Fix to propose: a CoM inside the body (e.g. y ≈ 0.2–0.4 at scale 0.5), then re-test. Still to check in Play mode. Related: with the limit off there's no self-right; I offered an auto self-right and the user hasn't decided.
(Ball power note moved to [[ball-course]]: ballSpeed was set to 1 on 2026-11-22, then 0.8 on 2026-11-29. On 2026-11-29 the user asked me to bring these car reminders up right after the ball work that day.)
