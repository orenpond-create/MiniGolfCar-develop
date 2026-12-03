using UnityEngine;

// Sits at the bottom of a cup and logs when the golf ball - or the ball-sized car - drops in.
// Trigger colliders are ignored, so the ball's large click-helper trigger doesn't count as holed.
// The car has several colliders (wheels + body), so each object is reported once per drop.
[RequireComponent(typeof(Collider))]
public class BallCupTrigger : MonoBehaviour
{
    Rigidbody lastBody;
    float lastTime = -10f;

    void OnTriggerEnter(Collider other)
    {
        if (other.isTrigger)
            return;
        Rigidbody body = other.attachedRigidbody;
        if (body != null && body == lastBody && Time.time - lastTime < 1f)
            return;   // another collider of the same object that was just reported

        string what = null;
        if (other.GetComponentInParent<Ball>() != null)
            what = "Ball";
        else if (other.GetComponentInParent<CarMovement>() != null)
            what = "Car";
        if (what == null)
            return;

        lastBody = body;
        lastTime = Time.time;
        Debug.Log(what + " holed in " + name + "!");
    }
}
