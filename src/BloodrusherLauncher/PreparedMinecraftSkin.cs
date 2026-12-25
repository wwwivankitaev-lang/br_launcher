using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace BloodrusherLauncher;

internal enum MinecraftSkinPartKind
{
    Head,
    Body,
    RightArm,
    LeftArm,
    RightLeg,
    LeftLeg
}

internal sealed class PreparedMinecraftFace
{
    public MeshGeometry3D Geometry { get; }
    public Material Material { get; }

    public PreparedMinecraftFace(MeshGeometry3D geometry, Material material)
    {
        Geometry = geometry;
        Material = material;
    }
}

internal sealed class PreparedMinecraftPart
{
    public MinecraftSkinPartKind Kind { get; }
    public Point3D Pivot { get; }
    public IReadOnlyList<PreparedMinecraftFace> Faces { get; }

    public PreparedMinecraftPart(
        MinecraftSkinPartKind kind,
        Point3D pivot,
        IReadOnlyList<PreparedMinecraftFace> faces)
    {
        Kind = kind;
        Pivot = pivot;
        Faces = faces;
    }
}

/// <summary>
/// Immutable, dispatcher-independent geometry and texture data for one Minecraft Java skin.
/// All Freezable resources are frozen before this object can leave the preparation worker.
/// </summary>
internal sealed class PreparedMinecraftSkin
{
    public BitmapSource Skin { get; }
    public string ModelType { get; }
    public IReadOnlyList<PreparedMinecraftPart> Parts { get; }

    private PreparedMinecraftSkin(
        BitmapSource skin,
        string modelType,
        IReadOnlyList<PreparedMinecraftPart> parts)
    {
        Skin = skin;
        ModelType = modelType;
        Parts = parts;
    }

    public static PreparedMinecraftSkin Prepare(
        BitmapSource source,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();

        if (source.PixelWidth != 64 || source.PixelHeight != 64)
            throw new ArgumentException("Minecraft Java skin must be 64×64 pixels.", nameof(source));

        var skin = ConvertToBgra(source);
        var stride = checked(skin.PixelWidth * 4);
        var pixels = new byte[checked(stride * skin.PixelHeight)];
        skin.CopyPixels(pixels, stride, 0);
        var modelType = IsSlim(skin) ? "slim" : "classic";

        var innerBrush = MakeBrush(MakeBaseLayerOpaque(skin));
        var outerBrush = MakeBrush(skin);
        innerBrush.Freeze();
        outerBrush.Freeze();

        var parts = new List<PreparedMinecraftPart>(6);
        var armWidth = modelType == "slim" ? 3 : 4;
        var armOuterWidth = armWidth + 0.5;
        var armCenterOffset = modelType == "slim" ? 0.475 : 0.975;

        parts.Add(AddPart(MinecraftSkinPartKind.Head, 0, 11.975, 0, 8, 8.05, 8.05,
            0, 0, 8, 8, 8, 9, 9, 9, 32, 0,
            innerBrush, outerBrush, pixels, stride, new Point3D(0, 8, 0), cancellationToken));

        parts.Add(AddPart(MinecraftSkinPartKind.Body, 0, 2, 0, 8.05, 12.05, 4.05,
            16, 16, 8, 12, 4, 8.5, 12.5, 4.5, 16, 32,
            innerBrush, outerBrush, pixels, stride, new Point3D(0, 2, 0), cancellationToken));

        parts.Add(AddPart(MinecraftSkinPartKind.RightArm, -5 - armCenterOffset, 2, 0,
            armWidth + 0.05, 12.05, 4.05, 40, 16, armWidth, 12, 4,
            armOuterWidth, 12.5, 4.5, 40, 32,
            innerBrush, outerBrush, pixels, stride, new Point3D(-5, 8, 0), cancellationToken));

        parts.Add(AddPart(MinecraftSkinPartKind.LeftArm, 5 + armCenterOffset, 2, 0,
            armWidth + 0.05, 12.05, 4.05, 32, 48, armWidth, 12, 4,
            armOuterWidth, 12.5, 4.5, 48, 48,
            innerBrush, outerBrush, pixels, stride, new Point3D(5, 8, 0), cancellationToken));

        parts.Add(AddPart(MinecraftSkinPartKind.RightLeg, -1.9, -9.975, -0.1, 4.05, 12.05, 4.05,
            0, 16, 4, 12, 4, 4.5, 12.5, 4.5, 0, 32,
            innerBrush, outerBrush, pixels, stride, new Point3D(-1.9, -4, -0.1), cancellationToken));

        parts.Add(AddPart(MinecraftSkinPartKind.LeftLeg, 1.9, -9.975, -0.1, 4.05, 12.05, 4.05,
            16, 48, 4, 12, 4, 4.5, 12.5, 4.5, 0, 48,
            innerBrush, outerBrush, pixels, stride, new Point3D(1.9, -4, -0.1), cancellationToken));

        cancellationToken.ThrowIfCancellationRequested();
        return new PreparedMinecraftSkin(skin, modelType, parts.AsReadOnly());
    }

