using System.Windows;
using System.Windows.Media;

namespace Tavernus.Rendering.Avatar.Bones;

public static class BoneMeshGenerator
{
    public static StreamGeometry CreateTaperedQuad(double length, double width)
    {
        var topWidth = width * 0.75;
        var geometry = new StreamGeometry();
        using var ctx = geometry.Open();
        ctx.BeginFigure(new Point(-width / 2, 0), true, true);
        ctx.LineTo(new Point(width / 2, 0), true, false);
        ctx.LineTo(new Point(topWidth / 2, -length), true, false);
        ctx.LineTo(new Point(-topWidth / 2, -length), true, false);
        geometry.Freeze();
        return geometry;
    }
}
