using Unity.Cinemachine;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

public class CameraController : MonoBehaviour
{
    public float MoveSpeed = 1f;    // [2*screens/s]
    public float RotationSpeed = 180f; // [degrees/s]
    public float ZoomSpeed = 1f;

    public bool DragToMove = true;
    public MouseButton DragButton = MouseButton.Middle;

    public CinemachineCamera Camera;

    private InputSystem_Actions InputActions;

    // Start is called before the first frame update
    private void Start()
    {
    }

    // Update is called once per frame
    private void Update()
    {
        // Ground point that was under the cursor last frame, taken before anything moves
        Mouse mouse = Mouse.current;
        Vector3 grabbedPoint = default;
        bool isDragging = DragToMove && mouse != null && IsDragHeld(mouse)
            && TryScreenToGround(mouse.position.ReadValueFromPreviousFrame(), out grabbedPoint);

        // dt normalized
        float2 UserMovement = InputActions.Player.Move.ReadValue<Vector2>() * Time.deltaTime * MoveSpeed;
        float2 UserRotation = InputActions.Player.Rotate.ReadValue<Vector2>() * Time.deltaTime * RotationSpeed;

        Vector2 UserScroll = InputActions.Player.Zoom.ReadValue<Vector2>() * Time.deltaTime * ZoomSpeed;

        // Typing shouldn't move the camera, and scrolling a panel shouldn't zoom it
        UIHoverManager ui = UIHoverManager.Instance;
        if (ui != null && ui.IsTyping)
            UserMovement = UserRotation = float2.zero;
        if (ui != null && ui.IsPointerOverUI)
            UserScroll = Vector2.zero;

        if (Camera.Lens.ModeOverride == LensSettings.OverrideModes.Orthographic)
        {
            Camera.Lens.OrthographicSize -= UserScroll.y * math.sqrt(Camera.Lens.OrthographicSize + 1);
            Camera.Lens.OrthographicSize = math.clamp(Camera.Lens.OrthographicSize, 0.1f, 10000f);
            UserMovement *= Camera.Lens.OrthographicSize;
        }
        transform.Translate(new Vector3(UserMovement.x, 0, UserMovement.y), Space.Self);
        transform.RotateAround(transform.position, Vector3.up, UserRotation.x);

        if (isDragging)
        {
            // Recompute the camera pose for the moved rig now, without damping (negative delta time)
            Camera.InternalUpdateCameraState(Vector3.up, -1f);

            // Put the same ground point back under the cursor
            if (TryScreenToGround(mouse.position.ReadValue(), out Vector3 pointUnderCursor))
                transform.position += grabbedPoint - pointUnderCursor;

            // Skip damping in this frame's regular camera update too, otherwise the view trails behind the cursor
            Camera.PreviousStateIsValid = false;
        }
    }

    private bool IsDragHeld(Mouse mouse)
    {
        // Skip the press frame: the cursor's previous position is from before the press
        ButtonControl button = GetDragButton(mouse);
        return button.isPressed && !button.wasPressedThisFrame;
    }

    // Casts a ray from the last computed camera pose onto the horizontal plane at the rig's height.
    // Returns false when the ray misses the ground (e.g. cursor above the horizon).
    private bool TryScreenToGround(Vector2 screenPosition, out Vector3 point)
    {
        CameraState state = Camera.State;
        LensSettings lens = state.Lens;

        // Cursor offset from the screen center, in half screen heights
        Vector2 screenSize = new Vector2(Screen.width, Screen.height);
        Vector2 offset = (screenPosition * 2f - screenSize) / screenSize.y;

        Vector3 origin = state.GetFinalPosition();
        Quaternion rotation = state.GetFinalOrientation();
        Ray ray;
        if (lens.Orthographic)
        {
            offset *= lens.OrthographicSize;
            ray = new Ray(origin + rotation * new Vector3(offset.x, offset.y, 0), rotation * Vector3.forward);
        }
        else
        {
            offset *= math.tan(math.radians(lens.FieldOfView) * 0.5f);
            ray = new Ray(origin, rotation * new Vector3(offset.x, offset.y, 1));
        }

        Plane ground = new Plane(Vector3.up, transform.position);
        bool isHit = ground.Raycast(ray, out float distance);
        // A tilted orthographic ray can start below the ground; the point behind its origin is still the right one
        isHit |= lens.Orthographic && distance < 0;

        point = ray.GetPoint(distance);
        return isHit;
    }

    private ButtonControl GetDragButton(Mouse mouse)
    {
        switch (DragButton)
        {
            case MouseButton.Left: return mouse.leftButton;
            case MouseButton.Right: return mouse.rightButton;
            case MouseButton.Forward: return mouse.forwardButton;
            case MouseButton.Back: return mouse.backButton;
            default: return mouse.middleButton;
        }
    }

    private void Awake()
    {
        InputActions = new InputSystem_Actions();
    }

    private void OnEnable()
    {
        InputActions.Player.Enable();
    }

    private void OnDisable()
    {
        InputActions.Player.Disable();
    }
}