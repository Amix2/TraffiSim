using Unity.Entities;
using Unity.Mathematics;

// A tool is an entity: ActiveTool + a component that says which tool it is and holds its data.
// The logic lives in a system that requires that component, so it only runs while the tool is active.
// Tools that edit something derive their system from ToolSystemBase, which gives them a prefab.
// Use ToolUtility.Switch to change tools.

/// <summary>Present on the tool entity. Exactly one exists at a time.</summary>
public struct ActiveTool : IComponentData
{ }

/// <summary>The object the tool edits. On the tool entity, only for tools that edit something.</summary>
public struct ToolTarget : IComponentData
{
    public Entity Value;
}

/// <summary>The default tool: click things to start editing them.</summary>
public struct SelectTool : IComponentData
{ }

/// <summary>Mouse state for tools, refreshed at the start of ToolSystemGroup. Singleton.</summary>
public struct PointerInput : IComponentData
{
    public float3 RayOrigin;
    public float3 RayDirection;
    public bool Pressed;        // left button went down this frame
    public bool CancelPressed;  // Esc went down this frame
    public bool IsOverUI;

    public readonly bool ClickedWorld => Pressed && !IsOverUI;

    /// <summary>Where the cursor ray crosses the horizontal plane at the given height.</summary>
    public readonly bool TryGetPointAtHeight(float height, out float3 point)
    {
        point = default;
        if (math.abs(RayDirection.y) < 1e-6f)
            return false;

        float distance = (height - RayOrigin.y) / RayDirection.y;
        point = RayOrigin + RayDirection * distance;
        return distance >= 0;
    }
}
