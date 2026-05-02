using Tavernus.Rendering.Avatar;
using Tavernus.Settings;

namespace Tavernus.Tracking.Mapping;

public interface IAvatarTrackingMapper
{
    AvatarPose Map(TrackingState trackingState, AvatarManifest avatar, AppSettings settings);
}
