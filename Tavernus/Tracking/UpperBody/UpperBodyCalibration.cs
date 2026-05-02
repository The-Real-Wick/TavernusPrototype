namespace Tavernus.Tracking.UpperBody;

public sealed class UpperBodyCalibration
{
    public bool IsCalibrated { get; set; }
    public double ShoulderWidth { get; set; } = 2.2;
    public double LeftUpperArmLength { get; set; } = 1.1;
    public double LeftForearmLength { get; set; } = 1.0;
    public double RightUpperArmLength { get; set; } = 1.1;
    public double RightForearmLength { get; set; } = 1.0;
    public double NeckLength { get; set; } = 0.45;
}
