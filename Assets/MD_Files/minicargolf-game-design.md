---
name: minicargolf-game-design
description: "Intended game loop for 3D_LearnZone_MiniCarGolf (ball<->vehicle transform, turns, fuel)"
metadata: 
  node_type: memory
  type: project
  originSessionId: 6d94369d-23b1-45fd-a29f-a45c89d0b1e4
---

3D_LearnZone_MiniCarGolf is a learning prototype: a mini-golf / vehicle hybrid where one Player changes form during a turn (the `PlayerType { Ball, Car }` enum = current form, not separate entities). Intended loop as explained by the user (2026-06-28), NOT yet implemented:

- Every turn the player starts as a **Ball**; aim + slingshot-flick it (existing Ball.cs mechanic). Collect **fuel** along the way (pickup mechanic not built yet).
- **Transform trigger:** while the ball is moving, **any left-mouse-button click** (anywhere, including on the ball itself) turns it into a **Car** facing the ball's movement direction, carrying momentum. May support more vehicle types later.
- **Car control:** drive as in Car.cs (LMB/RMB steer), burning fuel.
- **Brake / end turn:** both mouse buttons = brake; holding both for X seconds ends the turn.
- **Turn can end in either form:** as a ball (rolls to a stop, or reaches destination) or as a car (fuel out, hold-both-buttons, or reaches destination).
- **Form persists between turns** — if you end as a vehicle you stay a vehicle until the next turn; the revert to ball happens at the start of the next turn.

**Ball+car integration BUILT 2026-12-03 (not committed yet; the user hasn't play-tested it):**
- Scene TestScene6_BallCourseAndCar: GameZone/Player holds `PlayerPiece` + PlayerBall + MiniCar; mode is saved as BallAndCar.
- Course built by `Assets/Scripts/Editor/BallCarCourseBuilder.cs` (menu Tools/MiniCarGolf/Build Ball + Car Course Scene). The old BallCourse object is switched off, not deleted.
- `PlayerPiece.cs`: CarOnly starts facing the Player object's forward. carStopSpeed 0.02, carStopTime 1.
- Tested with simulated clicks: ball → car (keeps position, heading and velocity; camera follows) → wall → 1 s → ball, at rest. The car can fall into the cup ("Car holed"). All 3 modes checked.
- **Main open issue:** at the agreed scaled speed (0.297 m/s), the car can't climb even the first pipe, even arriving at ball speed 1.5 m/s. Froude scaling (top speed 2.44 m/s, acceleration param 4.5M) crosses pipes and the 20° ramp. That's for the user to decide; see [[car-controller-design]].

Agreed design (2026-12-02/03):
- Planned code: a `PlayerPiece` parent with ball and car children and a mode setting `BallAndCar / BallOnly / CarOnly` for testing.
- Transform: a click while the ball can't be aimed turns it into the car at the ball's spot, facing its travel direction, with the ball's velocity. The car ignores input until the mouse is released once, and its stuck state is reset.
- Car stopped for `carStopTime` (1 s): the turn ends and the car becomes the ball. A car stopped against a wall counts too.
- No fuel yet.
- User's answers:
  - Car length = 1.2 × the ball's diameter.
  - Start from the old car speeds scaled down to its new size, then tune.
  - The car can also fall into the hole, so the cup must be bigger than the larger of car and ball.
  - CarOnly: the car always drives. BallOnly: the ball only.
  - The obstacle area is 2.5 m wide.
- Order: mini car → PlayerPiece switch → course builder (tee → ramp → right turn → wide area with ramp and pipes → left turn → hole). The user wants the order re-proposed after the prefab update.
- **Future idea (not now):** as the ball, show an influence circle around the ball (radius = max drag length) when the mouse is near; the aim/launch only starts if you press inside it.

Open/unaddressed: camera control for both forms, and "tightening" the car feel — user set these aside, not yet scoped. Honor [[ask-before-acting]] before implementing any of this.
