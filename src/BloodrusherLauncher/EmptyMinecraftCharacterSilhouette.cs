using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace BloodrusherLauncher;

/// <summary>
/// A reusable, skin-free Minecraft player silhouette for empty character states.
/// </summary>
public sealed class EmptyMinecraftCharacterSilhouette : UserControl
{
    public EmptyMinecraftCharacterSilhouette()
    {
        IsHitTestVisible = false;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;

        var viewport = new Viewport3D { ClipToBounds = true };
        var camera = new PerspectiveCamera
        {
            Position = new Point3D(0, 0, 78),
            LookDirection = new Vector3D(0, 0, -78),
            UpDirection = new Vector3D(0, 1, 0),
            FieldOfView = 34
        };
        viewport.Camera = camera;

        var scene = new Model3DGroup();
        scene.Children.Add(new AmbientLight(Color.FromArgb(190, 90, 90, 105)));
        scene.Children.Add(new DirectionalLight(Color.FromArgb(210, 255, 255, 255), new Vector3D(-.4, -.7, 1)));
        scene.Children.Add(new PointLight
        {
            Color = Color.FromArgb(235, 255, 35, 65),
            Position = new Point3D(0, 2, 20),
            Range = 70,
            ConstantAttenuation = 1,
            LinearAttenuation = .012,
            QuadraticAttenuation = .0002
        });

        var silhouette = new Model3DGroup();
        var aura = new SolidColorBrush(Color.FromArgb(42, 255, 25, 55));
        var body = new SolidColorBrush(Color.FromArgb(78, 195, 190, 205));
        var edge = new SolidColorBrush(Color.FromArgb(175, 255, 40, 70));
        AddPart(silhouette, aura, -0.5, 17, 0, 11, 11, 11);
        AddPart(silhouette, body, -0.5, 17, 0, 10, 10, 10);
        AddPart(silhouette, edge, -0.5, 17, 0, 10.12, 10.12, 10.12);
        AddPart(silhouette, aura, -0.5, 3, 0, 9.4, 12, 5.2);
        AddPart(silhouette, body, -0.5, 3, 0, 9, 11.6, 5);
        AddPart(silhouette, edge, -0.5, 3, 0, 9.12, 11.72, 5.12);
        AddPart(silhouette, aura, -6.5, 3.2, 0, 3.8, 11.8, 4.8);
        AddPart(silhouette, body, -6.5, 3.2, 0, 3.4, 11.4, 4.4);
        AddPart(silhouette, edge, -6.5, 3.2, 0, 3.52, 11.52, 4.52);
        AddPart(silhouette, aura, 5.5, 3.2, 0, 3.8, 11.8, 4.8);
        AddPart(silhouette, body, 5.5, 3.2, 0, 3.4, 11.4, 4.4);
        AddPart(silhouette, edge, 5.5, 3.2, 0, 3.52, 11.52, 4.52);
        AddPart(silhouette, aura, -2.8, -9.5, 0, 4.3, 12, 5);
        AddPart(silhouette, body, -2.8, -9.5, 0, 3.9, 11.6, 4.6);
        AddPart(silhouette, edge, -2.8, -9.5, 0, 4.02, 11.72, 4.72);
        AddPart(silhouette, aura, 1.8, -9.5, 0, 4.3, 12, 5);
        AddPart(silhouette, body, 1.8, -9.5, 0, 3.9, 11.6, 4.6);
        AddPart(silhouette, edge, 1.8, -9.5, 0, 4.02, 11.72, 4.72);

        silhouette.Transform = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), -18));
        scene.Children.Add(silhouette);
        viewport.Children.Add(new ModelVisual3D { Content = scene });
        Content = viewport;
        Opacity = .9;
    }

    private static void AddPart(Model3DGroup group, Brush brush,
        double x, double y, double z, double width, double height, double depth)
    {
        var x0 = x - width / 2; var x1 = x + width / 2;
        var y0 = y - height / 2; var y1 = y + height / 2;
        var z0 = z - depth / 2; var z1 = z + depth / 2;
        var mesh = new MeshGeometry3D
        {
            Positions = new Point3DCollection
            {
                new(x0,y0,z1),new(x1,y0,z1),new(x1,y1,z1),new(x0,y1,z1),
                new(x1,y0,z0),new(x0,y0,z0),new(x0,y1,z0),new(x1,y1,z0),
                new(x0,y0,z0),new(x0,y0,z1),new(x0,y1,z1),new(x0,y1,z0),
                new(x1,y0,z1),new(x1,y0,z0),new(x1,y1,z0),new(x1,y1,z1),
                new(x0,y1,z1),new(x1,y1,z1),new(x1,y1,z0),new(x0,y1,z0),
                new(x0,y0,z0),new(x1,y0,z0),new(x1,y0,z1),new(x0,y0,z1)
            },
            TriangleIndices = new Int32Collection
            {
                0,1,2,0,2,3, 4,5,6,4,6,7, 8,9,10,8,10,11,
                12,13,14,12,14,15, 16,17,18,16,18,19, 20,21,22,20,22,23
            }
        };
        var material = new DiffuseMaterial(brush);
        group.Children.Add(new GeometryModel3D(mesh, material) { BackMaterial = material });
    }
}
