using System.Globalization;
using System.IO.Compression;
using System.Windows;
using System.Windows.Media;
using Tavernus.Settings;
using Tavernus.Tracking;

namespace Tavernus.Rendering.Avatar;

public sealed class AttachedObjModelRenderer
{
    private const int MaxRenderedFaces = 5200;
    private const double ObjUpperBodyBottomY = 72.0;
    private readonly object _loadLock = new();
    private AttachedModel? _model;
    private bool _loadAttempted;

    public void Draw(
        DrawingContext dc,
        IReadOnlyDictionary<string, UpperBodyJointDetection> joints,
        double shoulderWidth,
        double headWidth,
        AppSettings settings,
        int width,
        int height)
    {
        var model = GetModel();
        if (model is null || model.RenderFaces.Length == 0)
        {
            DrawLoadWarning(dc, width);
            return;
        }

        if (!TryPoint(joints, "chest_center", width, height, out var chest) ||
            !TryPoint(joints, "head_anchor", width, height, out var head))
        {
            return;
        }

        var pelvis = TryPoint(joints, "pelvis_center", width, height, out var foundPelvis)
            ? foundPelvis
            : chest + new Vector(0, shoulderWidth * 1.35);
        var topY = head.Y - headWidth * 0.75;
        var bottomY = pelvis.Y + shoulderWidth * 0.26;
        var targetHeight = Math.Clamp(bottomY - topY, height * 0.20, height * 0.92);
        var sourceHeight = Math.Max(1, model.MaxY - model.MinY);
        var scale = targetHeight / sourceHeight * Math.Clamp(settings.AvatarScale, 0.55, 2.0);
        var targetCenterX = chest.X + settings.AvatarHorizontalPosition;
        var targetTopY = topY + settings.AvatarVerticalPosition;
        var shoulderAngle = EstimateShoulderAngle(joints, width, height);
        var origin = new Point(targetCenterX, targetTopY + (model.MaxY - model.ChestApproxY) * scale);

        dc.PushTransform(new RotateTransform(shoulderAngle, origin.X, origin.Y));
        foreach (var face in model.RenderFaces)
        {
            var p0 = Project(model.Vertices[face.A], model, targetCenterX, targetTopY, scale);
            var p1 = Project(model.Vertices[face.B], model, targetCenterX, targetTopY, scale);
            var p2 = Project(model.Vertices[face.C], model, targetCenterX, targetTopY, scale);
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(p0, true, true);
                ctx.LineTo(p1, true, false);
                ctx.LineTo(p2, true, false);
            }

            geometry.Freeze();
            dc.DrawGeometry(FaceBrush(face.DepthShade), null, geometry);
        }

