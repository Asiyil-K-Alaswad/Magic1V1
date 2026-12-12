using ArcaneArena.Controls;
using UnityEngine;

namespace ArcaneArena.CameraRig
{
    /// <summary>
    /// Over-the-shoulder orbit camera with wall collision and shoulder swap (V).
    /// Local-only: with Fusion, attach it to the player whose Object.HasInputAuthority is true.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class ThirdPersonCamera : MonoBehaviour
    {
        [SerializeField] Transform target;

        [Header("Orbit")]
        [SerializeField] float sensitivity = 0.1f; // degrees per mouse count
        [SerializeField] bool invertY;
        [SerializeField] float minPitch = -45f;
        [SerializeField] float maxPitch = 70f;

        [Header("Framing")]
        [SerializeField] float pivotHeight = 1.6f;
        [SerializeField] float distance = 3.2f;
        [SerializeField] float shoulderOffset = 0.65f;
        [SerializeField] float followSharpness = 30f;
        [SerializeField] float shoulderSwapSharpness = 10f;

        [Header("Collision")]
        [SerializeField] LayerMask collisionMask = ~0;
        [SerializeField] float collisionRadius = 0.2f;
        [SerializeField] float zoomOutSharpness = 8f;

        LocalPlayerInput input;
        Transform ignoreRoot;
        float yaw, pitch, side = 1f, currentSide = 1f, currentDistance;
        Vector3 smoothedPivot;
        readonly RaycastHit[] hits = new RaycastHit[16];

        public float Yaw => yaw;
        public float Pitch => pitch;
        public Ray AimRay => new Ray(transform.position, transform.forward);
        public Transform Target => target;

        void Start() => SetTarget(target);

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            input = target ? target.GetComponentInParent<LocalPlayerInput>() : null;
            ignoreRoot = input ? input.transform : target;
            if (!target) return;
            yaw = target.eulerAngles.y;
            pitch = 10f;
            smoothedPivot = target.position + Vector3.up * pivotHeight;
            currentDistance = distance;
        }

        void LateUpdate()
        {
            if (!target) return;
            float dt = Time.deltaTime;

            if (input)
            {
                Vector2 d = input.LookDelta;
                yaw = Mathf.Repeat(yaw + d.x * sensitivity, 360f);
                pitch += (invertY ? d.y : -d.y) * sensitivity;
                if (input.SwapShoulderPressed) side = -side;
            }
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            currentSide = Mathf.Lerp(currentSide, side, 1f - Mathf.Exp(-shoulderSwapSharpness * dt));

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 targetPivot = target.position + Vector3.up * pivotHeight;
            smoothedPivot = Vector3.Lerp(smoothedPivot, targetPivot, 1f - Mathf.Exp(-followSharpness * dt));

            // Pivot -> shoulder, collision-checked so the shoulder never pokes into a wall.
            Vector3 shoulderDelta = rot * Vector3.right * (shoulderOffset * currentSide);
            float shoulderLen = shoulderDelta.magnitude;
            Vector3 shoulder = smoothedPivot;
            if (shoulderLen > 0.001f)
            {
                Vector3 dir = shoulderDelta / shoulderLen;
                shoulder = smoothedPivot + dir * CastDistance(smoothedPivot, dir, shoulderLen);
            }

            // Shoulder -> camera: snap in on collision, ease back out.
            Vector3 back = rot * Vector3.back;
            float wanted = CastDistance(shoulder, back, distance);
            currentDistance = wanted < currentDistance
                ? wanted
                : Mathf.Lerp(currentDistance, wanted, 1f - Mathf.Exp(-zoomOutSharpness * dt));

            transform.SetPositionAndRotation(shoulder + back * currentDistance, rot);
        }

        float CastDistance(Vector3 origin, Vector3 dir, float maxDist)
        {
            float best = maxDist;
            int n = Physics.SphereCastNonAlloc(origin, collisionRadius, dir, hits, maxDist, collisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.distance <= 0f) continue; // started overlapping; ignore rather than pin the camera
                if (ignoreRoot && h.collider.transform.IsChildOf(ignoreRoot)) continue;
                if (h.distance < best) best = h.distance;
            }
            return best;
        }
    }
}
