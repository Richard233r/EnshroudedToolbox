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
        private const double DesignW = 1000;
        private const double DesignH = 537;
        private const double GameSize = 10240;
        private const double SidebarExpanded = 272;
        private const double SidebarCollapsed = 56;
        private const int LabelMarkerLimit = 120;

        private readonly Grid root;
        private readonly Grid mapHost;
        private readonly Canvas contentHost;
        private readonly Image mapImage;
        private readonly Canvas markerCanvas;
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
        private readonly List<MarkerVisual> visuals = new List<MarkerVisual>();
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

        private sealed class MarkerVisual
        {
            internal FrameworkElement Element;
            internal ScaleTransform Scale;
            internal MapGroup Group;
            internal MapMarker Marker;
        }

        private sealed class GroupRow
        {
            internal MapGroup Group;
            internal FrameworkElement Element;
            internal CheckBox Box;
        }

        private sealed class SectionRow
        {
            internal MapSection Section;
            internal TextBlock Header;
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
            var transform = new TransformGroup();
            transform.Children.Add(scale);
            transform.Children.Add(translate);

            contentHost = new Canvas
            {
                Width = DesignW,
                Height = DesignH,
                RenderTransform = transform,
                RenderTransformOrigin = new Point(0, 0)
            };

            mapImage = new Image { Stretch = Stretch.Fill, Width = DesignW, Height = DesignH };
            LoadMap();
            contentHost.Children.Add(mapImage);

            markerCanvas = new Canvas { Width = DesignW, Height = DesignH, Background = Brushes.Transparent };
            contentHost.Children.Add(markerCanvas);
            mapHost.Children.Add(contentHost);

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
                var header = new TextBlock
                {
                    Text = section.Title,
                    FontSize = 11,
                    Margin = new Thickness(4, 10, 4, 4)
                };
                header.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
                groupHost.Children.Add(header);
                sectionRows.Add(new SectionRow { Section = section, Header = header });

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
            box.Checked += delegate { enabled.Add(captured.Key); RenderMarkers(); };
            box.Unchecked += delegate { enabled.Remove(captured.Key); RenderMarkers(); };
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

        // ================= 标记渲染 =================
        private void RenderMarkers()
        {
            var picked = new List<MapGroup>();
            var total = 0;
            foreach (var group in MapData.Groups)
            {
                if (!enabled.Contains(group.Key)) continue;
                if (group.Markers.Count == 0) continue;
                picked.Add(group);
                total += group.Markers.Count;
            }

            var withLabels = total <= LabelMarkerLimit || zoom >= 1.35;
            labelState = withLabels;

            markerCanvas.Children.Clear();
            visuals.Clear();

            // 文字标签做贪心避让：屏幕空间里与已放置标签相交就只保留图标，避免糊成一片。
            var occupied = new List<Rect>();
            double view = scale.ScaleX > 0.001 ? scale.ScaleX : baseFit * zoom;

            foreach (var group in picked)
            {
                foreach (var marker in group.Markers)
                {
                    var labelled = withLabels && !LabelCollides(occupied, group, marker, view);
                    var visual = BuildMarker(group, marker, labelled);
                    Canvas.SetLeft(visual.Element, marker.X * DesignW);
                    Canvas.SetTop(visual.Element, marker.Y * DesignH);
                    markerCanvas.Children.Add(visual.Element);
                    visuals.Add(visual);
                }
            }

            ApplyMarkerScale();
        }

        private bool LabelCollides(List<Rect> occupied, MapGroup group, MapMarker marker, double view)
        {
            double px = marker.X * DesignW * view;
            double py = marker.Y * DesignH * view;
            double width = 15 + LabelWidth(group.Title);
            var rect = new Rect(px - 7.5, py - 9, width, 18);
            foreach (var taken in occupied)
            {
                if (taken.IntersectsWith(rect)) return true;
            }
            occupied.Add(rect);
            return false;
        }

        private static double LabelWidth(string text)
        {
            double width = 0;
            foreach (var ch in text)
            {
                width += ch > 0x7F ? 10.5 : 6.0;
            }
            return width + 10;
        }

        private MarkerVisual BuildMarker(MapGroup group, MapMarker marker, bool withLabels)
        {
            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(-7.5, -7.5, 0, 0),
                Cursor = Cursors.Hand,
                RenderTransformOrigin = new Point(0, 0.5)
            };

            var icon = new Image
            {
                Source = group.Icon,
                Width = 15,
                Height = 15,
                VerticalAlignment = VerticalAlignment.Center
            };
            panel.Children.Add(icon);

            if (withLabels)
            {
                var label = new TextBlock
                {
                    Text = group.Title,
                    FontSize = 10,
                    Foreground = Brushes.White,
                    MaxWidth = 108,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var plate = new Border
                {
                    Child = label,
                    Background = new SolidColorBrush(Color.FromArgb(0xB0, 0x15, 0x17, 0x1B)),
                    CornerRadius = new CornerRadius(3),
                    Padding = new Thickness(4, 0, 4, 0),
                    Margin = new Thickness(3, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                panel.Children.Add(plate);
            }

            var tip = new TextBlock();
            tip.Inlines.Add(new Run(marker.Label) { FontWeight = FontWeights.SemiBold });
            tip.Inlines.Add(new Run("\n" + group.Title + " · X " + (marker.X * GameSize).ToString("0.#") + " / Y " + (marker.Y * GameSize).ToString("0.#")) { Foreground = Brushes.Gray });
            panel.ToolTip = tip;

            var capturedGroup = group;
            var capturedMarker = marker;
            panel.MouseLeftButtonUp += delegate
            {
                if (moved) return;
                ShowInfo(capturedGroup, capturedMarker);
            };

            var markerScale = new ScaleTransform(1, 1);
            panel.RenderTransform = markerScale;

            return new MarkerVisual { Element = panel, Scale = markerScale, Group = group, Marker = marker };
        }

        private void ApplyMarkerScale()
        {
            double s = scale.ScaleX;
            if (s <= 0.001) return;
            double inverse = 1.0 / s;
            if (inverse < 0.16) inverse = 0.16;
            if (inverse > 1.8) inverse = 1.8;
            foreach (var visual in visuals)
            {
                visual.Scale.ScaleX = inverse;
                visual.Scale.ScaleY = inverse;
            }
        }

        // ================= 信息卡 =================
        private Border BuildInfoCard()
        {
            infoBody = new StackPanel { Margin = new Thickness(12, 10, 12, 12), Width = 232 };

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
                Text = group.Title,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            name.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            Grid.SetColumn(name, 1);
            head.Children.Add(name);

            var close = new Button
            {
                Content = "✕",
                Width = 24,
                Height = 24,
                FontSize = 11,
                Padding = new Thickness(0),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            close.Foreground = BrushOf("TextFillColorSecondaryBrush", "#9A9A9A");
            close.Click += delegate { infoCard.Visibility = Visibility.Collapsed; };
            Grid.SetColumn(close, 2);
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
            ApplyMarkerScale();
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
            baseFit = Math.Max(mapHost.ActualWidth / DesignW, mapHost.ActualHeight / DesignH);
            double s = baseFit * zoom;
            scale.ScaleX = scale.ScaleY = s;
            translate.X = (mapHost.ActualWidth - DesignW * s) / 2;
            translate.Y = (mapHost.ActualHeight - DesignH * s) / 2;
            ApplyMarkerScale();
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
            if (zoom < 0.2) zoom = 0.2;
            if (zoom > 6.0) zoom = 6.0;
            if (Math.Abs(zoom - previous) < 0.0001) return;

            double newScale = baseFit * zoom;
            double cx = (p.X - translate.X) / oldScale;
            double cy = (p.Y - translate.Y) / oldScale;
            scale.ScaleX = scale.ScaleY = newScale;
            translate.X = p.X - cx * newScale;
            translate.Y = p.Y - cy * newScale;

            var labelsNow = zoom >= 1.35;
            if (labelsNow != labelState) RenderMarkers(); else ApplyMarkerScale();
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

        internal int MarkerCount { get { return visuals.Count; } }

        internal void CollapseForVerify(bool value) { SetCollapsed(value); }

        internal void ZoomForVerify() { ZoomBy(2.4, null); }

        internal void OpenFirstMarkerForVerify()
        {
            if (visuals.Count > 0) ShowInfo(visuals[0].Group, visuals[0].Marker);
        }

        internal void Verify()        {
            var diagnostics = "host=" + (int)mapHost.ActualWidth + "x" + (int)mapHost.ActualHeight
                + " image=" + (mapImage.Source == null ? "null" : mapImage.Source.GetType().Name)
                + " canvas=" + (int)contentHost.ActualWidth + "x" + (int)contentHost.ActualHeight
                + " scale=" + scale.ScaleX.ToString("0.###") + " tx=" + (int)translate.X + " ty=" + (int)translate.Y
                + " markers=" + visuals.Count + " total=" + MapData.TotalMarkers + " groups=" + MapData.Groups.Count;
            try
            {
                var logPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "map-diagnostics.txt");
                System.IO.File.WriteAllText(logPath, diagnostics);
            }
            catch { }
            if (MapData.TotalMarkers < 100) throw new Exception("Map markers are missing. " + diagnostics);
            if (mapImage.Source == null) throw new Exception("Map background is missing. " + diagnostics);
            if (visuals.Count == 0) throw new Exception("No map markers rendered. " + diagnostics);
            if (sidebar.ActualWidth < 40) throw new Exception("Map sidebar is not visible. " + diagnostics);
        }
    }
}
#endif