        dc.Pop();
    }

    private AttachedModel? GetModel()
    {
        if (_loadAttempted)
        {
            return _model;
        }

        lock (_loadLock)
        {
            if (_loadAttempted)
            {
                return _model;
            }

            _loadAttempted = true;
            var fbxPath = ResolveAssetPath("SampleAssets", "Models", "Peggy", "Peggy.fbx");
            if (File.Exists(fbxPath))
            {
                _model = LoadFbx(fbxPath);
                return _model;
            }

            var objPath = ResolveAssetPath("SampleAssets", "Models", "AttachedModel", "obj.obj");
            _model = File.Exists(objPath) ? LoadObj(objPath) : null;
            return _model;
        }
    }

    private static string ResolveAssetPath(params string[] parts)
    {
        var outputPath = Path.Combine([AppContext.BaseDirectory, .. parts]);
        return File.Exists(outputPath)
            ? outputPath
            : Path.GetFullPath(Path.Combine([AppContext.BaseDirectory, "..", "..", "..", .. parts]));
    }

    private static AttachedModel LoadObj(string path)
    {
        var vertices = new List<Vector3D>();
        var faces = new List<ModelFace>();
        foreach (var rawLine in File.ReadLines(path))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            if (line.StartsWith("v ", StringComparison.Ordinal))
            {
                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 4 &&
                    TryDouble(parts[1], out var x) &&
                    TryDouble(parts[2], out var y) &&
                    TryDouble(parts[3], out var z))
                {
                    vertices.Add(new Vector3D(x, y, z));
                }

                continue;
            }

            if (!line.StartsWith("f ", StringComparison.Ordinal))
            {
                continue;
            }

            var indices = line
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Skip(1)
                .Select(ParseObjIndex)
                .Where(index => index > 0)
                .Select(index => index - 1)
                .ToArray();

            for (var i = 1; i + 1 < indices.Length; i++)
            {
                if (indices[0] < vertices.Count &&
                    indices[i] < vertices.Count &&
                    indices[i + 1] < vertices.Count &&
                    vertices[indices[0]].Y >= ObjUpperBodyBottomY &&
                    vertices[indices[i]].Y >= ObjUpperBodyBottomY &&
                    vertices[indices[i + 1]].Y >= ObjUpperBodyBottomY)
                {
                    faces.Add(CreateFace(vertices, indices[0], indices[i], indices[i + 1]));
                }
            }
        }

        return BuildModel(vertices, faces);
    }

    private static AttachedModel LoadFbx(string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream);
        var magic = new string(reader.ReadChars(21));
        if (!magic.StartsWith("Kaydara FBX Binary", StringComparison.Ordinal))
        {
            return AttachedModel.Empty;
        }

        reader.ReadBytes(2);
        var version = reader.ReadInt32();
        var geometries = new List<FbxGeometry>();
        ScanFbxTree(reader, version, stream.Length, geometries);

        var vertices = new List<Vector3D>();
        var faces = new List<ModelFace>();
        foreach (var geometry in geometries)
        {
            var vertexBase = vertices.Count;
            for (var i = 0; i + 2 < geometry.Vertices.Length; i += 3)
            {
                vertices.Add(new Vector3D(geometry.Vertices[i], geometry.Vertices[i + 1], geometry.Vertices[i + 2]));
            }

            var polygon = new List<int>();
            foreach (var rawIndex in geometry.PolygonVertexIndices)
            {
                var localIndex = rawIndex < 0 ? -rawIndex - 1 : rawIndex;
                polygon.Add(vertexBase + localIndex);
                if (rawIndex >= 0)
                {
                    continue;
                }

                for (var i = 1; i + 1 < polygon.Count; i++)
                {
                    if (polygon[0] < vertices.Count && polygon[i] < vertices.Count && polygon[i + 1] < vertices.Count)
                    {
                        faces.Add(CreateFace(vertices, polygon[0], polygon[i], polygon[i + 1]));
                    }
                }

                polygon.Clear();
            }
        }

        return BuildModel(vertices, faces);
    }

    private static FbxNodeInfo? ReadFbxNode(BinaryReader reader, int version)
    {
        var endOffset = version >= 7500 ? reader.ReadInt64() : reader.ReadUInt32();
        var propertyCount = version >= 7500 ? reader.ReadInt64() : reader.ReadUInt32();
        var propertyListLength = version >= 7500 ? reader.ReadInt64() : reader.ReadUInt32();
        var nameLength = reader.ReadByte();
        if (endOffset == 0 && propertyCount == 0 && propertyListLength == 0 && nameLength == 0)
        {
            return null;
        }

        var name = new string(reader.ReadChars(nameLength));
        var properties = new object?[propertyCount];
        for (var i = 0L; i < propertyCount; i++)
        {
            properties[i] = ReadFbxProperty(reader);
        }

        _ = propertyListLength;
        return new FbxNodeInfo(name, endOffset, properties);
    }

    private static void ScanFbxTree(BinaryReader reader, int version, long endOffset, List<FbxGeometry> geometries)
    {
        while (reader.BaseStream.Position < endOffset)
        {
            var node = ReadFbxNode(reader, version);
            if (node is null)
            {
                break;
            }

            if (node.Name.Equals("Geometry", StringComparison.OrdinalIgnoreCase))
            {
                var geometry = new FbxGeometry();
                ReadFbxChildren(reader, version, node.EndOffset, geometry);
                if (geometry.Vertices.Length > 0 && geometry.PolygonVertexIndices.Length > 0)
                {
                    geometries.Add(geometry);
                }
            }
            else
            {
                ScanFbxTree(reader, version, node.EndOffset, geometries);
            }

            reader.BaseStream.Position = node.EndOffset;
        }
    }

    private static void ReadFbxChildren(BinaryReader reader, int version, long endOffset, FbxGeometry geometry)
    {
        while (reader.BaseStream.Position < endOffset)
        {
            var node = ReadFbxNode(reader, version);
            if (node is null)
            {
                break;
            }

            if (node.Name.Equals("Vertices", StringComparison.OrdinalIgnoreCase))
            {
                geometry.Vertices = node.Properties.OfType<double[]>().FirstOrDefault() ?? [];
            }
            else if (node.Name.Equals("PolygonVertexIndex", StringComparison.OrdinalIgnoreCase))
            {
                geometry.PolygonVertexIndices = node.Properties.OfType<int[]>().FirstOrDefault() ?? [];
            }
            else
            {
                ReadFbxChildren(reader, version, node.EndOffset, geometry);
            }

            reader.BaseStream.Position = node.EndOffset;
        }
    }

    private static T[] ReadFbxArray<T>(BinaryReader reader, Func<byte[], T[]> decode)
    {
        var length = reader.ReadInt32();
        var encoding = reader.ReadInt32();
        var byteLength = reader.ReadInt32();
        var bytes = reader.ReadBytes(byteLength);
        if (encoding == 1)
        {
            using var source = new MemoryStream(bytes);
            using var zlib = new ZLibStream(source, CompressionMode.Decompress);
            using var output = new MemoryStream();
            zlib.CopyTo(output);
            bytes = output.ToArray();
        }

        return decode(bytes).Take(length).ToArray();
    }

    private static object? ReadFbxProperty(BinaryReader reader)
    {
        var type = reader.ReadChar();
        switch (type)
        {
            case 'Y':
                return reader.ReadInt16();
            case 'C':
                return reader.ReadByte() != 0;
            case 'I':
                return reader.ReadInt32();
            case 'F':
                return reader.ReadSingle();
            case 'D':
                return reader.ReadDouble();
            case 'L':
                return reader.ReadInt64();
            case 'R':
            case 'S':
            {
                var length = reader.ReadInt32();
                var bytes = reader.ReadBytes(length);
                return type == 'S' ? System.Text.Encoding.UTF8.GetString(bytes) : bytes;
            }
            case 'd':
                return ReadFbxArray(reader, ReadDoubles);
            case 'f':
                return ReadFbxArray(reader, bytes => ReadFloats(bytes).Select(value => (double)value).ToArray());
            case 'i':
                return ReadFbxArray(reader, ReadInts);
            case 'b':
            case 'c':
            case 'l':
            default:
            {
                _ = reader.ReadInt32();
                _ = reader.ReadInt32();
                var byteLength = reader.ReadInt32();
                reader.BaseStream.Position += byteLength;
                return null;
            }
        }
    }

    private static void DrawLoadWarning(DrawingContext dc, int width)
    {
        var text = new FormattedText(
            "Peggy FBX mesh did not load",
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface("Segoe UI"),
            14,
            Brushes.Black,
            1.0);
        var rect = new Rect(18, 18, text.Width + 18, text.Height + 12);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(220, 255, 235, 170)), new Pen(Brushes.Black, 1), rect, 4, 4);
        dc.DrawText(text, new Point(rect.X + 9, rect.Y + 6));

        _ = width;
    }
    private static AttachedModel BuildModel(List<Vector3D> vertices, List<ModelFace> faces)
    {
        if (vertices.Count == 0 || faces.Count == 0)
        {
            return AttachedModel.Empty;
        }

        var usedVertexIndices = faces.SelectMany(face => new[] { face.A, face.B, face.C }).Distinct().ToArray();
        var usedVertices = usedVertexIndices.Select(index => vertices[index]).ToArray();
        var minX = usedVertices.Min(v => v.X);
        var maxX = usedVertices.Max(v => v.X);
        var minY = usedVertices.Min(v => v.Y);
        var maxY = usedVertices.Max(v => v.Y);
        var minZ = usedVertices.Min(v => v.Z);
        var maxZ = usedVertices.Max(v => v.Z);
        var upperBodyCutoffY = minY + (maxY - minY) * 0.34;
        faces = faces
            .Where(face => (vertices[face.A].Y + vertices[face.B].Y + vertices[face.C].Y) / 3.0 >= upperBodyCutoffY)
            .ToList();
        if (faces.Count == 0)
        {
            return AttachedModel.Empty;
        }

        usedVertexIndices = faces.SelectMany(face => new[] { face.A, face.B, face.C }).Distinct().ToArray();
        usedVertices = usedVertexIndices.Select(index => vertices[index]).ToArray();
        minX = usedVertices.Min(v => v.X);
        maxX = usedVertices.Max(v => v.X);
        minY = usedVertices.Min(v => v.Y);
        maxY = usedVertices.Max(v => v.Y);
        minZ = usedVertices.Min(v => v.Z);
        maxZ = usedVertices.Max(v => v.Z);
        var stride = Math.Max(1, faces.Count / MaxRenderedFaces);
        var renderFaces = faces
            .Where((_, index) => index % stride == 0)
            .OrderBy(face => face.AverageZ)
            .ToArray();

        return new AttachedModel(
            vertices.ToArray(),
            renderFaces,
            minX,
            maxX,
            minY,
            maxY,
            minZ,
            maxZ,
            minY + (maxY - minY) * 0.58);
    }

    private static ModelFace CreateFace(IReadOnlyList<Vector3D> vertices, int a, int b, int c)
    {
        var va = vertices[a];
        var vb = vertices[b];
        var vc = vertices[c];
        var normal = Cross(vb - va, vc - va);
        var shade = Math.Clamp(0.36 + Math.Abs(normal.Z) * 0.018, 0.22, 0.72);
        return new ModelFace(a, b, c, (va.Z + vb.Z + vc.Z) / 3.0, shade);
    }

    private static Point Project(Vector3D vertex, AttachedModel model, double targetCenterX, double targetTopY, double scale)
    {
        var x = targetCenterX + (vertex.X - model.CenterX) * scale;
        var y = targetTopY + (model.MaxY - vertex.Y) * scale;
        return new Point(x, y);
    }

    private static Brush FaceBrush(double shade)
    {
        var alpha = (byte)Math.Clamp(38 + shade * 92, 44, 118);
        var color = Color.FromArgb(alpha, (byte)(120 + shade * 70), (byte)(132 + shade * 62), (byte)(148 + shade * 48));
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static double EstimateShoulderAngle(IReadOnlyDictionary<string, UpperBodyJointDetection> joints, int width, int height)
    {
        if (!TryPoint(joints, "left_shoulder", width, height, out var left) ||
            !TryPoint(joints, "right_shoulder", width, height, out var right))
        {
            return 0;
        }

        return Math.Atan2(right.Y - left.Y, right.X - left.X) * 180 / Math.PI;
    }

    private static bool TryPoint(IReadOnlyDictionary<string, UpperBodyJointDetection> joints, string jointId, int width, int height, out Point point)
    {
        if (joints.TryGetValue(jointId, out var joint) && joint.Confidence > 0.05)
        {
            point = new Point(joint.X * width, joint.Y * height);
            return true;
        }

        point = default;
        return false;
    }

    private static int ParseObjIndex(string token)
    {
        var slash = token.IndexOf('/');
        var indexText = slash >= 0 ? token[..slash] : token;
        return int.TryParse(indexText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) ? index : 0;
    }

    private static bool TryDouble(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    private static double[] ReadDoubles(byte[] bytes)
    {
        var values = new double[bytes.Length / sizeof(double)];
        Buffer.BlockCopy(bytes, 0, values, 0, values.Length * sizeof(double));
        return values;
    }

    private static float[] ReadFloats(byte[] bytes)
    {
        var values = new float[bytes.Length / sizeof(float)];
        Buffer.BlockCopy(bytes, 0, values, 0, values.Length * sizeof(float));
        return values;
    }

    private static int[] ReadInts(byte[] bytes)
    {
        var values = new int[bytes.Length / sizeof(int)];
        Buffer.BlockCopy(bytes, 0, values, 0, values.Length * sizeof(int));
        return values;
    }

    private static Vector3D Cross(Vector3D a, Vector3D b) =>
        new(
            a.Y * b.Z - a.Z * b.Y,
            a.Z * b.X - a.X * b.Z,
            a.X * b.Y - a.Y * b.X);

    private sealed record AttachedModel(
        Vector3D[] Vertices,
        ModelFace[] RenderFaces,
        double MinX,
        double MaxX,
        double MinY,
        double MaxY,
        double MinZ,
        double MaxZ,
        double ChestApproxY)
    {
        public static AttachedModel Empty { get; } = new([], [], 0, 0, 0, 0, 0, 0, 0);
        public double CenterX => (MinX + MaxX) / 2.0;
    }

    private readonly record struct ModelFace(int A, int B, int C, double AverageZ, double DepthShade);
    private sealed record FbxNodeInfo(string Name, long EndOffset, object?[] Properties);

    private sealed class FbxGeometry
    {
        public double[] Vertices { get; set; } = [];
        public int[] PolygonVertexIndices { get; set; } = [];
    }

    private readonly record struct Vector3D(double X, double Y, double Z)
    {
        public static Vector3D operator -(Vector3D a, Vector3D b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    }
}
