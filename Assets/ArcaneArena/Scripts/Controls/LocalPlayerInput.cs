using ArcaneArena.CameraRig;
using ArcaneArena.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArcaneArena.Controls
{
    /// <summary>
    /// Reads mouse + keyboard on the local machine and packs it into a PlayerInputState.
    /// Only the locally-controlled player should have this enabled. With Fusion, the body of
    /// BuildState() becomes your INetworkRunnerCallbacks.OnInput(...) implementation.
    /// Bindings are created in code so there is no .inputactions asset to wire up.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class LocalPlayerInput : MonoBehaviour, IPlayerInputSource
    {
        public const int CastSlots = 4;

        [SerializeField] ThirdPersonCamera playerCamera; // falls back to Camera.main
        [SerializeField] bool lockCursorOnStart = true;
        [SerializeField] float maxAimDistance = 200f;
        [SerializeField] LayerMask aimMask = ~0;

        InputAction move, look, jump, sprint, swapShoulder, toggleCursor;
        readonly InputAction[] cast = new InputAction[CastSlots];
        readonly RaycastHit[] aimHits = new RaycastHit[32];
        PlayerInputState current;

        public PlayerInputState Current => current;
        /// <summary>Local-only: raw mouse delta this frame, consumed by the camera. Never networked.</summary>
        public Vector2 LookDelta { get; private set; }
        /// <summary>Local-only: shoulder swap pressed this frame.</summary>
        public bool SwapShoulderPressed { get; private set; }
        public bool CursorCaptured => Cursor.lockState == CursorLockMode.Locked;

        void Awake()
        {
            move = new InputAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
            jump = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            sprint = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
            swapShoulder = new InputAction("SwapShoulder", InputActionType.Button, "<Keyboard>/v");
            toggleCursor = new InputAction("ToggleCursor", InputActionType.Button, "<Keyboard>/escape");
            cast[0] = new InputAction("Cast0", InputActionType.Button, "<Mouse>/leftButton");
            cast[1] = new InputAction("Cast1", InputActionType.Button, "<Mouse>/rightButton");
            cast[2] = new InputAction("Cast2", InputActionType.Button, "<Keyboard>/q");
            cast[3] = new InputAction("Cast3", InputActionType.Button, "<Keyboard>/e");
        }

        void Start()
        {
            if (!playerCamera && Camera.main) playerCamera = Camera.main.GetComponent<ThirdPersonCamera>();
        }

        void OnEnable()
        {
            ForEachAction(a => a.Enable());
            if (lockCursorOnStart) SetCursorCaptured(true);
        }

        void OnDisable() => ForEachAction(a => a.Disable());
        void OnDestroy() => ForEachAction(a => a.Dispose());

        void ForEachAction(System.Action<InputAction> fn)
        {
            if (move == null) return;
            fn(move); fn(look); fn(jump); fn(sprint); fn(swapShoulder); fn(toggleCursor);
            foreach (var a in cast) fn(a);
        }

        void Update()
        {
            if (toggleCursor.WasPressedThisFrame()) SetCursorCaptured(!CursorCaptured);

            // Click while the cursor is free re-captures it without firing.
            if (!CursorCaptured && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                SetCursorCaptured(true);

            current = BuildState();
        }

        PlayerInputState BuildState()
        {
            bool active = CursorCaptured;
            LookDelta = active ? look.ReadValue<Vector2>() : Vector2.zero;
            SwapShoulderPressed = active && swapShoulder.WasPressedThisFrame();

            var s = new PlayerInputState
            {
                Move = Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f),
                LookYaw = playerCamera ? playerCamera.Yaw : transform.eulerAngles.y,
                LookPitch = playerCamera ? playerCamera.Pitch : 0f,
                AimPoint = ResolveAimPoint(),
            };
            s.Set(InputButton.Jump, jump.IsPressed());
            s.Set(InputButton.Sprint, sprint.IsPressed());
            if (active)
            {
                for (int i = 0; i < CastSlots; i++)
                    // OR in WasPressedThisFrame so sub-frame clicks are never dropped.
                    s.Set(PlayerInputState.CastButton(i), cast[i].IsPressed() || cast[i].WasPressedThisFrame());
            }
            return s;
        }

        Vector3 ResolveAimPoint()
        {
            if (!playerCamera) return transform.position + transform.forward * maxAimDistance;

            Ray ray = playerCamera.AimRay;
            Vector3 point = ray.GetPoint(maxAimDistance);
            float best = float.MaxValue;
            int n = Physics.RaycastNonAlloc(ray, aimHits, maxAimDistance, aimMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = aimHits[i];
                if (h.collider.transform.IsChildOf(transform)) continue; // never aim at yourself
                if (h.distance < best) { best = h.distance; point = h.point; }
            }
            return point;
        }

        public static void SetCursorCaptured(bool captured)
        {
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
        }
    }
}
