using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using Tavernus.Settings;

namespace Tavernus.UI;

public partial class PoseTuningWindow : Window
{
    private readonly AppSettings _settings;
    private readonly Action _save;
    private readonly Dictionary<string, TextBlock> _valueLabels = new();

    public PoseTuningWindow(AppSettings settings, string settingsPath, Action save)
    {
        InitializeComponent();
        _settings = settings;
        _save = save;
        SavePathText.Text = $"Saved to {settingsPath}";
        BuildFields();
        Closing += (_, _) => _save();
    }

    private void BuildFields()
    {
        AddHeader("Head Motion");
        AddSlider(nameof(AppSettings.HeadYawMultiplier), "Head left/right turn multiplier", -3, 3);
        AddSlider(nameof(AppSettings.HeadPitchMultiplier), "Head nod multiplier", -3, 3);
        AddSlider(nameof(AppSettings.HeadRollMultiplier), "Head roll multiplier", -3, 3);
        AddSlider(nameof(AppSettings.HeadTurnVisualStrength), "Head turn visual squash", 0, 0.8);
        AddSlider(nameof(AppSettings.HeadNodVisualStrength), "Head nod visual offset", 0, 60);
        AddSlider(nameof(AppSettings.HeadShadingStrength), "Head orientation shading strength", 0, 1);

        AddHeader("Rig Scale And Constraint Strength");
        AddSlider(nameof(AppSettings.DirectCameraRigScale), "Direct camera rig scale", 0.5, 5);
        AddSlider(nameof(AppSettings.DirectCameraRigOffsetX), "Direct camera rig X offset", -2.5, 2.5);
        AddSlider(nameof(AppSettings.DirectCameraRigOffsetY), "Direct camera rig Y offset", -2.5, 2.5);
        AddSlider(nameof(AppSettings.ShoulderWidthScale), "Shoulder width scale", 0.65, 1.45);
        AddSlider(nameof(AppSettings.ArmLengthScale), "Arm length scale", 0.65, 1.45);
        AddSlider(nameof(AppSettings.NeckLengthScale), "Neck length scale", 0.65, 1.45);
        AddSlider(nameof(AppSettings.ShoulderAnchorStrength), "Shoulder anchor strength", 0, 1);
        AddSlider(nameof(AppSettings.NeckAnchorStrength), "Neck anchor strength", 0, 1);

        AddHeader("Elbow And Forearm Tracking");
        AddSlider(nameof(AppSettings.ElbowReconstructionBlend), "Elbow reconstruction blend", 0, 1);
        AddSlider(nameof(AppSettings.ElbowConfidenceThreshold), "Elbow confidence threshold", 0, 1);
        AddSlider(nameof(AppSettings.WristConfidenceThreshold), "Wrist confidence threshold", 0, 1);
        AddSlider(nameof(AppSettings.ArmLengthTolerance), "Arm length tolerance", 0, 0.35);
        AddSlider(nameof(AppSettings.ElbowLengthErrorThreshold), "Elbow length error threshold", 0, 0.6);
        AddSlider(nameof(AppSettings.LeftUpperArmRotationMultiplier), "Left upper arm rotation multiplier", -3, 3);
        AddSlider(nameof(AppSettings.LeftForearmRotationMultiplier), "Left forearm rotation multiplier", -3, 3);
        AddSlider(nameof(AppSettings.RightUpperArmRotationMultiplier), "Right upper arm rotation multiplier", -3, 3);
        AddSlider(nameof(AppSettings.RightForearmRotationMultiplier), "Right forearm rotation multiplier", -3, 3);
        AddSlider(nameof(AppSettings.LeftElbowBendMultiplier), "Left elbow bend multiplier", 0.2, 3.5);
        AddSlider(nameof(AppSettings.RightElbowBendMultiplier), "Right elbow bend multiplier", 0.2, 3.5);
        AddSlider(nameof(AppSettings.LeftElbowBendBias), "Left elbow bend bias", -1.5, 1.5);
        AddSlider(nameof(AppSettings.RightElbowBendBias), "Right elbow bend bias", -1.5, 1.5);

        AddHeader("Joint Offsets From Center");
        AddOffsetPair("Chest", nameof(AppSettings.ChestOffsetX), nameof(AppSettings.ChestOffsetY));
        AddOffsetPair("Neck base", nameof(AppSettings.NeckBaseOffsetX), nameof(AppSettings.NeckBaseOffsetY));
        AddOffsetPair("Head anchor", nameof(AppSettings.HeadAnchorOffsetX), nameof(AppSettings.HeadAnchorOffsetY));
        AddOffsetPair("Left shoulder", nameof(AppSettings.LeftShoulderOffsetX), nameof(AppSettings.LeftShoulderOffsetY));
        AddOffsetPair("Right shoulder", nameof(AppSettings.RightShoulderOffsetX), nameof(AppSettings.RightShoulderOffsetY));
        AddOffsetPair("Left elbow", nameof(AppSettings.LeftElbowOffsetX), nameof(AppSettings.LeftElbowOffsetY));
        AddOffsetPair("Right elbow", nameof(AppSettings.RightElbowOffsetX), nameof(AppSettings.RightElbowOffsetY));
        AddOffsetPair("Left wrist", nameof(AppSettings.LeftWristOffsetX), nameof(AppSettings.LeftWristOffsetY));
        AddOffsetPair("Right wrist", nameof(AppSettings.RightWristOffsetX), nameof(AppSettings.RightWristOffsetY));
    }

    private void AddOffsetPair(string label, string xProperty, string yProperty)
    {
        AddSlider(xProperty, $"{label} X offset", -1.2, 1.2);
        AddSlider(yProperty, $"{label} Y offset", -1.2, 1.2);
    }

    private void AddHeader(string text)
    {
        FieldsPanel.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 14, 0, 8)
        });
    }

    private void AddSlider(string propertyName, string label, double min, double max)
    {
        var property = typeof(AppSettings).GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance)
            ?? throw new InvalidOperationException($"Missing setting: {propertyName}");
        var current = Convert.ToDouble(property.GetValue(_settings));

        var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) });

        var labelBlock = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(labelBlock, 0);
        row.Children.Add(labelBlock);

        var slider = new Slider
        {
            Minimum = min,
            Maximum = max,
            Value = current,
            TickFrequency = (max - min) / 20,
            IsSnapToTickEnabled = false,
            Margin = new Thickness(8, 0, 8, 0)
        };
        Grid.SetColumn(slider, 1);
        row.Children.Add(slider);

        var value = new TextBlock { Text = current.ToString("0.###"), VerticalAlignment = VerticalAlignment.Center };
        _valueLabels[propertyName] = value;
        Grid.SetColumn(value, 2);
        row.Children.Add(value);

        slider.ValueChanged += (_, e) =>
        {
            property.SetValue(_settings, e.NewValue);
            value.Text = e.NewValue.ToString("0.###");
        };

        FieldsPanel.Children.Add(row);
    }

    private void Save_OnClick(object sender, RoutedEventArgs e) => _save();

    private void Close_OnClick(object sender, RoutedEventArgs e)
    {
        _save();
        Close();
    }
}
