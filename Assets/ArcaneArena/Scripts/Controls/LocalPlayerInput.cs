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
        /// <summary>Default key per cast slot, in InputButton.Cast0.. order.</summary>
        public static readonly string[] CastBindings =
        {
            "<Mouse>/leftButton",   // 0 Arcane Bolt
            "<Mouse>/rightButton",  // 1 Ward
            "<Keyboard>/q",         // 2 (later)
            "<Keyboard>/e",         // 3 Fireball
            "<Keyboard>/c",         // 4 Mud Wall
            "<Mouse>/middleButton", // 5 Teleport
            "<Keyboard>/r",         // 6 (later)
            "<Keyboard>/x",         // 7 (later)
            "<Keyboard>/z",         // 8 (later)
        };
        public static readonly string[] CastLabels = { "LMB", "RMB", "Q", "E", "C", "MMB", "R", "X", "Z" };
        public static int CastSlots => CastBindings.Length;

        [SerializeField] ThirdPersonCamera playerCamera; // falls back to Camera.main
        [SerializeField] bool lockCursorOnStart = true;
        [SerializeField] float maxAimDistance = 200f;
        [SerializeField] LayerMask aimMask = ~0;

        InputAction move, look, sigil, jump, sprint, swapShoulder, toggleCursor;
        InputAction strokeUp, strokeLeft, strokeDown, strokeRight;
        InputAction[] cast;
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
            sigil = new InputAction("Sigil", InputActionType.Button, "<Keyboard>/f");
            strokeUp = new InputAction("StrokeUp", InputActionType.Button, "<Keyboard>/w");
            strokeLeft = new InputAction("StrokeLeft", InputActionType.Button, "<Keyboard>/a");
            strokeDown = new InputAction("StrokeDown", InputActionType.Button, "<Keyboard>/s");
            strokeRight = new InputAction("StrokeRight", InputActionType.Button, "<Keyboard>/d");
            jump = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            sprint = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
            // Middle mouse is Teleport now, so shoulder swap is V only.
            swapShoulder = new InputAction("SwapShoulder", InputActionType.Button, "<Keyboard>/v");
            toggleCursor = new InputAction("ToggleCursor", InputActionType.Button, "<Keyboard>/escape");

            cast = new InputAction[CastBindings.Length];
            for (int i = 0; i < cast.Length; i++)
                cast[i] = new InputAction($"Cast{i}", InputActionType.Button, CastBindings[i]);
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
            fn(move); fn(look); fn(sigil); fn(jump); fn(sprint); fn(swapShoulder); fn(toggleCursor);
            fn(strokeUp); fn(strokeLeft); fn(strokeDown); fn(strokeRight);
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
            // OR in WasPressedThisFrame so sub-frame taps are never dropped.
            s.Set(InputButton.StrokeUp, Held(strokeUp));
            s.Set(InputButton.StrokeLeft, Held(strokeLeft));
            s.Set(InputButton.StrokeDown, Held(strokeDown));
            s.Set(InputButton.StrokeRight, Held(strokeRight));
            if (active)
            {
                s.Set(InputButton.Sigil, Held(sigil));
                s.Set(InputButton.Jump, Held(jump));
                s.Set(InputButton.Sprint, Held(sprint));
                for (int i = 0; i < cast.Length; i++)
                    s.Set(PlayerInputState.CastButton(i), Held(cast[i]));
            }
            return s;
        }

        static bool Held(InputAction a) => a.IsPressed() || a.WasPressedThisFrame();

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
