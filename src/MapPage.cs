#if MAP_FULL
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Wpf.Ui.Controls;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using Image = System.Windows.Controls.Image;
using TextBlock = System.Windows.Controls.TextBlock;
using TextBox = System.Windows.Controls.TextBox;

namespace ItemViewer
{
    // 世界地图页：
    // 整页铺展地形底图，左侧为可收起的筛选侧栏（搜索 + 板块分组 + 图标勾选），
    // 勾选分组后对应标记以“图标 + 文字”叠加在地图上。
    // 交互：滚轮以光标为中心缩放，长按左键拖动平移。
    public sealed class MapPage : Page
    {
        // 画布尺寸跟底图原始像素一致，缩放最多到 1.2 倍原始像素，放大后依旧清晰。
        private double designW = 1000;
        private double designH = 537;
        private double maxZoom = 6.0;
        // 缩放超过底图 50% 后显示文字标签，避免整图时糊成一片。
        private const double LabelScaleThreshold = 0.5;
        private const double GameSize = 10240;
        private const double SidebarExpanded = 272;
        private const double SidebarCollapsed = 56;
        private const int LabelMarkerLimit = 120;

        private readonly Grid root;
        private readonly Grid mapHost;
        private readonly Canvas contentHost;
        private readonly Image mapImage;
        private readonly MarkerLayer markerLayer;
        private readonly Border sidebar;
        private Grid sideExpanded;
        private readonly StackPanel sideRail;
        private FrameworkElement viewport;
        private StackPanel groupHost;
        private TextBox searchBox;
        private TextBlock searchHint;
        private readonly Border infoCard;
        private StackPanel infoBody;
        private readonly HashSet<string> enabled = new HashSet<string>(StringComparer.Ordinal);
        // 用户给标记改的名字：键为「分组|X|Y」，存在本地 marker-labels.tsv。
        private readonly Dictionary<string, string> customLabels = new Dictionary<string, string>(StringComparer.Ordinal);
        private Grid infoHead;
        private TextBlock infoName;
        // 最近一帧画出的标记（屏幕坐标）与已排好的标签文本，供命中与重绘复用。
        private List<MarkerSpot> visibleNow = new List<MarkerSpot>();
        private readonly Dictionary<MapMarker, FormattedText> labelTexts = new Dictionary<MapMarker, FormattedText>();
        private readonly List<GroupRow> rows = new List<GroupRow>();
        private readonly List<SectionRow> sectionRows = new List<SectionRow>();

        private readonly ScaleTransform scale;
        private readonly TranslateTransform translate;
        private double zoom = 1.0;
        private double baseFit = 1.0;

        private bool dragging;
        private bool moved;
        private bool collapsed;
        private bool labelState;
        private Point dragStart;
        private Vector translateStart;

        // 点击标记进入条目详情页的回调（由 App 注入，保留以兼容既有导航）。
        public Action<CatalogEntry, CatalogCategory> OpenEntry;

        private sealed class GroupRow
        {
            internal MapGroup Group;
            internal FrameworkElement Element;
            internal CheckBox Box;
        }

        private sealed class SectionRow
        {
            internal MapSection Section;
            internal FrameworkElement Header;
            internal CheckBox Box;
        }

