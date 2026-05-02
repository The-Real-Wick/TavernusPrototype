namespace Tavernus.Tracking.UpperBody;

public sealed class UpperBodyJointState
{
    public string Id { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public double Confidence { get; set; }
    public bool Predicted { get; set; }
}
