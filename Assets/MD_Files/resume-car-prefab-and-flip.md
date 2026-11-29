---
name: resume-car-prefab-and-flip
description: "REMIND at the start of the next session, even if the user opens with another topic - apply the car's changed settings to the prefab; work on why the car still can't flip"
metadata:
  node_type: memory
  type: project
  originSessionId: 5ab888ac-81a1-48db-8bb5-d2a32b148546
  modified: 2026-11-22T18:45:38.239Z
---

**At the start of the next session, remind the user of both car points, even if they start talking about something else. They asked for this explicitly on 2026-11-22.**

1. **Car prefab not updated yet.** The user changed car settings on a scene instance and deliberately has NOT applied them to the prefab yet. They want to make sure there are no side effects first. The Hummer prefab is a variant of Player Basic (see [[car-controller-design]]). Reminder: save the settings and apply/refresh them into the car prefab later. They didn't say which scene or which values, so ask, and don't apply anything without approval ([[ask-before-acting]]).
2. **Car still can't flip.** With the new `limitTilt` off, the car feels better, but the user still feels it can't actually roll over. Work on this together. These are my guesses, none verified yet:
   - `ApplyRotation` calls `myRigidBody.MoveRotation` every FixedUpdate. On a dynamic body that may override physics roll and pitch from collisions each step.
   - `centerOfMass` may be set low.
   - The extra 10 m/s² gravity when not grounded.
   - Collider shape.

   Check these in Play mode before proposing a fix. Related: with the limit off there's no self-right; I offered an auto self-right and the user hasn't decided.
(Ball power note moved to [[ball-course]]: ballSpeed was set to 1 on 2026-11-22, then 0.8 on 2026-11-29. On 2026-11-29 the user asked me to bring these car reminders up right after the ball work that day.)