    private static PreparedMinecraftPart AddPart(
        MinecraftSkinPartKind kind,
        double x, double y, double z,
        double width, double height, double depth,
        int u, int v, int uvWidth, int uvHeight, int uvDepth,
        double outerWidth, double outerHeight, double outerDepth,
        int outerU, int outerV,
        Brush inner, Brush outer,
        byte[] skinPixels, int skinStride,
        Point3D pivot,
        CancellationToken cancellationToken)
    {
        var faces = new List<PreparedMinecraftFace>(12);
        AddBox(faces, x, y, z, width, height, depth, u, v, uvWidth, uvHeight, uvDepth,
            inner, false, skinPixels, skinStride, cancellationToken);
        AddBox(faces, x, y, z, outerWidth, outerHeight, outerDepth,
            outerU, outerV, uvWidth, uvHeight, uvDepth,
            outer, true, skinPixels, skinStride, cancellationToken);
        return new PreparedMinecraftPart(kind, pivot, faces.AsReadOnly());
    }

    private static void AddBox(
        List<PreparedMinecraftFace> target,
        double cx, double cy, double cz,
        double width, double height, double depth,
        int u, int v, int w, int h, int d,
        Brush brush, bool overlay,
        byte[] skinPixels, int skinStride,
        CancellationToken cancellationToken)
    {
        var x0 = cx - width / 2; var x1 = cx + width / 2;
        var y0 = cy - height / 2; var y1 = cy + height / 2;
        var z0 = cz - depth / 2; var z1 = cz + depth / 2;

        var top = Rect(u + d, v, u + d + w, v + d);
        var bottom = Rect(u + d + w, v, u + d + w * 2, v + d);
        var left = Rect(u, v + d, u + d, v + d + h);
        var front = Rect(u + d, v + d, u + d + w, v + d + h);
        var right = Rect(u + d + w, v + d, u + d + w + d, v + d + h);
        var back = Rect(u + w + d * 2, v + d, u + w * 2 + d * 2, v + d + h);

        AddFace(target, new Point3D(x1,y1,z1), new Point3D(x1,y1,z0), new Point3D(x1,y0,z1), new Point3D(x1,y0,z0), right, brush, skinPixels, skinStride, false, overlay, cancellationToken);
        AddFace(target, new Point3D(x0,y1,z0), new Point3D(x0,y1,z1), new Point3D(x0,y0,z0), new Point3D(x0,y0,z1), left, brush, skinPixels, skinStride, false, overlay, cancellationToken);
        AddFace(target, new Point3D(x0,y1,z0), new Point3D(x1,y1,z0), new Point3D(x0,y1,z1), new Point3D(x1,y1,z1), top, brush, skinPixels, skinStride, false, overlay, cancellationToken);
        AddFace(target, new Point3D(x0,y0,z1), new Point3D(x1,y0,z1), new Point3D(x0,y0,z0), new Point3D(x1,y0,z0), bottom, brush, skinPixels, skinStride, true, overlay, cancellationToken);
        AddFace(target, new Point3D(x0,y1,z1), new Point3D(x1,y1,z1), new Point3D(x0,y0,z1), new Point3D(x1,y0,z1), front, brush, skinPixels, skinStride, false, overlay, cancellationToken);
        AddFace(target, new Point3D(x1,y1,z0), new Point3D(x0,y1,z0), new Point3D(x1,y0,z0), new Point3D(x0,y0,z0), back, brush, skinPixels, skinStride, false, overlay, cancellationToken);
    }

