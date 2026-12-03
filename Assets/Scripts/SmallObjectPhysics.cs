using UnityEngine;

// Physics settings for very small objects (the ball-sized car) that Unity can't store in the scene.
// Collider.contactOffset is not serialized and defaults to Physics.defaultContactOffset (0.01 m = 1 cm).
// That is fine for a 3 m car, but for a 5 cm car it is about the size of a wheel: contacts are generated
// a whole wheel-size away, so the car hovers, catches on edges and reacts to obstacles before touching them.
// This sets a small offset on every collider under this object.
public class SmallObjectPhysics : MonoBehaviour
{
    [Tooltip("Contact offset (m) for every collider under this object. Unity's default is 0.01.")]
    [SerializeField] float contactOffset = 0.0005f;

    void Awake()
    {
        foreach (Collider col in GetComponentsInChildren<Collider>(true))
            col.contactOffset = contactOffset;
    }
}
