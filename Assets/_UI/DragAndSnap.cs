using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Lets the user drag a panel by its handle. The base position is where the layout puts the panel; dragging only adds an offset.
/// Dropped close to the base position, the panel slides back to it. Double-clicking the handle also sends it back.
/// </summary>
public class DragAndSnap : Manipulator
{
    private const float SnapDistance = 40f;
    private const float SnapSeconds = 0.15f;

    private readonly VisualElement Handle;
    private readonly VisualElement Area;    // the panel can't be dragged out of this element

    private Vector2 Offset;
    private Vector2 GrabOffset;             // Offset minus the pointer position when the drag started

    public DragAndSnap(VisualElement handle, VisualElement area)
    {
        Handle = handle;
        Area = area;
    }

    protected override void RegisterCallbacksOnTarget()
    {
        Handle.RegisterCallback<PointerDownEvent>(OnPointerDown);
        Handle.RegisterCallback<PointerMoveEvent>(OnPointerMove);
        Handle.RegisterCallback<PointerUpEvent>(OnPointerUp);
        Handle.RegisterCallback<PointerCaptureOutEvent>(OnCaptureLost);
        target.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
        Area.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
    }

    protected override void UnregisterCallbacksFromTarget()
    {
        Handle.UnregisterCallback<PointerDownEvent>(OnPointerDown);
        Handle.UnregisterCallback<PointerMoveEvent>(OnPointerMove);
        Handle.UnregisterCallback<PointerUpEvent>(OnPointerUp);
        Handle.UnregisterCallback<PointerCaptureOutEvent>(OnCaptureLost);
        target.UnregisterCallback<GeometryChangedEvent>(OnGeometryChanged);
        Area.UnregisterCallback<GeometryChangedEvent>(OnGeometryChanged);
    }

    private void OnPointerDown(PointerDownEvent e)
    {
        if (e.button != 0)
            return;

        e.StopPropagation();
        if (e.clickCount == 2)
        {
            MoveTo(Vector2.zero, SnapSeconds);
            return;
        }
        GrabOffset = Offset - (Vector2)e.position;
        Handle.CapturePointer(e.pointerId);
    }

    private void OnPointerMove(PointerMoveEvent e)
    {
        if (Handle.HasPointerCapture(e.pointerId))
            MoveTo(GrabOffset + (Vector2)e.position, 0);
    }

    // Releasing the pointer ends the drag in OnCaptureLost
    private void OnPointerUp(PointerUpEvent e)
    {
        if (e.button == 0)
            Handle.ReleasePointer(e.pointerId);
    }

    private void OnCaptureLost(PointerCaptureOutEvent e)
    {
        if (Offset.magnitude <= SnapDistance)
            MoveTo(Vector2.zero, SnapSeconds);
    }

    // The window or the panel changed size: keep the panel inside the area
    private void OnGeometryChanged(GeometryChangedEvent e)
    {
        if (target.resolvedStyle.display != DisplayStyle.None)
            MoveTo(Offset, 0);
    }

    private void MoveTo(Vector2 offset, float seconds)
    {
        offset = KeepInArea(offset);
        if (offset == Offset)
            return;

        Offset = offset;
        // Set from code and not in USS, because it has to apply to the change right below
        target.style.transitionDuration = new List<TimeValue> { new(seconds) };
        target.style.translate = new Translate(offset.x, offset.y);
    }

    private Vector2 KeepInArea(Vector2 offset)
    {
        Rect area = Area.worldBound;
        Vector2 basePosition = target.parent.LocalToWorld(target.layout.position);
        Vector2 min = area.min - basePosition;
        Vector2 max = area.max - target.layout.size - basePosition;
        // The upper left corner, with the handle, wins if the panel doesn't fit
        return Vector2.Max(Vector2.Min(offset, max), min);
    }
}
