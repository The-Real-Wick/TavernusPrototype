using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.IO.Path;
using Tavernus.Camera;
using Tavernus.Logging;
using Tavernus.Rendering.Avatar;
using Tavernus.Rendering.Background;
using Tavernus.Settings;
using Tavernus.Tracking.Mapping;
using Tavernus.Tracking.Providers;
using Tavernus.Tracking;
using Tavernus.Tracking.UpperBody;
using Tavernus.UI;
using Tavernus.VirtualCamera;

namespace Tavernus;

public partial class MainWindow : Window
{
    private readonly AppLogger _logger = new();
    private readonly DispatcherTimer _renderTimer = new();
    private readonly Stopwatch _fpsStopwatch = Stopwatch.StartNew();
    private readonly WebcamCameraSource _cameraSource;
    private readonly WebcamFaceTrackingProvider _trackingProvider;
    private readonly AvatarTrackingMapper _trackingMapper = new();
    private readonly AvatarRenderer _avatarRenderer = new();
    private readonly SettingsStore _settingsStore;
    private readonly IVirtualCameraOutput _virtualCameraOutput;
    private AppSettings _settings;
    private IReadOnlyList<CameraDeviceInfo> _cameras = [];
    private IReadOnlyList<AvatarManifest> _avatars = [];
    private IReadOnlyList<BackgroundManifest> _backgrounds = [];
    private AvatarManifest? _selectedAvatar;
    private BackgroundManifest? _selectedBackground;
    private int _frames;
    private bool _isInitializing;
    private PoseTuningWindow? _poseTuningWindow;

    public MainWindow()
    {
        InitializeComponent();
        _cameraSource = new WebcamCameraSource(_logger);
        _trackingProvider = new WebcamFaceTrackingProvider(_logger);
        _settingsStore = new SettingsStore(_logger);
        _settings = _settingsStore.Load();
        _virtualCameraOutput = new WindowsVirtualCameraOutput(_logger);
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _isInitializing = true;
        ApplySettingsToUi();
        _virtualCameraOutput.Initialize();
        _trackingProvider.Initialize();

        var basePath = AppContext.BaseDirectory;
        var samplePath = FindSampleAssetsRoot(basePath);
        _avatars = new AvatarAssetLoader(_logger).LoadAll(Path.Combine(samplePath, "Avatars"));
        _backgrounds = new BackgroundAssetLoader(_logger).LoadAll(Path.Combine(samplePath, "Backgrounds"));
        _cameras = _cameraSource.ListDevices();

        CameraComboBox.ItemsSource = _cameras;
        AvatarComboBox.ItemsSource = _avatars;
        BackgroundComboBox.ItemsSource = _backgrounds;

        CameraComboBox.SelectedItem = _cameras.FirstOrDefault(c => c.Name == _settings.LastSelectedWebcam) ?? _cameras.FirstOrDefault();
        AvatarComboBox.SelectedItem = _avatars.FirstOrDefault(a => a.Id == _settings.LastSelectedAvatar) ?? _avatars.FirstOrDefault();
        BackgroundComboBox.SelectedItem = _backgrounds.FirstOrDefault(b => b.Id == _settings.LastSelectedBackground) ?? _backgrounds.FirstOrDefault();
        _isInitializing = false;

        _renderTimer.Interval = TimeSpan.FromMilliseconds(1000.0 / Math.Max(1, _settings.Fps));
        _renderTimer.Tick += RenderTimer_OnTick;
        _renderTimer.Start();
        StatusText.Text = "Ready. Tavernus will start the selected real webcam automatically when available. Mock-safe tracking still animates the avatar if camera capture fails.";
        CameraStatusText.Text = _cameras.Count == 0 ? "No webcam found." : $"{_cameras.Count} camera option(s) found.";
        VirtualCameraStatusText.Text = _virtualCameraOutput.GetStatus();

        if (CameraComboBox.SelectedItem is CameraDeviceInfo device)
        {
            Dispatcher.BeginInvoke(() => StartCamera(device), DispatcherPriority.Background);
        }
    }

