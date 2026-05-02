using System.Text.Json;
using Tavernus.Logging;

namespace Tavernus.Rendering.Avatar;

public sealed class AvatarAssetLoader
{
    private readonly AppLogger _logger;
    private readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true, WriteIndented = true };

    public AvatarAssetLoader(AppLogger logger)
    {
        _logger = logger;
    }

    public IReadOnlyList<AvatarManifest> LoadAll(string root)
    {
        var avatars = new List<AvatarManifest>();
        if (!Directory.Exists(root))
        {
            _logger.Error($"Avatar root missing: {root}");
            return avatars;
        }

        foreach (var manifestPath in Directory.EnumerateFiles(root, "avatar.json", SearchOption.AllDirectories))
        {
            try
            {
                var avatar = JsonSerializer.Deserialize<AvatarManifest>(File.ReadAllText(manifestPath), _jsonOptions);
                if (avatar is null)
                {
                    continue;
                }

                avatar.Folder = Path.GetDirectoryName(manifestPath) ?? root;
                Validate(avatar);
                avatars.Add(avatar);
            }
            catch (Exception ex)
            {
                _logger.Error($"Asset manifest invalid: {manifestPath}", ex);
            }
        }

        return avatars.OrderBy(a => a.Name).ToList();
    }

    private void Validate(AvatarManifest avatar)
    {
        var ids = avatar.Bones.Select(b => b.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var bone in avatar.Bones)
        {
            if (!string.IsNullOrWhiteSpace(bone.Parent) && !ids.Contains(bone.Parent))
            {
                _logger.Error($"Bone references missing parent ID: {avatar.Id}/{bone.Id} -> {bone.Parent}");
            }

            if (!File.Exists(Path.Combine(avatar.Folder, bone.Texture)))
            {
                _logger.Error($"Bone texture missing: {avatar.Id}/{bone.Id}: {bone.Texture}");
            }

            if (bone.RotationLimits.Length != 2 || bone.RotationLimits[0] > bone.RotationLimits[1])
            {
                _logger.Error($"Invalid bone rotation limits: {avatar.Id}/{bone.Id}");
            }
        }
    }
}