        public MapPage()
        {
            Background = BrushOf("SolidBackgroundFillColorBaseBrush", "#202020");

            root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // ---------- 地图区 ----------
            mapHost = new Grid { ClipToBounds = true };
            Grid.SetColumn(mapHost, 1);

            scale = new ScaleTransform();
            translate = new TranslateTransform();
            // 先给一个铺满整图的近似比例，避免首次渲染时被当成放大状态挂满文字标签。
            scale.ScaleX = scale.ScaleY = 0.2;
            var transform = new TransformGroup();
            transform.Children.Add(scale);
            transform.Children.Add(translate);

            contentHost = new Canvas
            {
                Width = designW,
                Height = designH,
                RenderTransform = transform,
                RenderTransformOrigin = new Point(0, 0)
            };

            mapImage = new Image { Stretch = Stretch.Fill, Width = designW, Height = designH };
            RenderOptions.SetBitmapScalingMode(mapImage, BitmapScalingMode.HighQuality);
            LoadMap();
            contentHost.Children.Add(mapImage);

            markerLayer = new MarkerLayer(this);
            markerLayer.HorizontalAlignment = HorizontalAlignment.Stretch;
            markerLayer.VerticalAlignment = VerticalAlignment.Stretch;
            mapHost.Children.Add(contentHost);
            // 标记层盖在底图之上，控件与信息卡再盖在标记层之上。
            mapHost.Children.Add(markerLayer);

            mapHost.Children.Add(BuildZoomControls());
            infoCard = BuildInfoCard();
            mapHost.Children.Add(infoCard);

            root.Children.Add(mapHost);

            // ---------- 侧栏 ----------
            sidebar = new Border
            {
                Width = SidebarExpanded,
                Margin = new Thickness(12, 12, 10, 12),
                CornerRadius = new CornerRadius(10),
                Background = BrushOf("SolidBackgroundFillColorSecondaryBrush", "#2B2B2B"),
                BorderBrush = BrushOf("ControlStrokeColorDefaultBrush", "#3A3A3A"),
                BorderThickness = new Thickness(1)
            };

            var sideGrid = new Grid();
            sideExpanded = BuildExpanded();
#if MAP_SIDEBAR
            sideRail = BuildRail();
            sideRail.Visibility = Visibility.Collapsed;
            sideRail.Opacity = 0;
#endif
            sideGrid.Children.Add(sideExpanded);
#if MAP_SIDEBAR
            sideGrid.Children.Add(sideRail);
#endif
            sidebar.Child = sideGrid;
            Grid.SetColumn(sidebar, 0);
            root.Children.Add(sidebar);

            Content = root;

            LoadCustomLabels();
            BuildFilters(BrushOf("SolidBackgroundFillColorBaseBrush", "#202020"));
            mapHost.SizeChanged += delegate { FitViewport(); };
            mapHost.MouseWheel += OnWheel;
            mapHost.MouseLeftButtonDown += OnLeftDown;
            mapHost.MouseMove += OnMove;
            mapHost.MouseLeftButtonUp += OnLeftUp;
        }

