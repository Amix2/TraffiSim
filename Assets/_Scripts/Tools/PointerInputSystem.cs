using Unity.Entities;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Fills the PointerInput singleton. Lives here because Core can't see the UI.</summary>
[UpdateInGroup(typeof(ToolSystemGroup), OrderFirst = true)]
[UpdateBefore(typeof(PickingSystemGroup))]
public partial class PointerInputSystem : SystemBase
{
    protected override void OnCreate()
    {
        EntityManager.CreateSingleton<PointerInput>();
    }

    protected override void OnUpdate()
    {
        PointerInput pointer = default;
        Mouse mouse = Mouse.current;
        Camera camera = Camera.main;
        if (mouse != null && camera != null)
        {
            Ray ray = camera.ScreenPointToRay(mouse.position.ReadValue());
            pointer.RayOrigin = ray.origin;
            pointer.RayDirection = ray.direction;
            pointer.Pressed = mouse.leftButton.wasPressedThisFrame;
        }
        UIHoverManager ui = UIHoverManager.Instance;
        pointer.IsOverUI = ui != null && ui.IsPointerOverUI;
        // While typing, Esc only cancels the typing
        pointer.CancelPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame
            && (ui == null || !ui.IsTyping);
        if (ui != null && pointer.ClickedWorld)
            ui.FinishTyping();
        SystemAPI.SetSingleton(pointer);
    }
}
