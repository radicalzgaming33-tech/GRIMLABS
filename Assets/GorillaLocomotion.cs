using UnityEngine;

public class GorillaLocomotion : MonoBehaviour
{
    public Rigidbody playerRigidbody;
    public Transform leftHand;
    public Transform rightHand;
    public float runMultiplier = 1.6f;
    public float verticalMultiplier = 1.1f;
    public float maxJumpSpeed = 9.0f;
    public float handRadius = 0.08f;

    private Vector3 lastLeftLocalPos;
    private Vector3 lastRightLocalPos;
    private SphereCollider tempHandCollider;

    private Vector3[] velocityHistory = new Vector3[3];
    private int historyIndex = 0;

    void Start()
    {
        lastLeftLocalPos = leftHand.localPosition;
        lastRightLocalPos = rightHand.localPosition;

        GameObject helper = new GameObject("HandDepenetrationHelper");
        helper.layer = LayerMask.NameToLayer("Ignore Raycast");
        tempHandCollider = helper.AddComponent<SphereCollider>();
        tempHandCollider.radius = handRadius;
        tempHandCollider.isTrigger = true;
    }

    void FixedUpdate()
    {
        Vector3 leftDelta = leftHand.localPosition - lastLeftLocalPos;
        Vector3 rightDelta = rightHand.localPosition - lastRightLocalPos;

        Vector3 pushOutOffset = Vector3.zero;
        bool leftTouching = ResolveHandCollision(leftHand.position, ref pushOutOffset);
        bool rightTouching = ResolveHandCollision(rightHand.position, ref pushOutOffset);

        if (pushOutOffset != Vector3.zero)
        {
            playerRigidbody.position += pushOutOffset;
        }

        Vector3 rawFrameVelocity = Vector3.zero;
        if (leftTouching && rightTouching)
            rawFrameVelocity = transform.TransformDirection(-(leftDelta + rightDelta) * 0.5f) / Time.fixedDeltaTime;
        else if (leftTouching)
            rawFrameVelocity = transform.TransformDirection(-leftDelta) / Time.fixedDeltaTime;
        else if (rightTouching)
            rawFrameVelocity = transform.TransformDirection(-rightDelta) / Time.fixedDeltaTime;

        velocityHistory[historyIndex] = rawFrameVelocity;
        historyIndex = (historyIndex + 1) % velocityHistory.Length;

        if (leftTouching || rightTouching)
        {
            Vector3 averageVelocity = Vector3.zero;
            for (int i = 0; i < velocityHistory.Length; i++)
            {
                averageVelocity += velocityHistory[i];
            }
            averageVelocity /= velocityHistory.Length;

            if (pushOutOffset.y > 0f && averageVelocity.y < 0f)
            {
                averageVelocity.y = 0f;
            }

            Vector3 targetVelocity = new Vector3(
                averageVelocity.x * runMultiplier,
                averageVelocity.y * verticalMultiplier,
                averageVelocity.z * runMultiplier
            );

            // --- THESE LINES WERE ACCIDENTALLY DELETED IN YOUR PASTE ---
            targetVelocity = Vector3.ClampMagnitude(targetVelocity, maxJumpSpeed);

            if (targetVelocity.y > playerRigidbody.linearVelocity.y)
            {
                playerRigidbody.linearVelocity = targetVelocity;
            }
            else
            {
                playerRigidbody.linearVelocity = new Vector3(targetVelocity.x, playerRigidbody.linearVelocity.y, targetVelocity.z);
            }
        } // <--- THIS CLOSING BRACE WAS ALSO MISSING

        lastLeftLocalPos = leftHand.localPosition;
        lastRightLocalPos = rightHand.localPosition;
    }

    bool ResolveHandCollision(Vector3 handPos, ref Vector3 totalPushOut)
    {
        LayerMask worldMask = ~LayerMask.GetMask("Ignore Raycast");
        Collider[] hits = Physics.OverlapSphere(handPos, handRadius, worldMask, QueryTriggerInteraction.Ignore);

        bool touched = false;
        tempHandCollider.transform.position = handPos;

        foreach (Collider hit in hits)
        {
            if (Physics.ComputePenetration(
                tempHandCollider, handPos, Quaternion.identity,
                hit, hit.transform.position, hit.transform.rotation,
                out Vector3 direction, out float distance))
            {
                touched = true;
                totalPushOut += direction * distance;
            }
        }
        return touched;
    }
}