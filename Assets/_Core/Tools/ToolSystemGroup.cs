using Unity.Entities;

/// <summary>Tool systems. Runs before the road systems, so edits are visible in the same frame.</summary>
[UpdateInGroup(typeof(SimulationSystemGroup), OrderFirst = true)]
[UpdateAfter(typeof(BeginSimulationEntityCommandBufferSystem))]
public partial class ToolSystemGroup : ComponentSystemGroup
{
}
