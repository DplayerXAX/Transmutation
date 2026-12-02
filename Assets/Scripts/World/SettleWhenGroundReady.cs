using UnityEngine;

/// <summary>
/// Holds a freshly placed physics object still until the generated ground under it exists, then sets it down on
/// that ground and lets physics take over. Without it, something placed before its terrain chunk is built falls
/// straight through the world. Removes itself once settled.
/// </summary>
public sealed class SettleWhenGroundReady : MonoBehaviour
{
    [Tooltip("Height above the ground it is set down at.")]
    public float lift = 0.4f;

    private Rigidbody body;
    private bool wasKinematic;
    private float nextCheck;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        if (body != null) wasKinematic = body.isKinematic;
    }

    private void Update()
    {
        // Kept still every frame (its own start-up code may switch physics back on).
        if (body != null) { if (!body.isKinematic) body.linearVelocity = Vector3.zero; body.isKinematic = true; }
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + 0.25f;
        // Of the ground-layer surfaces in the column, take the one nearest to where it was placed, so a tree crown
        // or ledge above it does not catch it (flowers used to end up floating on the silk tree crowns).
        Vector3 from = transform.position + Vector3.up * 20f;
        RaycastHit[] hits = Physics.RaycastAll(from, Vector3.down, 60f, 1 << 7, QueryTriggerInteraction.Ignore);
        int best = -1;
        float bestGap = float.MaxValue;
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider.transform.IsChildOf(transform)) continue;
            float gap = Mathf.Abs(hits[i].point.y - transform.position.y);
            if (gap < bestGap) { bestGap = gap; best = i; }
        }
        if (best < 0) return;
        RaycastHit hit = hits[best];
        transform.position = hit.point + Vector3.up * lift;
        if (body != null)
        {
            body.position = transform.position;
            body.isKinematic = wasKinematic;
        }
        Destroy(this);
    }
}
