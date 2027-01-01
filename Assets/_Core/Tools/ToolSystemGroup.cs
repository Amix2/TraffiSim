using Unity.Entities;

/// <summary>Tool systems. Runs before the road systems, so edits are visible in the same frame.</summary>
[UpdateInGroup(typeof(SimulationSystemGroup), OrderFirst = true)]
[UpdateAfter(typeof(BeginSimulationEntityCommandBufferSystem))]
public partial class ToolSystemGroup : ComponentSystemGroup
{
    /// <summary>UI of the active tool. The main UI places it on screen.</summary>
    public ToolPanel Panel { get; } = new();
}
