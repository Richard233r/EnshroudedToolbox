#if !MAP_FULL
using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Wpf.Ui.Controls;
using Button = System.Windows.Controls.Button;
using Image = System.Windows.Controls.Image;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ItemViewer
{
    // 早期版本的地图页：整页铺展地形底图。
    // 1.0.0 MapPage：只铺图，居中铺满，无交互。
    // 1.0.1 MapPage：在铺图之上加入滚轮缩放与左键拖动平移。
    public sealed class MapPage : Page
    {
        private const double DesignW = 1000;
        private const double DesignH = 537;

        private readonly Grid root;
        private readonly Grid mapHost;
        private readonly Canvas canvas;
        private readonly Image mapImage;
        private readonly ScaleTransform scale = new ScaleTransform();
        private readonly TranslateTransform translate = new TranslateTransform();
        private double zoom = 1.0;
        private double baseFit = 1.0;

        private bool dragging;
        private bool moved;
        private Point dragStart;
        private Vector translateStart;

        private FrameworkElement viewport;

        public Action<CatalogEntry, CatalogCategory> OpenEntry;

        public MapPage()
        {
            Background = BrushOf("SolidBackgroundFillColorBaseBrush", "#202020");

            root = new Grid();
            mapHost = new Grid { ClipToBounds = true };
            root.Children.Add(mapHost);

            var transform = new TransformGroup();
            transform.Children.Add(scale);
            transform.Children.Add(translate);

            canvas = new Canvas
            {
                Width = DesignW,
                Height = DesignH,
                RenderTransform = transform,
                RenderTransformOrigin = new Point(0, 0)
            };

            mapImage = new Image { Stretch = Stretch.Fill, Width = DesignW, Height = DesignH };
            LoadMap();
            canvas.Children.Add(mapImage);
            mapHost.Children.Add(canvas);

            Content = root;

            mapHost.SizeChanged += delegate { FitViewport(); };
        }


        public void AttachViewport(FrameworkElement navigationViewport)
        {
            viewport = navigationViewport;
            viewport.SizeChanged += delegate { ApplyViewport(); };
            ApplyViewport();
        }

        private void ApplyViewport()
        {
            if (viewport == null) return;
            if (viewport.ActualHeight > 1) root.Height = viewport.ActualHeight;
            if (viewport.ActualWidth > 1) root.Width = viewport.ActualWidth;
            FitViewport();
        }

        private void FitViewport()
        {
            if (mapHost.ActualWidth < 1 || mapHost.ActualHeight < 1) return;
            baseFit = Math.Max(mapHost.ActualWidth / DesignW, mapHost.ActualHeight / DesignH);
            double s = baseFit * zoom;
            scale.ScaleX = scale.ScaleY = s;
            translate.X = (mapHost.ActualWidth - DesignW * s) / 2;
            translate.Y = (mapHost.ActualHeight - DesignH * s) / 2;
        }


        private void LoadMap()
        {
            var asm = Assembly.GetExecutingAssembly();
            var stream = asm.GetManifestResourceStream("Assets.maps.enshrouded-map.jpg");
            if (stream == null) return;
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.StreamSource = stream;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            mapImage.Source = bitmap;
        }

        private static Brush BrushOf(string key, string fallback)
        {
            if (Application.Current != null)
            {
                var found = Application.Current.TryFindResource(key) as Brush;
                if (found != null) return found;
            }
            return (Brush)new BrushConverter().ConvertFromString(fallback);
        }

        internal int MarkerCount { get { return 0; } }

        internal void CollapseForVerify(bool value) { }

        internal void ZoomForVerify() { }

        internal void OpenFirstMarkerForVerify() { }

        internal void Verify()
        {
            var diagnostics = "host=" + (int)mapHost.ActualWidth + "x" + (int)mapHost.ActualHeight
                + " image=" + (mapImage.Source == null ? "null" : mapImage.Source.GetType().Name)
                + " scale=" + scale.ScaleX.ToString("0.###");
            try
            {
                var logPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "map-diagnostics.txt");
                System.IO.File.WriteAllText(logPath, diagnostics);
            }
            catch { }
            if (mapImage.Source == null) throw new Exception("Map background is missing. " + diagnostics);
            if (mapHost.ActualWidth < 100 || mapHost.ActualHeight < 100) throw new Exception("Map area has no size. " + diagnostics);
        }
    }
}
#endif
