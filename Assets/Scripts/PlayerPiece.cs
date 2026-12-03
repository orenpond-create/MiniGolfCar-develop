using Cinemachine;
using UnityEngine;

// The player's single game piece, which changes form during a turn: Ball <-> Car.
// Put it on a parent object with the ball and the car as children (only one is active at a time).
//
// BallAndCar (the game):
//   - Every turn starts as the ball (aim + shoot as usual). Shooting while moving is turned off here.
//   - Left click while the ball is still moving -> it turns into the car at the ball's spot, facing the
//     ball's direction of travel and keeping its velocity. The car's own settings then speed it up or
//     slow it down toward its top speed. That click is ignored by the car until the mouse is released.
//   - Car slower than carStopSpeed for carStopTime (braking, or stuck against a wall) -> the turn ends and
//     the car turns back into the ball, at rest, ready for the next shot.
// BallOnly / CarOnly (testing): only that form, no switching. The car always drives.
//   CarOnly starts the car where the ball sits, facing this object's forward (blue arrow).
// No fuel yet.
public class PlayerPiece : MonoBehaviour
{
    public enum PlayMode { BallAndCar, BallOnly, CarOnly }

    #region Fields
    [SerializeField] PlayMode playMode = PlayMode.BallAndCar;
    [SerializeField] Ball ball;
    [SerializeField] CarMovement car;
    [Tooltip("The camera that follows the piece; its Follow target is switched to the active form.")]
    [SerializeField] CinemachineVirtualCamera followCamera;
    [Header("Car -> Ball (end of turn)")]
    [Tooltip("Below this speed (m/s) the car counts as stopped.")]
    [SerializeField] float carStopSpeed = 0.02f;
    [Tooltip("The car must stay stopped this long (s) to end the turn and turn back into the ball.")]
    [SerializeField] float carStopTime = 1f;
    [Header("Placement")]
    [Tooltip("Layers the forms are placed on (the course). The player's own layer is never hit.")]
    [SerializeField] LayerMask groundMask = ~0;
    [Tooltip("Gap (m) left under the car / ball when one is swapped for the other, so it doesn't start inside the floor.")]
    [SerializeField] float placementGap = 0.001f;

    Player.PlayerType form = Player.PlayerType.Ball;
    float carStopTimer;
    Camera mainCamera;
    #endregion

    #region Properties
    public PlayMode Mode { get { return playMode; } }
    public Player.PlayerType CurrentForm { get { return form; } }
    #endregion

    #region Methods
    void Start()
    {
        mainCamera = Camera.main;
        if (ball == null || car == null)
        {
            Debug.LogError("PlayerPiece needs both a Ball and a Car (CarMovement) assigned.");
            enabled = false;
            return;
        }

        if (playMode == PlayMode.CarOnly)
        {
            // Start as the car where the ball sits, facing this object's forward (its blue arrow)
            Vector3 n;
            Vector3 contact = FindGround(ball.Center, ball.Radius * 2f, out n);
            Vector3 heading = Vector3.ProjectOnPlane(transform.forward, n);
            ball.gameObject.SetActive(false);
            ShowCar(contact, n, heading, Vector3.zero);
        }
        else
        {
            if (playMode == PlayMode.BallAndCar)
                ball.AllowShotWhileMoving = false;   // a click on the moving ball transforms it instead
            car.gameObject.SetActive(false);
            ball.gameObject.SetActive(true);
            form = Player.PlayerType.Ball;
            SetFollow(ball.transform);
        }
    }

    void Update()
    {
        if (playMode != PlayMode.BallAndCar)
            return;

        if (form == Player.PlayerType.Ball)
        {
            if (Input.GetMouseButtonDown(0) && !ball.IsAtRest && !ball.IsAiming)
                BallToCar();
        }
        else
        {
            if (car.myRigidBody.velocity.magnitude < carStopSpeed)
                carStopTimer += Time.deltaTime;
            else
                carStopTimer = 0f;

            if (carStopTimer >= carStopTime)
                CarToBall();
        }
    }

    void BallToCar()
    {
        Vector3 n;
        Vector3 contact = FindGround(ball.Center, ball.Radius * 2f, out n);
        Vector3 velocity = ball.Body.velocity;
        Vector3 heading = Vector3.ProjectOnPlane(velocity, n);
        if (heading.sqrMagnitude < 1e-6f && mainCamera != null)
            heading = Vector3.ProjectOnPlane(mainCamera.transform.forward, n);

        ball.gameObject.SetActive(false);
        ShowCar(contact, n, heading, velocity);
        car.BlockInputUntilRelease();   // the click that made the car must not also steer it
    }

    void CarToBall()
    {
        // Put the ball on the ground under the car's centre, at rest
        Vector3 carCentre = car.transform.position + car.transform.up * 0.02f;
        Vector3 n;
        Vector3 contact = FindGround(carCentre, 0.1f, out n);
        float radius = ball.Radius;

        car.gameObject.SetActive(false);
        ball.transform.position = contact + n * (radius + placementGap);
        ball.gameObject.SetActive(true);
        ball.Body.velocity = Vector3.zero;
        ball.Body.angularVelocity = Vector3.zero;
        form = Player.PlayerType.Ball;
        SetFollow(ball.transform);
    }

    void ShowCar(Vector3 contact, Vector3 normal, Vector3 heading, Vector3 velocity)
    {
        if (heading.sqrMagnitude < 1e-6f)
            heading = Vector3.ProjectOnPlane(Vector3.forward, normal);
        Quaternion rotation = Quaternion.LookRotation(heading.normalized, normal);
        Vector3 position = contact + normal * placementGap;

        car.transform.SetPositionAndRotation(position, rotation);
        car.gameObject.SetActive(true);              // runs the car's Awake the first time, which finds its Rigidbody
        Rigidbody rb = car.myRigidBody;
        rb.position = position;
        rb.rotation = rotation;
        rb.velocity = velocity;
        rb.angularVelocity = Vector3.zero;
        car.ResetState();

        form = Player.PlayerType.Car;
        carStopTimer = 0f;
        SetFollow(car.transform);
    }

    // Ground point and normal straight below 'from' (within maxDistance); falls back to a point below with world up.
    Vector3 FindGround(Vector3 from, float maxDistance, out Vector3 normal)
    {
        int mask = groundMask & ~LayerMask.GetMask(new string[] { "Player" });
        RaycastHit hit;
        if (Physics.Raycast(from, Vector3.down, out hit, maxDistance, mask, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.5f)
        {
            normal = hit.normal;
            return hit.point;
        }
        normal = Vector3.up;
        return from + Vector3.down * (ball != null ? ball.Radius : 0f);
    }

    void SetFollow(Transform target)
    {
        if (followCamera != null)
            followCamera.Follow = target;
    }
    #endregion
}