    private static void AddFace(
        List<PreparedMinecraftFace> target,
        Point3D p00, Point3D p10, Point3D p01, Point3D p11,
        (int x1, int y1, int x2, int y2) rect,
        Brush brush,
        byte[] skinPixels, int skinStride,
        bool flipV, bool overlay,
        CancellationToken cancellationToken)
    {
        if (rect.x1 < 0 || rect.y1 < 0 || rect.x2 > 64 || rect.y2 > 64 ||
            rect.x2 <= rect.x1 || rect.y2 <= rect.y1)
            throw new InvalidDataException($"UV face outside 64×64 atlas: {rect}");

        var rows = rect.y2 - rect.y1;
        var columns = rect.x2 - rect.x1;
        var mesh = new MeshGeometry3D();

        for (var row = 0; row < rows; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sourceY = rect.y1 + (flipV ? rows - 1 - row : row);
            var v = (sourceY + 0.5) / 64.0;
            var top = row / (double)rows;
            var bottom = (row + 1) / (double)rows;

            for (var column = 0; column < columns; column++)
            {
                var sourceX = rect.x1 + column;
                if (overlay && skinPixels[sourceY * skinStride + sourceX * 4 + 3] == 0)
                    continue;

                var u = (sourceX + 0.5) / 64.0;
                var left = column / (double)columns;
                var right = (column + 1) / (double)columns;

                var cellTopLeft = InterpolateFacePoint(p00, p10, p01, p11, left, top);
                var cellTopRight = InterpolateFacePoint(p00, p10, p01, p11, right, top);
                var cellBottomLeft = InterpolateFacePoint(p00, p10, p01, p11, left, bottom);
                var cellBottomRight = InterpolateFacePoint(p00, p10, p01, p11, right, bottom);

                var index = mesh.Positions.Count;
                mesh.Positions.Add(cellTopLeft);
                mesh.Positions.Add(cellTopRight);
                mesh.Positions.Add(cellBottomLeft);
                mesh.Positions.Add(cellBottomRight);

                var texelCenter = new Point(u, v);
                mesh.TextureCoordinates.Add(texelCenter);
                mesh.TextureCoordinates.Add(texelCenter);
                mesh.TextureCoordinates.Add(texelCenter);
                mesh.TextureCoordinates.Add(texelCenter);

                mesh.TriangleIndices.Add(index);
                mesh.TriangleIndices.Add(index + 2);
                mesh.TriangleIndices.Add(index + 1);
                mesh.TriangleIndices.Add(index + 2);
                mesh.TriangleIndices.Add(index + 3);
                mesh.TriangleIndices.Add(index + 1);
            }
        }

        if (mesh.Positions.Count == 0)
            return;

        mesh.Freeze();
        var material = new DiffuseMaterial(brush);
        material.Freeze();
        target.Add(new PreparedMinecraftFace(mesh, material));
    }

    private static Point3D InterpolateFacePoint(
        Point3D p00, Point3D p10, Point3D p01, Point3D p11,
        double u, double v)
    {
        var top = new Point3D(
            p00.X + (p10.X - p00.X) * u,
            p00.Y + (p10.Y - p00.Y) * u,
            p00.Z + (p10.Z - p00.Z) * u);
        var bottom = new Point3D(
            p01.X + (p11.X - p01.X) * u,
            p01.Y + (p11.Y - p01.Y) * u,
            p01.Z + (p11.Z - p01.Z) * u);
        return new Point3D(
            top.X + (bottom.X - top.X) * v,
            top.Y + (bottom.Y - top.Y) * v,
            top.Z + (bottom.Z - top.Z) * v);
    }

    private static (int x1, int y1, int x2, int y2) Rect(int x1, int y1, int x2, int y2)
        => (x1, y1, x2, y2);

    private static ImageBrush MakeBrush(BitmapSource bitmap)
        => new(bitmap)
        {
            Stretch = Stretch.Fill,
            TileMode = TileMode.None,
            Viewbox = new Rect(0, 0, 1, 1),
            ViewboxUnits = BrushMappingMode.RelativeToBoundingBox,
            Viewport = new Rect(0, 0, 1, 1),
            ViewportUnits = BrushMappingMode.Absolute,
            AlignmentX = AlignmentX.Left,
            AlignmentY = AlignmentY.Top
        };

    private static BitmapSource ConvertToBgra(BitmapSource source)
    {
        if (source.Format == PixelFormats.Bgra32 && source.IsFrozen)
            return source;

        var converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        converted.Freeze();
        return converted;
    }

    private static BitmapSource MakeBaseLayerOpaque(BitmapSource source)
    {
        var bgra = ConvertToBgra(source);
        var stride = checked(bgra.PixelWidth * 4);
        var pixels = new byte[checked(stride * bgra.PixelHeight)];
        bgra.CopyPixels(pixels, stride, 0);
        for (var i = 3; i < pixels.Length; i += 4)
            pixels[i] = 255;

        var result = new WriteableBitmap(
            bgra.PixelWidth, bgra.PixelHeight, 96, 96, PixelFormats.Bgra32, null);
        result.WritePixels(
            new Int32Rect(0, 0, bgra.PixelWidth, bgra.PixelHeight), pixels, stride, 0);
        result.Freeze();
        return result;
    }

    private static bool IsSlim(BitmapSource bitmap)
    {
        var pixel = new byte[4];
        bitmap.CopyPixels(new Int32Rect(54, 20, 1, 1), pixel, 4, 0);
        return pixel[3] == 0;
    }
}
