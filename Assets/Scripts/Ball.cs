using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Ball : Player
{
    #region Fields
    bool selected = false;
    Rigidbody myRigidBody;
    Collider mySolidCollider;
    Vector3 startMousePos;          // where the mouse was pressed (only used to tell a click from a drag)
    Vector3 arrowAnchorScreenPos;   // the ball's centre on screen when aiming started; arrow and power are measured from here
    [SerializeField] float ballSpeed = 4;
    [Tooltip("How far (fraction of screen height) the mouse must move from the click point before releasing counts as a shot. Stops a plain click from firing a small shot.")]
    [SerializeField] float minDragToShoot = 0.02f;
    [Tooltip("Hit the ball along the slope it is resting on, instead of always horizontally.")]
    [SerializeField] bool alignShotToSlope = true;
    [Header("Shooting While Moving")]
    [Tooltip("On = the ball can be aimed and hit while it is still rolling. Off = only once it has stopped.")]
    [SerializeField] bool allowShotWhileMoving = true;
    [Tooltip("Below this speed (m/s) the ball counts as stopped (used when shooting while moving is off).")]
    [SerializeField] float stoppedSpeedThreshold = 0.05f;
    [Tooltip("The ball must stay below the stopped speed this long (s), so it can't be hit at the top of a bounce or when it pauses on a ramp before rolling back.")]
    [SerializeField] float stoppedTime = 0.2f;
    float stillTimer;
    Camera myMainCamera;
    #endregion

    #region Properties
    // Used by PlayerPiece (ball <-> car switching)
    public bool AllowShotWhileMoving { get { return allowShotWhileMoving; } set { allowShotWhileMoving = value; } }
    public bool IsAtRest { get { return stillTimer >= stoppedTime; } }   // slower than the stopped speed for the stopped time
    public bool IsAiming { get { return selected; } }
    public Vector3 Center { get { return GetBallCenter(); } }
    public float Radius { get { return GetBallRadius(); } }
    public Rigidbody Body { get { return myRigidBody; } }
    #endregion

    #region Methods
    void OnEnable()
    {
        stillTimer = 0f;
    }

    void OnDisable()
    {
        // Turned into the car (or disabled) in the middle of aiming: drop the aim and hide the arrow
        if (selected)
        {
            selected = false;
            DeActivateArrow();
        }
    }

    private void Awake()
    {
        myRigidBody = GetComponentInChildren<Rigidbody>();

        if (myRigidBody == null)
            Debug.LogError("Missing Rigidbody Component");

        // The real (non-trigger) collider gives the ball's centre and radius; the click-target trigger is bigger
        foreach (Collider col in GetComponentsInChildren<Collider>())
        {
            if (!col.isTrigger)
            {
                mySolidCollider = col;
                break;
            }
        }

        myMainCamera = Camera.main;
    }

    void Update()
    {
        if (myRigidBody.velocity.magnitude < stoppedSpeedThreshold)
            stillTimer += Time.deltaTime;
        else
            stillTimer = 0f;

        if (Input.GetMouseButtonDown(0))
        {
            if (!selected && CanShoot())
            {
                Player tempPlayer = getPlayer();
                if(tempPlayer != null)
                {
                    if((tempPlayer as Ball) == this)
                    {
                        selected = true;
                        ActivateArrow();
                    }
                }
            }
        }
        if(Input.GetMouseButtonUp(0))
        {
            if (selected)
            {
                DeActivateArrow();
                Move();
                selected = false;
            }
        }
    }

    // While shooting-while-moving is off, the arrow can't even be started until the ball has stopped
    bool CanShoot()
    {
        return allowShotWhileMoving || stillTimer >= stoppedTime;
    }

    Player getPlayer()
    {
        float maxDistance = 30;
        RaycastHit hit;
        startMousePos = new Vector3(Input.mousePosition.x, Input.mousePosition.y, 0);
        Ray ray = myMainCamera.ScreenPointToRay(startMousePos);
        if (Physics.Raycast(ray, out hit, maxDistance, LayerMask.GetMask(new string[] {"Player"})))
            return hit.collider.gameObject.GetComponent<Player>();
        else
            return null;
    }

    void ActivateArrow()
    {
        // Anchor the arrow at the ball's centre (not the click point), so the arrow lies exactly on the ball's path on screen
        Vector3 ballOnScreen = myMainCamera.WorldToScreenPoint(GetBallCenter());
        arrowAnchorScreenPos = new Vector3(ballOnScreen.x, ballOnScreen.y, 0);

        if (GameSettings.Instance.UIArrow != null)
        {
            GameSettings.Instance.UIArrow.gameObject.SetActive(true);
            GameSettings.Instance.UIArrow.SetArrowPosition(arrowAnchorScreenPos);
        }
    }

    void DeActivateArrow()
    {
        if (GameSettings.Instance != null && GameSettings.Instance.UIArrow != null)
        {
            GameSettings.Instance.UIArrow.gameObject.SetActive(false);
        }
    }

    void Move()
    {
        Vector3 shot = CalculateShot();
        if (shot != Vector3.zero)
            myRigidBody.AddForce(shot * ballSpeed, ForceMode.Impulse);
    }

    Vector3 CalculateShot()
    {
        Vector3 mousePos = new Vector3(Input.mousePosition.x, Input.mousePosition.y, 0);

        // A click without a real drag is not a shot
        if (ScreenDistance(startMousePos, mousePos) < minDragToShoot)
            return Vector3.zero;

        // Power: the same screen distance the UI arrow shows, clamped to its max length
        float magnitude = 1;
        if (GameSettings.Instance.UIArrow != null)
            magnitude = Mathf.Clamp(ScreenDistance(arrowAnchorScreenPos, mousePos), 0, GameSettings.Instance.UIArrow.MaxLineLength);

        // Direction: put the mouse on the surface the ball rests on (a plane through the ball's centre)
        // and shoot from that point through the ball (slingshot). A camera keeps straight lines straight,
        // so the ball's path on screen continues the arrow exactly, whatever the camera angle.
        Vector3 ballCenter = GetBallCenter();
        Vector3 surfaceNormal = GetSurfaceNormal(ballCenter);
        Plane shotPlane = new Plane(surfaceNormal, ballCenter);
        Ray ray = myMainCamera.ScreenPointToRay(mousePos);

        Vector3 direction;
        float enter;
        if (shotPlane.Raycast(ray, out enter))
            direction = ballCenter - ray.GetPoint(enter);
        else if (enter != 0)
            direction = ray.GetPoint(enter) - ballCenter; // mouse above the plane's horizon: the ray meets the plane behind the camera, which flips the direction
        else
            direction = -ray.direction;                    // ray exactly parallel to the plane (practically never)

        direction = Vector3.ProjectOnPlane(direction, surfaceNormal);
        if (direction.sqrMagnitude < 1e-8f)
            return Vector3.zero;

        return direction.normalized * magnitude;
    }

    Vector3 GetSurfaceNormal(Vector3 ballCenter)
    {
        if (!alignShotToSlope)
            return Vector3.up;

        // Straight down to the ground; 2 radii reaches the surface on slopes up to 60 degrees
        RaycastHit hit;
        int groundMask = ~LayerMask.GetMask(new string[] { "Player" });
        if (Physics.Raycast(ballCenter, Vector3.down, out hit, GetBallRadius() * 2f, groundMask, QueryTriggerInteraction.Ignore))
        {
            if (hit.normal.y > 0.5f) // ignore wall-like surfaces
                return hit.normal;
        }
        return Vector3.up; // in the air or no ground found: shoot horizontally
    }

    Vector3 GetBallCenter()
    {
        if (mySolidCollider != null)
            return mySolidCollider.bounds.center;
        return myRigidBody.position;
    }

    float GetBallRadius()
    {
        if (mySolidCollider != null)
            return mySolidCollider.bounds.extents.y;
        return 0.05f;
    }

    // Distance between two screen points in "screen heights" (x scaled by aspect), same measure as FollowArrow
    float ScreenDistance(Vector3 a, Vector3 b)
    {
        Vector3 va = myMainCamera.ScreenToViewportPoint(a);
        Vector3 vb = myMainCamera.ScreenToViewportPoint(b);
        float aspect = myMainCamera.aspect;
        return Vector2.Distance(new Vector2(va.x * aspect, va.y), new Vector2(vb.x * aspect, vb.y));
    }
    #endregion
}
