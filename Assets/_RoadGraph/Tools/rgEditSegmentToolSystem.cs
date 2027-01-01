using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

/// <summary>Edits the road segment in ToolTarget.</summary>
public struct EditSegmentTool : IComponentData
{ }

/// <summary>For now it highlights the segment and shows info about it; handles come next. SelectToolSystem opens and closes the tool.</summary>
public partial class EditSegmentToolSystem : ToolSystemBase<EditSegmentTool>
{
    protected override void OnToolUpdate(Entity tool, Entity target)
    {
        DrawHighlight(target);
    }

    protected override void BuildPanel(ToolPanel panel, Entity tool, Entity target)
    {
        panel.Title.text = "Road segment";
        panel.AddValue("Name", () => EntityManager.GetName(target));

        DynamicBuffer<RoadSegmentNode> nodes = EntityManager.GetBuffer<RoadSegmentNode>(target, isReadOnly: true);
        for (int i = 0; i < nodes.Length; i++)
        {
            Entity node = nodes[i].NodeEnt;
            panel.AddValue($"Node {i + 1}", () => GetNodeInfo(node));
        }

        panel.AddValue("Total width", () => $"{GetTotalWidth(target):F1} m");

        DynamicBuffer<RoadSegmentLane> lanes = EntityManager.GetBuffer<RoadSegmentLane>(target, isReadOnly: true);
        for (int i = 0; i < lanes.Length; i++)
        {
            RoadLaneEnt lane = lanes[i].LaneEnt;
            panel.AddValue($"Lane {i + 1}", () => GetLaneInfo(target, lane));
        }

        ToolPanelDebug.AddAllControls(panel);
    }

    private string GetNodeInfo(Entity node)
    {
        float2 pos = EntityManager.GetComponentData<RoadNodeData>(node).line2D.Point;
        return $"x {pos.x:F1}, z {pos.y:F1}";
    }

    private float GetTotalWidth(Entity segment)
    {
        float width = 0;
        foreach (RoadSegmentLane lane in EntityManager.GetBuffer<RoadSegmentLane>(segment, isReadOnly: true))
            width += EntityManager.GetComponentData<RoadLaneData>(lane.LaneEnt).LaneWidth;
        return width;
    }

    /// <summary>Forward means from node 1 to node 2.</summary>
    private string GetLaneInfo(Entity segment, RoadLaneEnt lane)
    {
        RoadPortEnt startPort = EntityManager.GetComponentData<RoadLaneData>(lane).StartPortEnt;
        RoadNodeEnt startNode = EntityManager.GetComponentData<RoadPortData>(startPort).ParentNodeEnt;
        RoadNodeEnt firstNode = EntityManager.GetBuffer<RoadSegmentNode>(segment, isReadOnly: true)[0].NodeEnt;
        string direction = startNode == firstNode ? "forward" : "backward";
        return $"{RoadLaneGeometry.GetCenterline(EntityManager, lane).Length:F1} m, {direction}";
    }

    private void DrawHighlight(RoadSegmentEnt segment)
    {
        const float Spacing = 0.5f;
        DrawShapesSystem drawer = World.GetExistingSystemManaged<DrawShapesSystem>();

        foreach (RoadSegmentLane lane in EntityManager.GetBuffer<RoadSegmentLane>(segment, isReadOnly: true))
        {
            Biarc centerline = RoadLaneGeometry.GetCenterline(EntityManager, lane.LaneEnt);
            int count = math.max(1, (int)math.ceil(centerline.Length / Spacing));
            for (int i = 0; i <= count; i++)
            {
                float2 pos = centerline.EvaluateFract((float)i / count).Pos;
                drawer.DrawSphere(Color.yellow, new float3(pos.x, RoadLaneGeometry.SurfaceHeight + 0.1f, pos.y), new float3(0.2f));
            }
        }
    }
}