        // ================= 侧栏（展开态） =================
        private Grid BuildExpanded()
        {
            var panel = new Grid { Margin = new Thickness(10, 10, 10, 8) };
            panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var title = new TextBlock
            {
                Text = "目录",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            title.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            header.Children.Add(title);

#if MAP_SIDEBAR
            var toggle = new Button
            {
                Content = "‹",
                FontSize = 16,
                Width = 28,
                Height = 28,
                Padding = new Thickness(0),
                ToolTip = "收起侧栏",
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            toggle.Foreground = BrushOf("TextFillColorSecondaryBrush", "#9A9A9A");
            toggle.Click += delegate { SetCollapsed(true); };
            Grid.SetColumn(toggle, 1);
            header.Children.Add(toggle);
#endif
            panel.Children.Add(header);

            searchBox = new TextBox
            {
                Height = 32,
                FontSize = 12,
                Padding = new Thickness(8, 0, 8, 0),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            searchBox.TextChanged += delegate
            {
                ApplySearch(searchBox.Text);
                searchHint.Visibility = searchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            };
            searchBox.GotFocus += delegate { searchHint.Visibility = Visibility.Collapsed; };
            searchBox.LostFocus += delegate
            {
                searchHint.Visibility = searchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            };

            searchHint = new TextBlock
            {
                Text = "搜索分类或标记…",
                FontSize = 12,
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            searchHint.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");

            var searchGrid = new Grid { Margin = new Thickness(0, 8, 0, 8) };
            searchGrid.Children.Add(searchBox);
            searchGrid.Children.Add(searchHint);
            Grid.SetRow(searchGrid, 1);
            panel.Children.Add(searchGrid);

            var actions = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var showAll = new Button
            {
                Content = "查看全部",
                Height = 28,
                FontSize = 12,
                Margin = new Thickness(0, 0, 4, 0),
                Cursor = Cursors.Hand
            };
            showAll.Click += delegate { SetAllGroups(true); };
            actions.Children.Add(showAll);

            var hideAll = new Button
            {
                Content = "全部隐藏",
                Height = 28,
                FontSize = 12,
                Margin = new Thickness(4, 0, 0, 0),
                Cursor = Cursors.Hand
            };
            hideAll.Click += delegate { SetAllGroups(false); };
            Grid.SetColumn(hideAll, 1);
            actions.Children.Add(hideAll);
            Grid.SetRow(actions, 2);
            panel.Children.Add(actions);

            groupHost = new StackPanel();
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = groupHost,
                CanContentScroll = false,
                Padding = new Thickness(0, 0, 4, 0)
            };
            Grid.SetRow(scroll, 3);
            panel.Children.Add(scroll);

            return panel;
        }

        // ================= 侧栏（收起态） =================
        private StackPanel BuildRail()
        {
            var rail = new StackPanel
            {
                Margin = new Thickness(0, 10, 0, 10),
                HorizontalAlignment = HorizontalAlignment.Center
            };

            var expand = new Button
            {
                Content = "›",
                FontSize = 16,
                Width = 30,
                Height = 30,
                Padding = new Thickness(0),
                ToolTip = "展开侧栏",
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            expand.Foreground = BrushOf("TextFillColorSecondaryBrush", "#9A9A9A");
            expand.Click += delegate { SetCollapsed(false); };
            rail.Children.Add(expand);

            foreach (var section in MapData.Sections)
            {
                var label = new TextBlock
                {
                    Text = section.Title.Substring(0, 1),
                    FontSize = 12,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                label.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");

                var button = new Button
                {
                    Content = label,
                    Width = 34,
                    Height = 34,
                    Margin = new Thickness(0, 6, 0, 0),
                    Padding = new Thickness(0),
                    ToolTip = "快速切换：" + section.Title,
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Cursor = Cursors.Hand
                };
                var captured = section;
                button.Click += delegate { ToggleSection(captured); };
                button.MouseEnter += delegate { button.Background = BrushOf("SubtleFillColorSecondaryBrush", "#333333"); };
                button.MouseLeave += delegate { button.Background = Brushes.Transparent; };
                rail.Children.Add(button);
            }

            return rail;
        }

        private void ToggleSection(MapSection section)
        {
            var allOn = true;
            foreach (var group in section.Groups)
            {
                if (!enabled.Contains(group.Key)) { allOn = false; break; }
            }
            foreach (var group in section.Groups)
            {
                if (allOn) enabled.Remove(group.Key); else enabled.Add(group.Key);
            }
            SyncCheckBoxes();
            RenderMarkers();
        }

        private void SetCollapsed(bool value)
        {
            if (collapsed == value) return;
            collapsed = value;

            double target = value ? SidebarCollapsed : SidebarExpanded;
            var width = new DoubleAnimation(target, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            sidebar.BeginAnimation(FrameworkElement.WidthProperty, width);
            sidebar.Width = target;

            if (value)
            {
                FadeOut(sideExpanded, true);
                sideRail.Visibility = Visibility.Visible;
                FadeIn(sideRail, 0);
            }
            else
            {
                FadeOut(sideRail, false);
                sideExpanded.Visibility = Visibility.Visible;
                FadeIn(sideExpanded, 0);
            }
        }

        private static void FadeIn(UIElement element, int delay)
        {
            var fade = new DoubleAnimation(1, TimeSpan.FromMilliseconds(180))
            {
                BeginTime = TimeSpan.FromMilliseconds(delay),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            element.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        private void FadeOut(UIElement element, bool hideWhenDone)
        {
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(120))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
            };
            if (hideWhenDone)
            {
                fade.Completed += delegate
                {
                    if (collapsed) element.Visibility = Visibility.Collapsed;
                };
            }
            else
            {
                fade.Completed += delegate
                {
                    if (!collapsed) element.Visibility = Visibility.Collapsed;
                };
            }
            element.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        // ================= 筛选行 =================
        private void BuildFilters(Brush mapBackground)
        {
            enabled.Clear();
            rows.Clear();
            sectionRows.Clear();
            groupHost.Children.Clear();

            foreach (var group in MapData.Groups)
            {
                if (MapData.IsDefaultOn(group)) enabled.Add(group.Key);
            }

            foreach (var section in MapData.Sections)
            {
                // 分段标题 + 右侧选择框：勾选显示整段，取消勾选隐藏整段。
                var headerPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(12, 9, 4, 3)
                };
                var header = new TextBlock
                {
                    Text = section.Title,
                    FontSize = 11,
                    VerticalAlignment = VerticalAlignment.Center
                };
                header.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
                var sectionBox = new CheckBox
                {
                    IsThreeState = true,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(8, 0, 0, 0)
                };
                headerPanel.Children.Add(header);
                headerPanel.Children.Add(sectionBox);
                groupHost.Children.Add(headerPanel);

                var sectionRow = new SectionRow { Section = section, Header = headerPanel, Box = sectionBox };
                var capturedSection = section;
                sectionBox.Click += delegate { SetSection(capturedSection, sectionBox.IsChecked == true); };
                sectionRows.Add(sectionRow);

                foreach (var group in section.Groups)
                {
                    var row = BuildGroupRow(group);
                    groupHost.Children.Add(row.Element);
                    rows.Add(row);
                }
            }

            SyncCheckBoxes();
            RenderMarkers();
        }

        private GroupRow BuildGroupRow(MapGroup group)
        {
            var border = new Border
            {
                Padding = new Thickness(5, 3, 5, 3),
                CornerRadius = new CornerRadius(6),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var box = new CheckBox
            {
                IsChecked = enabled.Contains(group.Key),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0),
                Tag = group.Key
            };
            var captured = group;
            box.Checked += delegate { enabled.Add(captured.Key); RefreshSectionBoxes(); RenderMarkers(); };
            box.Unchecked += delegate { enabled.Remove(captured.Key); RefreshSectionBoxes(); RenderMarkers(); };
            grid.Children.Add(box);

            var icon = new Image
            {
                Source = group.Icon,
                Width = 18,
                Height = 18,
                Margin = new Thickness(0, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(icon, 1);
            grid.Children.Add(icon);

            var title = new TextBlock
            {
                Text = group.Title,
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            title.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            Grid.SetColumn(title, 2);
            grid.Children.Add(title);

            var count = new TextBlock
            {
                Text = group.Markers.Count.ToString(),
                FontSize = 11,
                Margin = new Thickness(6, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            count.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
            Grid.SetColumn(count, 3);
            grid.Children.Add(count);

            border.Child = grid;
            border.MouseEnter += delegate { border.Background = BrushOf("SubtleFillColorSecondaryBrush", "#2F2F2F"); };
            border.MouseLeave += delegate { border.Background = Brushes.Transparent; };
            border.MouseLeftButtonUp += delegate
            {
                box.IsChecked = !(box.IsChecked == true);
            };

            return new GroupRow { Group = group, Element = border, Box = box };
        }

        private void SyncCheckBoxes()
        {
            foreach (var row in rows)
            {
                var on = enabled.Contains(row.Group.Key);
                if (row.Box.IsChecked != on) row.Box.IsChecked = on;
            }
            RefreshSectionBoxes();
        }

        // 整段勾选/取消：一次性打开或关闭该分类下的全部小组。
        private void SetSection(MapSection section, bool on)
        {
            if (section == null) return;
            foreach (var group in section.Groups)
            {
                if (on) enabled.Add(group.Key);
                else enabled.Remove(group.Key);
            }
            SyncCheckBoxes();
            RenderMarkers();
        }

        // 按段内已启用的小组数量，把分段选择框置为 全选 / 半选 / 全不选。
        private void RefreshSectionBoxes()
        {
            foreach (var row in sectionRows)
            {
                if (row.Box == null || row.Section == null) continue;
                var total = 0;
                var on = 0;
                foreach (var group in row.Section.Groups)
                {
                    total++;
                    if (enabled.Contains(group.Key)) on++;
                }
                bool? state = on == 0 ? false : (on == total ? true : (bool?)null);
                if (row.Box.IsChecked != state) row.Box.IsChecked = state;
            }
        }

        private void SetAllGroups(bool on)
        {
            enabled.Clear();
            if (on)
            {
                foreach (var group in MapData.Groups) enabled.Add(group.Key);
            }
            SyncCheckBoxes();
            RenderMarkers();
        }

        private void ApplySearch(string keyword)
        {
            keyword = (keyword ?? string.Empty).Trim();
            var hits = new HashSet<MapSection>();
            foreach (var row in rows)
            {
                var match = keyword.Length == 0
                    || row.Group.Title.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0
                    || row.Group.Key.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0
                    || row.Group.Section.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
                row.Element.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
                if (match)
                {
                    foreach (var section in MapData.Sections)
                    {
                        if (section.Groups.Contains(row.Group)) { hits.Add(section); break; }
                    }
                }
            }
            foreach (var section in sectionRows)
            {
                section.Header.Visibility = hits.Contains(section.Section) ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        // ================= 标记绘制 =================
        // 标记不再一个元素一个元素地摆：整层由一个自绘元素一次性画出，
        // 勾选、拖动、缩放都只是重画这一张图，元素数量与标记数无关。
        private sealed class MarkerLayer : FrameworkElement
        {
            private readonly MapPage owner;

            internal MarkerLayer(MapPage page)
            {
                owner = page;
                IsHitTestVisible = true;
                ClipToBounds = true;
                Cursor = Cursors.Hand;
            }

            protected override void OnRender(DrawingContext drawingContext)
            {
                base.OnRender(drawingContext);
                owner.PaintMarkers(drawingContext, this);
            }
        }

        private sealed class MarkerSpot
        {
            internal MapGroup Group;
            internal MapMarker Marker;
            internal double Px;
            internal double Py;
        }

        private void RenderMarkers()
        {
            var total = 0;
            foreach (var group in MapData.Groups)
            {
                if (enabled.Contains(group.Key)) total += group.Markers.Count;
            }
            labelState = total <= LabelMarkerLimit || scale.ScaleX >= LabelScaleThreshold;
            if (markerLayer != null) markerLayer.InvalidateVisual();
        }

        // 每帧只做一遍绘制：视口外的直接跳过，屏幕坐标下图标固定 15px。
        internal void PaintMarkers(DrawingContext dc, FrameworkElement layer)
        {
            double s = scale.ScaleX;
            if (s <= 0.001) return;
            double width = layer.ActualWidth;
            double height = layer.ActualHeight;
            if (width < 1 || height < 1) return;

            var spots = new List<MarkerSpot>(Math.Max(16, visibleNow.Count));
            var occupied = labelState ? new List<Rect>() : null;
            double dpi = VisualTreeHelper.GetDpi(layer).PixelsPerDip;
            var plateBrush = new SolidColorBrush(Color.FromArgb(0xB0, 0x15, 0x17, 0x1B));
            plateBrush.Freeze();

            foreach (var group in MapData.Groups)
            {
                if (!enabled.Contains(group.Key)) continue;
                if (group.Markers.Count == 0) continue;
                var icon = group.Icon;
                foreach (var marker in group.Markers)
                {
                    double px = marker.X * designW * s + translate.X;
                    double py = marker.Y * designH * s + translate.Y;
                    if (px < -30 || py < -30 || px > width + 30 || py > height + 30) continue;
                    spots.Add(new MarkerSpot { Group = group, Marker = marker, Px = px, Py = py });
                }
            }

            foreach (var spot in spots)
            {
                dc.DrawImage(spot.Group.Icon, new Rect(spot.Px - 7.5, spot.Py - 7.5, 15, 15));
                if (!labelState) continue;

                var text = LabelTextFor(spot.Group, spot.Marker, dpi);
                double textWidth = Math.Min(text.Width, 112);
                var rect = new Rect(spot.Px + 9, spot.Py - 8.5, textWidth + 8, 17);
                bool blocked = false;
                foreach (var taken in occupied)
                {
                    if (taken.IntersectsWith(rect)) { blocked = true; break; }
                }
                if (blocked) continue;
                occupied.Add(rect);
                dc.DrawRoundedRectangle(plateBrush, null, rect, 3, 3);
                dc.DrawText(text, new Point(rect.X + 4, rect.Y + (rect.Height - text.Height) / 2));
            }

            visibleNow = spots;
        }

        private FormattedText LabelTextFor(MapGroup group, MapMarker marker, double dpi)
        {
            FormattedText cached;
            if (labelTexts.TryGetValue(marker, out cached)) return cached;
            var text = new FormattedText(
                DisplayName(group, marker),
                System.Globalization.CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                new Typeface("Microsoft YaHei UI"),
                10,
                Brushes.White,
                dpi);
            text.MaxTextWidth = 112;
            text.Trimming = TextTrimming.CharacterEllipsis;
            labelTexts[marker] = text;
            return text;
        }

        // 点击落点找最近的标记，命中半径 11px。
        private MarkerSpot HitMarker(Point point)
        {
            MarkerSpot best = null;
            double bestDistance = 11 * 11;
            foreach (var spot in visibleNow)
            {
                double dx = spot.Px - point.X;
                double dy = spot.Py - point.Y;
                double distance = dx * dx + dy * dy;
                if (distance <= bestDistance) { bestDistance = distance; best = spot; }
            }
            return best;
        }

        // ================= 信息卡 =================
        private Border BuildInfoCard()
        {
            infoBody = new StackPanel { Margin = new Thickness(12, 10, 12, 12), Width = 268 };

            var card = new Border
            {
                Child = infoBody,
                Background = BrushOf("SolidBackgroundFillColorSecondaryBrush", "#2B2B2B"),
                BorderBrush = BrushOf("ControlStrokeColorDefaultBrush", "#3A3A3A"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(16, 0, 0, 16),
                Visibility = Visibility.Collapsed
            };
            return card;
        }

        private void ShowInfo(MapGroup group, MapMarker marker)
        {
            infoBody.Children.Clear();

            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            infoHead = head;

            var icon = new Image
            {
                Source = group.Icon,
                Width = 22,
                Height = 22,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            head.Children.Add(icon);

            var name = new TextBlock
            {
                Text = DisplayName(group, marker),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            name.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            infoName = name;
            Grid.SetColumn(name, 1);
            head.Children.Add(name);

            // 名称右侧的编辑按钮：点开变成文本框，回车直接保存到本地。
            var edit = new Button
            {
                Content = "✎",
                Width = 24,
                Height = 24,
                FontSize = 12,
                Padding = new Thickness(0),
                Margin = new Thickness(6, 0, 0, 0),
                ToolTip = "修改名称（回车保存）",
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            edit.Foreground = BrushOf("TextFillColorSecondaryBrush", "#9A9A9A");
            var capturedGroup = group;
            var capturedMarker = marker;
            edit.Click += delegate { BeginLabelEdit(capturedGroup, capturedMarker); };
            Grid.SetColumn(edit, 2);
            head.Children.Add(edit);

            var close = new Button
            {
                Content = "✕",
                Width = 24,
                Height = 24,
                FontSize = 11,
                Padding = new Thickness(0),
                Margin = new Thickness(4, 0, 0, 0),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            close.Foreground = BrushOf("TextFillColorSecondaryBrush", "#9A9A9A");
            close.Click += delegate { infoCard.Visibility = Visibility.Collapsed; };
            Grid.SetColumn(close, 3);
            head.Children.Add(close);
            infoBody.Children.Add(head);

            var detail = new TextBlock
            {
                Text = marker.Label,
                FontSize = 11.5,
                Margin = new Thickness(0, 6, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            detail.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            infoBody.Children.Add(detail);

            var coords = new TextBlock
            {
                Text = "坐标  X " + (marker.X * GameSize).ToString("0.#") + "   Y " + (marker.Y * GameSize).ToString("0.#"),
                FontSize = 11,
                Margin = new Thickness(0, 4, 0, 0)
            };
            coords.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
            infoBody.Children.Add(coords);

            if (!string.IsNullOrEmpty(marker.Article))
            {
                var link = new Button
                {
                    Content = "在 Wiki 查看",
                    Height = 28,
                    FontSize = 12,
                    Margin = new Thickness(0, 10, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(12, 0, 12, 0),
                    Cursor = Cursors.Hand
                };
                var url = "https://enshrouded.wiki.gg/wiki/" + Uri.EscapeDataString(marker.Article.Replace(' ', '_'));
                link.Click += delegate
                {
                    try { System.Diagnostics.Process.Start(url); } catch { }
                };
                infoBody.Children.Add(link);
            }

            infoCard.Visibility = Visibility.Visible;
        }

        // 把名称换成输入框：回车保存、Esc 取消，失焦时同样按取消处理。
        private void BeginLabelEdit(MapGroup group, MapMarker marker)
        {
            if (infoHead == null || infoName == null) return;

            var box = new TextBox
            {
                Text = DisplayName(group, marker),
                FontSize = 13,
                Height = 26,
                Padding = new Thickness(6, 0, 6, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 0)
            };
            Grid.SetColumn(box, 1);
            infoName.Visibility = Visibility.Collapsed;
            infoHead.Children.Add(box);

            bool finished = false;
            Action<bool> finish = delegate(bool commit)
            {
                if (finished) return;
                finished = true;
                string text = box.Text;
                infoHead.Children.Remove(box);
                infoName.Visibility = Visibility.Visible;
                if (commit)
                {
                    SaveCustomLabel(KeyOf(group, marker), text);
                    infoName.Text = DisplayName(group, marker);
                    labelTexts.Remove(marker);
                    RenderMarkers();
                }
            };

            box.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) { finish(true); e.Handled = true; }
                else if (e.Key == Key.Escape) { finish(false); e.Handled = true; }
            };
            box.LostFocus += delegate { finish(false); };

            box.Loaded += delegate { box.Focus(); box.SelectAll(); };
            box.Focus();
        }

        // ================= 标记名称本地存储 =================
        private static string LabelStorePath()
        {
            string dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ItemViewer");
            return System.IO.Path.Combine(dir, "marker-labels.tsv");
        }

        private void LoadCustomLabels()
        {
            try
            {
                string path = LabelStorePath();
                if (!System.IO.File.Exists(path)) return;
                foreach (string line in System.IO.File.ReadAllLines(path))
                {
                    int split = line.IndexOf('\t');
                    if (split <= 0) continue;
                    string key = line.Substring(0, split);
                    string text = line.Substring(split + 1).Trim();
                    if (text.Length > 0) customLabels[key] = text;
                }
            }
            catch { }
        }

        private void SaveCustomLabel(string key, string text)
        {
            text = (text ?? string.Empty).Trim();
            if (text.Length == 0) customLabels.Remove(key); else customLabels[key] = text;
            try
            {
                string path = LabelStorePath();
                string dir = System.IO.Path.GetDirectoryName(path);
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                var lines = new List<string>();
                foreach (var pair in customLabels) lines.Add(pair.Key + "\t" + pair.Value);
                lines.Sort(StringComparer.Ordinal);
                System.IO.File.WriteAllLines(path, lines.ToArray(), new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        private static string KeyOf(MapGroup group, MapMarker marker)
        {
            var invariant = System.Globalization.CultureInfo.InvariantCulture;
            return group.Key + "|" + marker.X.ToString("F5", invariant) + "|" + marker.Y.ToString("F5", invariant);
        }

        internal string DisplayName(MapGroup group, MapMarker marker)
        {
            string text;
            if (customLabels.TryGetValue(KeyOf(group, marker), out text) && !string.IsNullOrEmpty(text)) return text;
            return group.Title;
        }

        // ================= 缩放控件 =================
        private UIElement BuildZoomControls()
        {
            var stack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 16, 16)
            };

            stack.Children.Add(ZoomButton("＋", delegate { ZoomBy(1.25, null); }));
            stack.Children.Add(ZoomButton("－", delegate { ZoomBy(1 / 1.25, null); }));
            stack.Children.Add(ZoomButton("⤢", delegate { ResetView(); }));
            return stack;
        }

        private Button ZoomButton(string glyph, RoutedEventHandler handler)
        {
            var button = new Button
            {
                Content = glyph,
                Width = 34,
                Height = 34,
                FontSize = 14,
                Padding = new Thickness(0),
                Margin = new Thickness(0, 6, 0, 0),
                ToolTip = glyph == "⤢" ? "复位视图" : null,
                Cursor = Cursors.Hand
            };
            button.SetResourceReference(Control.BackgroundProperty, "SolidBackgroundFillColorSecondaryBrush");
            button.Click += handler;
            return button;
        }

        private void ResetView()
        {
            zoom = 1.0;
            FitViewport();
            RenderMarkers();
        }

        // ================= 视图变换 =================
        // 导航容器不限制页面高度，地图必须按视口高度固定，否则侧栏内容会把页面撑高。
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
            baseFit = Math.Max(mapHost.ActualWidth / designW, mapHost.ActualHeight / designH);
            // 最高放大到原始像素的 1.2 倍，再往上就是单纯拉大像素，画面会糊。
            maxZoom = Math.Max(1.5, 1.2 / baseFit);
            if (zoom > maxZoom) zoom = maxZoom;
            if (zoom < 1.0) zoom = 1.0;
            double s = baseFit * zoom;
            scale.ScaleX = scale.ScaleY = s;
            translate.X = (mapHost.ActualWidth - designW * s) / 2;
            translate.Y = (mapHost.ActualHeight - designH * s) / 2;
            // 铺满与放大两种状态切换时重排标记，标签只在该出现的时候出现。
            RenderMarkers();
        }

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
            if (zoom < 1.0) zoom = 1.0;
            if (zoom > maxZoom) zoom = maxZoom;
            if (Math.Abs(zoom - previous) < 0.0001) return;

            double newScale = baseFit * zoom;
            double cx = (p.X - translate.X) / oldScale;
            double cy = (p.Y - translate.Y) / oldScale;
            scale.ScaleX = scale.ScaleY = newScale;
            translate.X = p.X - cx * newScale;
            translate.Y = p.Y - cy * newScale;

            RenderMarkers();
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
            if (markerLayer != null) markerLayer.InvalidateVisual();
        }

        private void OnLeftUp(object sender, MouseButtonEventArgs e)
        {
            dragging = false;
            if (mapHost.IsMouseCaptured) mapHost.ReleaseMouseCapture();
            if (moved || markerLayer == null) return;
            var hit = HitMarker(e.GetPosition(markerLayer));
            if (hit != null) ShowInfo(hit.Group, hit.Marker);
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
            // 画布与底图同尺寸：缩放按原始像素算，放大到 1:1 也不会有二次插值的糊边。
            if (bitmap.PixelWidth > 0 && bitmap.PixelHeight > 0)
            {
                designW = bitmap.PixelWidth;
                designH = bitmap.PixelHeight;
                contentHost.Width = designW;
                contentHost.Height = designH;
                mapImage.Width = designW;
                mapImage.Height = designH;
            }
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

        internal int MarkerCount { get { return visibleNow.Count; } }

        internal void CollapseForVerify(bool value) { SetCollapsed(value); }

        // 自检截图用：把第一个分段整体打开或关闭。
        internal void SectionForVerify(bool value)
        {
            if (sectionRows.Count > 0) SetSection(sectionRows[0].Section, value);
        }

        internal void ZoomForVerify() { ZoomBy(2.4, null); }

        internal void OpenFirstMarkerForVerify()
        {
            if (visibleNow.Count > 0) ShowInfo(visibleNow[0].Group, visibleNow[0].Marker);
        }

        // 自检截图用：打开首个标记并进入改名状态。
        internal void EditFirstMarkerForVerify()
        {
            if (visibleNow.Count == 0) return;
            ShowInfo(visibleNow[0].Group, visibleNow[0].Marker);
            BeginLabelEdit(visibleNow[0].Group, visibleNow[0].Marker);
        }

        internal void ZoomForNativeVerify()
        {
            zoom = maxZoom;
            FitViewport();
            RenderMarkers();
        }

        internal void CloseInfoForVerify() { infoCard.Visibility = Visibility.Collapsed; }

        internal void Verify()        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            RenderMarkers();
            UpdateLayout();
            long toggleMs = watch.ElapsedMilliseconds;
            watch.Restart();
            var probe = new DrawingVisual();
            using (var context = probe.RenderOpen()) PaintMarkers(context, markerLayer);
            long drawMs = watch.ElapsedMilliseconds;
            watch.Restart();
            var snapshot = new List<string>(enabled);
            SetAllGroups(true);
            UpdateLayout();
            long showAllMs = watch.ElapsedMilliseconds;
            watch.Restart();
            SetAllGroups(false);
            UpdateLayout();
            long hideAllMs = watch.ElapsedMilliseconds;
            watch.Restart();
            SetAllGroups(true);
            UpdateLayout();
            long showAgainMs = watch.ElapsedMilliseconds;
            // 分段选择框自检：整段关闭后该段小组全灭、框变未勾，再打开恢复全选。
            var sectionState = "skipped";
            if (sectionRows.Count > 0 && sectionRows[0].Section.Groups.Count > 0)
            {
                var probeSection = sectionRows[0];
                SetSection(probeSection.Section, false);
                UpdateLayout();
                var offOk = probeSection.Box.IsChecked == false;
                foreach (var group in probeSection.Section.Groups) { if (enabled.Contains(group.Key)) offOk = false; }
                SetSection(probeSection.Section, true);
                UpdateLayout();
                var onOk = probeSection.Box.IsChecked == true;
                foreach (var group in probeSection.Section.Groups) { if (!enabled.Contains(group.Key)) onOk = false; }
                sectionState = (offOk && onOk) ? "ok" : "fail";
            }
            // 量完恢复默认勾选，截图仍是用户看到的那一套。
            enabled.Clear();
            foreach (var key in snapshot) enabled.Add(key);
            SyncCheckBoxes();
            RenderMarkers();
            UpdateLayout();
            var diagnostics = "host=" + (int)mapHost.ActualWidth + "x" + (int)mapHost.ActualHeight
                + " image=" + (mapImage.Source == null ? "null" : mapImage.Source.GetType().Name)
                + " canvas=" + (int)contentHost.ActualWidth + "x" + (int)contentHost.ActualHeight
                + " scale=" + scale.ScaleX.ToString("0.###") + " tx=" + (int)translate.X + " ty=" + (int)translate.Y
                + " drawn=" + visibleNow.Count + " draw=" + drawMs + "ms toggle=" + toggleMs + "ms showAll=" + showAllMs + "ms hideAll=" + hideAllMs + "ms showAgain=" + showAgainMs + "ms"
                + " total=" + MapData.TotalMarkers + " groups=" + MapData.Groups.Count
                + " section=" + sectionState;
            try
            {
                var logPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "map-diagnostics.txt");
                System.IO.File.WriteAllText(logPath, diagnostics);
            }
            catch { }
            if (MapData.TotalMarkers < 100) throw new Exception("Map markers are missing. " + diagnostics);
            if (mapImage.Source == null) throw new Exception("Map background is missing. " + diagnostics);
            if (visibleNow.Count == 0) throw new Exception("No map markers rendered. " + diagnostics);
            if (sidebar.ActualWidth < 40) throw new Exception("Map sidebar is not visible. " + diagnostics);
            if (sectionState == "fail") throw new Exception("Section checkbox does not toggle the whole section. " + diagnostics);
        }
    }
}
#endif
