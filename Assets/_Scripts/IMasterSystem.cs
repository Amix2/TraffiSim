using Unity.Physics;

public interface IMasterSystem
{
    CollisionWorld CollisionWorld { get; }
    public MessageQueue MessageQueue { get; }

    public int GetVehicleCountLimit();

    public void SetVehicleCountLimit(int count);
}