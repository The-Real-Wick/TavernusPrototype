using System.Windows.Media.Imaging;

namespace Tavernus.Camera;

public sealed record CameraFrame(BitmapSource Bitmap, DateTimeOffset CapturedAt);
