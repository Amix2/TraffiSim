using Unity.Entities;

public struct DebugTool : IComponentData
{ }

[UpdateInGroup(typeof(ToolSystemGroup))]
public partial class DebugToolSystem : SystemBase
{
    protected override void OnCreate()
    {
        RequireForUpdate<DebugTool>();
    }

    protected override void OnUpdate()
    {
        ConsoleLogUI.Log("onupdate");
    }
}