    private static string FindSampleAssetsRoot(string basePath)
    {
        var current = new DirectoryInfo(basePath);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "SampleAssets");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        return Path.Combine(basePath, "SampleAssets");
    }

    private void RenderTimer_OnTick(object? sender, EventArgs e)
    {
        if (_selectedAvatar is null || _selectedBackground is null)
        {
            return;
        }

        var frame = _cameraSource.GetLatestFrame();
        if (frame is not null)
        {
            WebcamPreviewImage.Source = frame.Bitmap;
            WebcamPlaceholderText.Visibility = Visibility.Collapsed;
        }
        else
        {
            WebcamPlaceholderText.Visibility = Visibility.Visible;
        }

        var tracking = _trackingProvider.GetLatestTrackingState();
        DrawCameraDebugOverlay(tracking);
        var pose = _trackingMapper.Map(tracking, _selectedAvatar, _settings);
        var (width, height) = ParseResolution(_settings.OutputResolution);
        if (_settings.LowPerformanceMode)
        {
            width = 854;
            height = 480;
        }

        var rendered = _cameraSource.IsRunning
            ? _avatarRenderer.RenderCameraSkeleton(_selectedBackground, tracking, _settings, width, height)
            : _avatarRenderer.Render(_selectedAvatar, _selectedBackground, pose, _settings, width, height);
        MainPreviewImage.Source = rendered;
        _virtualCameraOutput.SubmitFrame(rendered);

        TrackingStatusText.Text = tracking.FaceDetected ? $"Tracking: active ({tracking.Confidence:P0})" : "Tracking: face not detected";
        CameraStatusText.Text = _cameraSource.Status;
        VirtualCameraStatusText.Text = _virtualCameraOutput.GetStatus();
        CountFps();
    }

    private void CountFps()
    {
        _frames++;
        if (_fpsStopwatch.ElapsedMilliseconds < 1000)
        {
            return;
        }

        FpsText.Text = $"{_frames} FPS";
        _frames = 0;
        _fpsStopwatch.Restart();
    }

    private void StartCamera_OnClick(object sender, RoutedEventArgs e)
    {
        if (CameraComboBox.SelectedItem is not CameraDeviceInfo device)
        {
            StatusText.Text = "No webcam found.";
            return;
        }

        StartCamera(device);
    }

    private void StopCamera_OnClick(object sender, RoutedEventArgs e)
    {
        _trackingProvider.StopTracking();
        _cameraSource.Stop();
        StatusText.Text = "Camera stopped cleanly.";
    }

    private void StartVirtualCamera_OnClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var (width, height) = ParseResolution(_settings.OutputResolution);
            _virtualCameraOutput.Start(width, height, _settings.Fps);
            StatusText.Text = "Virtual camera output started. In Discord/OBS, select OBS Virtual Camera or UnityCapture, depending on your installed backend.";
        }
        catch (Exception ex)
        {
            _logger.Error("Virtual camera failed to start.", ex);
            StatusText.Text = ex.Message;
        }
    }

    private void StopVirtualCamera_OnClick(object sender, RoutedEventArgs e)
    {
        _virtualCameraOutput.Stop();
        StatusText.Text = "Virtual camera stopped cleanly.";
    }

    private void CameraComboBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CameraComboBox.SelectedItem is CameraDeviceInfo device)
        {
            _settings.LastSelectedWebcam = device.Name;
            SaveSettings();
            if (IsLoaded && !_isInitializing)
            {
                StartCamera(device);
            }
        }
    }

    private void AvatarComboBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedAvatar = AvatarComboBox.SelectedItem as AvatarManifest;
        if (_selectedAvatar is not null)
        {
            _settings.LastSelectedAvatar = _selectedAvatar.Id;
            SaveSettings();
        }
    }

    private void BackgroundComboBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedBackground = BackgroundComboBox.SelectedItem as BackgroundManifest;
        if (_selectedBackground is not null)
        {
            _settings.LastSelectedBackground = _selectedBackground.Id;
            SaveSettings();
        }
    }

    private void Settings_OnChanged(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        PullSettingsFromUi();
        _renderTimer.Interval = TimeSpan.FromMilliseconds(1000.0 / Math.Max(1, _settings.Fps));
        SaveSettings();
    }

    private void ResetCalibration_OnClick(object sender, RoutedEventArgs e)
    {
        AvatarScaleSlider.Value = 1;
        AvatarVerticalSlider.Value = 0;
        AvatarHorizontalSlider.Value = 0;
        ShoulderWidthScaleSlider.Value = 1;
        ArmLengthScaleSlider.Value = 1;
        NeckLengthScaleSlider.Value = 1;
        PullSettingsFromUi();
        SaveSettings();
    }

    private void ResetLimbPose_OnClick(object sender, RoutedEventArgs e)
    {
        LimbRotationSlider.Value = -15;
        PullSettingsFromUi();
        SaveSettings();
    }

    private void OpenPoseTuning_OnClick(object sender, RoutedEventArgs e)
    {
        if (_poseTuningWindow is { IsVisible: true })
        {
            _poseTuningWindow.Activate();
            return;
        }

        _poseTuningWindow = new PoseTuningWindow(_settings, _settingsStore.SettingsPath, SaveSettings)
        {
            Owner = this
        };
        _poseTuningWindow.Show();
    }

    private void ApplySettingsToUi()
    {
        SelectComboContent(ResolutionComboBox, _settings.OutputResolution);
        SelectComboContent(FpsComboBox, $"{_settings.Fps} FPS");
        MirrorOutputCheckBox.IsChecked = _settings.MirrorOutput;
        MirrorPreviewCheckBox.IsChecked = _settings.MirrorPreview;
        TrackingSmoothingSlider.Value = _settings.TrackingSmoothing;
        AvatarScaleSlider.Value = _settings.AvatarScale;
        AvatarVerticalSlider.Value = _settings.AvatarVerticalPosition;
        AvatarHorizontalSlider.Value = _settings.AvatarHorizontalPosition;
        LowPerformanceCheckBox.IsChecked = _settings.LowPerformanceMode;
        SkeletonOverlayCheckBox.IsChecked = _settings.ShowSkeletonDebugOverlay;
        LimbOutlineCheckBox.IsChecked = _settings.ShowLimbOutlines;
        BonePivotsCheckBox.IsChecked = _settings.ShowBonePivots;
        DebugLabelsCheckBox.IsChecked = _settings.ShowDebugLabels;
        CameraTrackingDebugCheckBox.IsChecked = _settings.ShowCameraTrackingDebug;
        DirectCameraRigCheckBox.IsChecked = _settings.UseDirectCameraRig;
        UseBoneTexturesCheckBox.IsChecked = _settings.UseBoneTextures;
        MockLimbAnimationCheckBox.IsChecked = _settings.MockLimbAnimation;
        LimbRotationSlider.Value = _settings.DebugLimbRotation;
        ShoulderWidthScaleSlider.Value = _settings.ShoulderWidthScale;
        ArmLengthScaleSlider.Value = _settings.ArmLengthScale;
        NeckLengthScaleSlider.Value = _settings.NeckLengthScale;
    }

    private void PullSettingsFromUi()
    {
        _settings.OutputResolution = (ResolutionComboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "1280x720";
        _settings.Fps = ((FpsComboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "30 FPS").StartsWith("60") ? 60 : 30;
        _settings.MirrorOutput = MirrorOutputCheckBox.IsChecked == true;
        _settings.MirrorPreview = MirrorPreviewCheckBox.IsChecked == true;
        _settings.TrackingSmoothing = TrackingSmoothingSlider.Value;
        _settings.AvatarScale = AvatarScaleSlider.Value;
        _settings.AvatarVerticalPosition = AvatarVerticalSlider.Value;
        _settings.AvatarHorizontalPosition = AvatarHorizontalSlider.Value;
        _settings.LowPerformanceMode = LowPerformanceCheckBox.IsChecked == true;
        _settings.ShowSkeletonDebugOverlay = SkeletonOverlayCheckBox.IsChecked == true;
        _settings.ShowLimbOutlines = LimbOutlineCheckBox.IsChecked == true;
        _settings.ShowBonePivots = BonePivotsCheckBox.IsChecked == true;
        _settings.ShowDebugLabels = DebugLabelsCheckBox.IsChecked == true;
        _settings.ShowCameraTrackingDebug = CameraTrackingDebugCheckBox.IsChecked == true;
        _settings.UseDirectCameraRig = DirectCameraRigCheckBox.IsChecked == true;
        _settings.UseBoneTextures = UseBoneTexturesCheckBox.IsChecked == true;
        _settings.MockLimbAnimation = MockLimbAnimationCheckBox.IsChecked == true;
        _settings.DebugLimbRotation = LimbRotationSlider.Value;
        _settings.ShoulderWidthScale = ShoulderWidthScaleSlider.Value;
        _settings.ArmLengthScale = ArmLengthScaleSlider.Value;
        _settings.NeckLengthScale = NeckLengthScaleSlider.Value;
    }

    private void StartCamera(CameraDeviceInfo device)
    {
        var (width, height) = ParseResolution(_settings.OutputResolution);
        _cameraSource.Start(device, width, height, _settings.Fps);
        _trackingProvider.StartTracking(_cameraSource);
        _settings.LastSelectedWebcam = device.Name;
        SaveSettings();
        StatusText.Text = _cameraSource.Status;
        CameraStatusText.Text = _cameraSource.Status;
    }

    private void SaveSettings() => _settingsStore.Save(_settings);

    private void DrawCameraDebugOverlay(TrackingState tracking)
    {
        WebcamDebugCanvas.Children.Clear();
        if (!_settings.ShowCameraTrackingDebug || tracking.CameraSpaceJoints.Count == 0)
        {
            return;
        }

        var width = WebcamDebugCanvas.ActualWidth;
        var height = WebcamDebugCanvas.ActualHeight;
        if (width <= 1 || height <= 1)
        {
            return;
        }

        foreach (var connection in CameraSkeletonGraph.Connections)
        {
            if (tracking.CameraSpaceJoints.TryGetValue(connection.ParentJoint, out var parent) &&
                tracking.CameraSpaceJoints.TryGetValue(connection.ChildJoint, out var child))
            {
                AddCameraLine(parent, child, width, height);
                AddCameraBoneLabel(connection.ParentJoint, connection.ChildJoint, parent, child, width, height);
            }
        }

        foreach (var joint in tracking.CameraSpaceJoints)
        {
            AddCameraJoint(joint.Key, joint.Value, width, height);
        }
    }

    private void AddCameraLine(UpperBodyJointDetection parent, UpperBodyJointDetection child, double width, double height)
    {
        var line = new Line
        {
            X1 = parent.X * width,
            Y1 = parent.Y * height,
            X2 = child.X * width,
            Y2 = child.Y * height,
            Stroke = Brushes.DeepSkyBlue,
            StrokeThickness = 2,
            Opacity = Math.Clamp(Math.Min(parent.Confidence, child.Confidence), 0.25, 1)
        };
        WebcamDebugCanvas.Children.Add(line);
    }

    private void AddCameraJoint(string name, UpperBodyJointDetection joint, double width, double height)
    {
        var x = joint.X * width;
        var y = joint.Y * height;
        var dot = new Ellipse
        {
            Width = 8,
            Height = 8,
            Fill = joint.Confidence >= 0.55 ? Brushes.Lime : Brushes.OrangeRed,
            Stroke = Brushes.Black,
            StrokeThickness = 1
        };
        Canvas.SetLeft(dot, x - 4);
        Canvas.SetTop(dot, y - 4);
        WebcamDebugCanvas.Children.Add(dot);
        AddCameraText($"{name} {joint.Confidence:0.00}", x + 10, y - 10, Brushes.Black, Brushes.LightYellow);
    }

    private void AddCameraBoneLabel(string parentName, string childName, UpperBodyJointDetection parent, UpperBodyJointDetection child, double width, double height)
    {
        var x = (parent.X + child.X) * width / 2;
        var y = (parent.Y + child.Y) * height / 2;
        var labelX = x + (parentName.StartsWith("left", StringComparison.OrdinalIgnoreCase) ? -112 : 18);
        var labelY = y + (childName.Contains("wrist", StringComparison.OrdinalIgnoreCase) ? 18 : -28);
        var leader = new Line
        {
            X1 = x,
            Y1 = y,
            X2 = labelX,
            Y2 = labelY + 8,
            Stroke = Brushes.Black,
            StrokeThickness = 1
        };
        WebcamDebugCanvas.Children.Add(leader);
        AddCameraText($"{parentName}->{childName}", labelX, labelY, Brushes.Black, Brushes.White);
    }

    private void AddCameraText(string text, double x, double y, Brush foreground, Brush background)
    {
        var border = new Border
        {
            Background = background,
            BorderBrush = Brushes.Black,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(3, 1, 3, 1),
            Child = new TextBlock
            {
                Text = text,
                FontSize = 10,
                Foreground = foreground
            }
        };
        Canvas.SetLeft(border, Math.Clamp(x, 0, Math.Max(0, WebcamDebugCanvas.ActualWidth - 130)));
        Canvas.SetTop(border, Math.Clamp(y, 0, Math.Max(0, WebcamDebugCanvas.ActualHeight - 18)));
        WebcamDebugCanvas.Children.Add(border);
    }

    private static void SelectComboContent(ComboBox comboBox, string content)
    {
        foreach (var item in comboBox.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(item.Content?.ToString(), content, StringComparison.OrdinalIgnoreCase))
            {
                comboBox.SelectedItem = item;
                return;
            }
        }
    }

    private static (int Width, int Height) ParseResolution(string resolution)
    {
        var parts = resolution.Split('x', StringSplitOptions.TrimEntries);
        return parts.Length == 2 && int.TryParse(parts[0], out var w) && int.TryParse(parts[1], out var h)
            ? (w, h)
            : (1280, 720);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        SaveSettings();
        _poseTuningWindow?.Close();
        _renderTimer.Stop();
        _trackingProvider.Dispose();
        _cameraSource.Dispose();
        _virtualCameraOutput.Dispose();
    }
}
