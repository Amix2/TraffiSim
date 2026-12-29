using Unity.Entities;
using Unity.Mathematics;

/// <summary>Lane shape derived from its ports and nodes. Shared by the mesher and the tools.</summary>
public static class RoadLaneGeometry
{
    /// <summary>Height at which the road surface is drawn.</summary>
    public const float SurfaceHeight = 1.1f;

    /// <summary>How far the drawn surface extends past each side of the lane.</summary>
    public const float EdgeMargin = 0.1f;

    public static Biarc GetCenterline(EntityManager entityManager, RoadLaneEnt lane)
    {
        RoadLaneData laneData = entityManager.GetComponentData<RoadLaneData>(lane);
        RoadPortData startPort = entityManager.GetComponentData<RoadPortData>(laneData.StartPortEnt);
        RoadPortData endPort = entityManager.GetComponentData<RoadPortData>(laneData.EndPortEnt);
        Line2D startLine = entityManager.GetComponentData<RoadNodeData>(startPort.ParentNodeEnt).line2D;
        Line2D endLine = entityManager.GetComponentData<RoadNodeData>(endPort.ParentNodeEnt).line2D;

        // Leave and enter perpendicular to the node lines, on the side the lane is on
        Biarc straight = new Biarc(startPort.Position.xz, default, endPort.Position.xz, default);
        float2 startDir = startLine.SignedDistance(straight.EvaluateFract(0.1f).Pos) > 0 ? startLine.Normal : -startLine.Normal;
        float2 endDir = endLine.SignedDistance(straight.EvaluateFract(0.9f).Pos) > 0 ? -endLine.Normal : endLine.Normal;
        return new Biarc(startPort.Position.xz, startDir, endPort.Position.xz, endDir);
    }
}
