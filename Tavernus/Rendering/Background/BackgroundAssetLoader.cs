using System.Text.Json;
using Tavernus.Logging;

namespace Tavernus.Rendering.Background;

public sealed class BackgroundAssetLoader
{
    private readonly AppLogger _logger;
    private readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

    public BackgroundAssetLoader(AppLogger logger)
    {
        _logger = logger;
    }

    public IReadOnlyList<BackgroundManifest> LoadAll(string root)
    {
        var backgrounds = new List<BackgroundManifest>();
        if (!Directory.Exists(root))
        {
            _logger.Error($"Background root missing: {root}");
            return backgrounds;
        }

        foreach (var manifestPath in Directory.EnumerateFiles(root, "background.json", SearchOption.AllDirectories))
        {
            try
            {
                var background = JsonSerializer.Deserialize<BackgroundManifest>(File.ReadAllText(manifestPath), _jsonOptions);
                if (background is null)
                {
                    continue;
                }

                background.Folder = Path.GetDirectoryName(manifestPath) ?? root;
                if (!File.Exists(Path.Combine(background.Folder, background.Image)))
                {
                    _logger.Error($"Background files missing: {background.Id}/{background.Image}");
                }

                backgrounds.Add(background);
            }
            catch (Exception ex)
            {
                _logger.Error($"Background manifest invalid: {manifestPath}", ex);
            }
        }

        return backgrounds.OrderBy(b => b.Name).ToList();
    }
}
