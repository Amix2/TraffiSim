// Same order as the choices of ToolRadioButtons in Main.uxml
public enum eToolType : int
{
    Select, Debug
}

public class ChangeToolMsg : ISingleMessage
{
    private eToolType m_nToolType;

    public ChangeToolMsg(eToolType nToolType)
    {
        m_nToolType = nToolType;
    }

    public void Execute(MasterSystem masterSystem)
    {
        switch (m_nToolType)
        {
            case eToolType.Select: ToolUtility.Switch(masterSystem.EntityManager, new SelectTool()); break;
            case eToolType.Debug: ToolUtility.Switch(masterSystem.EntityManager, new DebugTool()); break;
        }
    }
}
