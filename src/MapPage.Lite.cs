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
#if MAP_ZOOM
            mapHost.MouseWheel += OnWheel;
            mapHost.MouseLeftButtonDown += OnLeftDown;
            mapHost.MouseMove += OnMove;
            mapHost.MouseLeftButtonUp += OnLeftUp;
            mapHost.Children.Add(BuildHint());
#endif
        }

#if MAP_ZOOM
        private UIElement BuildHint()
        {
            var hint = new TextBlock
            {
                Text = "滚轮缩放 · 按住左键拖动",
                FontSize = 11,
                Margin = new Thickness(16, 0, 0, 14),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom,
                IsHitTestVisible = false
            };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
            return hint;
        }
#endif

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

#if MAP_ZOOM
        private void OnWheel(object sender, MouseWheelEventArgs e)
        {
            ZoomBy(e.Delta > 0 ? 1.12 : 1 / 1.12, e.GetPosition(mapHost));
            e.Handled = true;
        }

        private void ZoomBy(double factor, Point? anchor)
        {
            Point p = anchor.HasValue ? anchor.Value : new Point(mapHost.ActualWidth / 2, mapHost.ActualHeight / 2);
            double oldScale = scale.ScaleX;
            if (oldScale <= 0.001) return;
            double previous = zoom;
            zoom = zoom * factor;
            if (zoom < 0.2) zoom = 0.2;
            if (zoom > 6.0) zoom = 6.0;
            if (Math.Abs(zoom - previous) < 0.0001) return;

            double newScale = baseFit * zoom;
            double cx = (p.X - translate.X) / oldScale;
            double cy = (p.Y - translate.Y) / oldScale;
            scale.ScaleX = scale.ScaleY = newScale;
            translate.X = p.X - cx * newScale;
            translate.Y = p.Y - cy * newScale;
        }

        private void OnLeftDown(object sender, MouseButtonEventArgs e)
        {
            dragging = true;
            moved = false;
            dragStart = e.GetPosition(mapHost);
            translateStart = new Vector(translate.X, translate.Y);
            mapHost.CaptureMouse();
        }

        private void OnMove(object sender, MouseEventArgs e)
        {
            if (!dragging) return;
            Point p = e.GetPosition(mapHost);
            double dx = p.X - dragStart.X;
            double dy = p.Y - dragStart.Y;
            if (Math.Abs(dx) > 3 || Math.Abs(dy) > 3) moved = true;
            translate.X = translateStart.X + dx;
            translate.Y = translateStart.Y + dy;
        }

        private void OnLeftUp(object sender, MouseButtonEventArgs e)
        {
            dragging = false;
            if (mapHost.IsMouseCaptured) mapHost.ReleaseMouseCapture();
        }
#endif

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
#if MAP_ZOOM
        internal void ZoomForVerifyZoom() { ZoomBy(2.4, null); }
#endif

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
