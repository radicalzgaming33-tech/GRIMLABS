using UnityEngine;

public class GorillaLocomotion : MonoBehaviour
{
    public Rigidbody playerRigidbody;
    public Transform leftHand;
    public Transform rightHand;
    public float runMultiplier = 1.65f;
    public float verticalMultiplier = 0.55f;
    public float minJumpVelocity = 1.8f;
    public float maxJumpSpeed = 12.0f;
    public float handRadius = 0.08f;

    [Header("Wall Grip Settings")]
    [Range(0.1f, 1f)] public float baseWallGrip = 0.65f;
    [Range(0f, 0.5f)] public float highSpeedGripBoost = 0.25f;
    [Range(0f, 1f)] public float wallGravityMultiplier = 0.25f;

    private Vector3 lastLeftLocalPos;
    private Vector3 lastRightLocalPos;
    private Vector3 lastLeftWorldPos;
    private Vector3 lastRightWorldPos;
    private SphereCollider tempHandCollider;

    private Vector3[] leftVelocityHistory = new Vector3[3];
    private Vector3[] rightVelocityHistory = new Vector3[3];
    private int historyIndex = 0;

    void Start()
    {
        lastLeftLocalPos = leftHand.localPosition;
        lastRightLocalPos = rightHand.localPosition;
        lastLeftWorldPos = leftHand.position;
        lastRightWorldPos = rightHand.position;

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

        Vector3 leftRawVel = transform.TransformDirection(-leftDelta) / Time.fixedDeltaTime;
        Vector3 rightRawVel = transform.TransformDirection(-rightDelta) / Time.fixedDeltaTime;

        leftVelocityHistory[historyIndex] = leftRawVel;
        rightVelocityHistory[historyIndex] = rightRawVel;
        historyIndex = (historyIndex + 1) % 3;

        Vector3 pushOutOffset = Vector3.zero;
        bool leftTouching = ResolveHandCollision(lastLeftWorldPos, leftHand.position, ref pushOutOffset);
        bool rightTouching = ResolveHandCollision(lastRightWorldPos, rightHand.position, ref pushOutOffset);

        if (pushOutOffset != Vector3.zero)
        {
            playerRigidbody.position += pushOutOffset;
            if (pushOutOffset.y > 0f && playerRigidbody.linearVelocity.y < 0f)
            {
                Vector3 v = playerRigidbody.linearVelocity;
                v.y = 0f;
                playerRigidbody.linearVelocity = v;
            }
        }

        if (leftTouching || rightTouching)
        {
            Vector3 leftAvg = GetAverageVelocity(leftVelocityHistory);
            Vector3 rightAvg = GetAverageVelocity(rightVelocityHistory);

            Vector3 chosenVelocity = Vector3.zero;

            if (leftTouching && rightTouching)
            {
                chosenVelocity = (leftAvg.sqrMagnitude > rightAvg.sqrMagnitude) ? leftAvg : rightAvg;
            }
            else if (leftTouching)
            {
                chosenVelocity = leftAvg;
            }
            else
            {
                chosenVelocity = rightAvg;
            }

            if (pushOutOffset.y > 0f && chosenVelocity.y < 0f)
            {
                chosenVelocity.y = 0f;
            }

            float scaledY = chosenVelocity.y * verticalMultiplier;
            if (scaledY < minJumpVelocity)
            {
                scaledY = 0f;
            }

            Vector3 targetVelocity = new Vector3(
                chosenVelocity.x * runMultiplier,
                scaledY,
                chosenVelocity.z * runMultiplier
            );

            targetVelocity = Vector3.ClampMagnitude(targetVelocity, maxJumpSpeed);

            Vector3 currentVel = playerRigidbody.linearVelocity;
            Vector3 currentHoriz = new Vector3(currentVel.x, 0f, currentVel.z);
            Vector3 targetHoriz = new Vector3(targetVelocity.x, 0f, targetVelocity.z);

            float speedFactor = Mathf.Clamp01(currentVel.magnitude / maxJumpSpeed);
            float dynamicGrip = Mathf.Clamp01(baseWallGrip + (speedFactor * highSpeedGripBoost));

            if (targetHoriz.sqrMagnitude > currentHoriz.sqrMagnitude)
            {
                currentVel.x = targetVelocity.x;
                currentVel.z = targetVelocity.z;
            }
            else
            {
                currentVel.x = Mathf.Lerp(currentVel.x, targetVelocity.x, dynamicGrip);
                currentVel.z = Mathf.Lerp(currentVel.z, targetVelocity.z, dynamicGrip);
            }

            if (targetVelocity.y > currentVel.y)
            {
                currentVel.y = targetVelocity.y;
            }
            else if (currentVel.y < 0f)
            {
                currentVel.y = Mathf.Lerp(currentVel.y, 0f, dynamicGrip * (1f - wallGravityMultiplier));
            }

            playerRigidbody.linearVelocity = currentVel;
        }

        lastLeftLocalPos = leftHand.localPosition;
        lastRightLocalPos = rightHand.localPosition;
        lastLeftWorldPos = leftHand.position;
        lastRightWorldPos = rightHand.position;
    }

    Vector3 GetAverageVelocity(Vector3[] history)
    {
        Vector3 sum = Vector3.zero;
        for (int i = 0; i < history.Length; i++)
        {
            sum += history[i];
        }
        return sum / history.Length;
    }

    bool ResolveHandCollision(Vector3 startPos, Vector3 endPos, ref Vector3 totalPushOut)
    {
        LayerMask worldMask = ~LayerMask.GetMask("Ignore Raycast");
        bool touched = false;
        Vector3 resolvedEndPos = endPos;

        Vector3 sweepDir = endPos - startPos;
        float sweepDist = sweepDir.magnitude;
        if (sweepDist > 0.001f && Physics.SphereCast(startPos, handRadius, sweepDir.normalized, out RaycastHit sweepHit, sweepDist, worldMask, QueryTriggerInteraction.Ignore))
        {
            touched = true;
            resolvedEndPos = startPos + sweepDir.normalized * sweepHit.distance;
            totalPushOut += (resolvedEndPos - endPos);
        }

        Collider[] hits = Physics.OverlapSphere(resolvedEndPos, handRadius, worldMask, QueryTriggerInteraction.Ignore);
        tempHandCollider.transform.position = resolvedEndPos;

        foreach (Collider hit in hits)
        {
            if (Physics.ComputePenetration(
                tempHandCollider, resolvedEndPos, Quaternion.identity,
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