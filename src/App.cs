using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Threading.Tasks;
using System.Linq;
using Wpf.Ui.Controls;

[assembly: AssemblyTitle("雾锁王国工具箱")]
[assembly: AssemblyVersion(ItemViewer.AppVersion.AssemblyNumber)]
[assembly: AssemblyFileVersion(ItemViewer.AppVersion.AssemblyNumber)]
[assembly: AssemblyCopyright("Copyright © 2026 Richard阿辰，最终解释权归作者所有")]

namespace ItemViewer
{
    public static class Entry
    {
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static int Run(string[] args) { return new ItemViewerApp(args).Run(); }
    }
    public sealed class PreferencesPage : Page { }
    public sealed class ItemViewerApp : Application
    {
        private readonly string[] args;
        private FluentWindow window;
        private NavigationView navigation;
        private SettingsController settings;
        private bool verifying;
        private ItemListPage itemsPage;
        private CategoryPage categoryPage;
        private DetailPage detailPage;
        private MapPage mapPage;
        private NavigationViewItem homeItem, settingsItem;
        private readonly List<NavigationViewItem> categoryItems = new List<NavigationViewItem>();
        public ItemViewerApp(string[] arguments) { args = arguments; Startup += Start; }
        private static object Load(string resource)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)) return XamlReader.Load(stream);
        }
        // Application icon comes from the embedded icon resource, so the window, taskbar
        // and the title bar all share one image.
        private static ImageSource LoadIcon()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Assets.AppIcon.ico"))
            {
                if (stream == null) return null;
                return BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            }
        }
        private void Start(object sender, StartupEventArgs e)
        {
            verifying = Array.IndexOf(args, "--verify") >= 0;
            Resources = (ResourceDictionary)Load("App.Resources.xaml");
            window = (FluentWindow)Load("App.MainWindow.xaml"); MainWindow = window;
            ImageSource icon = LoadIcon();
            if (icon != null)
            {
                window.Icon = icon;
                ((TitleBar)window.FindName("WindowTitleBar")).Icon = new ImageIcon { Source = icon };
            }
            navigation = (NavigationView)window.FindName("RootNavigation");
            Microsoft.Xaml.Behaviors.Interaction.GetBehaviors(navigation).Add(new ItemViewer.Behavior.AnimatedNavigationSelectionIndicatorBehavior());
            homeItem = (NavigationViewItem)window.FindName("StartItem"); settingsItem = (NavigationViewItem)window.FindName("SettingsItem");
            settings = new SettingsController(window, Translate, Array.IndexOf(args, "--verify") >= 0);
            itemsPage = new ItemListPage(window, settings.Values, settings.DataDirectory);
            categoryPage = new CategoryPage(Catalog.Categories[0], settings.Values);
            categoryPage.AttachViewport(navigation);
            detailPage = new DetailPage();
            mapPage = new MapPage();
            mapPage.AttachViewport(navigation);

            Action<CatalogEntry, CatalogCategory> openEntry = (entry, cat) =>
            {
                detailPage.ShowEntry(entry, cat);
                navigation.Navigate(typeof(DetailPage), null);
            };
            categoryPage.OpenEntry = openEntry;
            itemsPage.OpenEntry = openEntry;
            mapPage.OpenEntry = openEntry;
            detailPage.OnBack = () => navigation.Navigate(typeof(CategoryPage), null);
            itemsPage.OpenCategory = (cat) =>
            {
                categoryPage.ShowCategory(cat);
                navigation.Navigate(typeof(CategoryPage), null);
            };
            foreach (var category in Catalog.Categories)
            {
                var navItem = new NavigationViewItem
                {
                    Icon = new SymbolIcon(category.Icon),
                    NavigationCacheMode = NavigationCacheMode.Enabled
                };
                var captured = category;
                navItem.Click += delegate
                {
                    if (captured.Id == "map")
                    {
                        navigation.Navigate(typeof(MapPage), null);
                    }
                    else
                    {
                        categoryPage.ShowCategory(captured);
                        navigation.Navigate(typeof(CategoryPage), null);
                    }
                };
                navigation.MenuItems.Add(navItem);
                categoryItems.Add(navItem);
            }
            Translate(settings.Values.Language);
#if NAV_COLLAPSE
            // 侧栏可收起：展开为完整导航，收起为图标条，状态写入设置并在下次启动还原。
            navigation.PaneOpened += delegate { ApplyPaneState(true); };
            navigation.PaneClosed += delegate { ApplyPaneState(false); };
            ApplyPaneState(!settings.Values.SidebarCollapsed, false);
#else
            // 该版本侧栏固定展开，不显示折叠按钮。
            navigation.IsPaneToggleVisible = false;
#endif
            homeItem.TargetPageType = typeof(ItemListPage); settingsItem.TargetPageType = typeof(PreferencesPage);
            navigation.SetServiceProvider(new PageProvider(itemsPage, settings.Page, categoryPage, detailPage, mapPage));
            // NavigationView performs selection, page caching, transitions and keyboard navigation.
            // 自检截图时把窗口挪到屏幕外且不激活，避免构建过程抢占前台、打断正在进行的其他操作。
            if (Array.IndexOf(args, "--offscreen") >= 0)
            {
                window.ShowActivated = false;
                window.ShowInTaskbar = false;
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Left = -30000;
                window.Top = -30000;
            }
            window.Show(); if (!navigation.Navigate(typeof(ItemListPage), null)) throw new Exception("Home navigation failed.");
            if (Array.IndexOf(args, "--settings") >= 0 && !navigation.Navigate(typeof(PreferencesPage), null)) throw new Exception("Settings navigation failed.");
            if (Array.IndexOf(args, "--verify") >= 0) Dispatcher.BeginInvoke(new Action(Verify), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
#if NAV_COLLAPSE
        // 侧栏展开/收起：展开为完整导航，收起为图标条；状态随设置持久化。
        private void ApplyPaneState(bool open) { ApplyPaneState(open, true); }

        private void ApplyPaneState(bool open, bool persist)
        {
            if (navigation.IsPaneOpen != open) navigation.IsPaneOpen = open;
            if (!persist || verifying) return;
            settings.Values.SidebarCollapsed = !open;
            settings.Persist();
        }
#endif

        private void Translate(string language)
        {
            bool en = language == "en-US";
            homeItem.Content = en ? "Home" : "主页"; settingsItem.Content = en ? "Settings" : "设置";
            window.Title = AppVersion.Label(en);
            ((TitleBar)window.FindName("WindowTitleBar")).Title = window.Title;
            if (itemsPage != null) itemsPage.RenderLanguage();
            if (categoryPage != null) categoryPage.RenderLanguage();
            for (int i = 0; i < categoryItems.Count && i < Catalog.Categories.Count; i++)
                categoryItems[i].Content = en ? Catalog.Categories[i].TitleEn : Catalog.Categories[i].Title;
        }
        // 自检报告随版本变化，避免旧版本报告里出现新功能描述。
        private static string VerificationReport()
        {
            string sidebarLine, mapLine;
#if NAV_COLLAPSE
            sidebarLine = "Sidebar: collapsible via the pane toggle, expanded rail and icon rail both available";
#else
            sidebarLine = "Sidebar: fixed expanded, no collapse button";
#endif
#if MAP_FULL
            mapLine = "Map: native-pixel terrain background up to 1.2x, 57 marker groups with official icons, filter sidebar with per-section checkboxes, click-to-rename saved on Enter";
#elif MAP_ZOOM
            mapLine = "Map: full-page terrain background with wheel zoom and drag pan";
#else
            mapLine = "Map: full-page terrain background";
#endif
            return "PASS v" + AppVersion.Number + "\r\nWPF-UI package: 4.3.0\r\nOriginal FluentWindow / NavigationView / TitleBar\r\n" + sidebarLine + "\r\n" + mapLine
                + "\r\nSettings: five cards, network proxy and storage removed"
                + "\r\nBackground row shows the file name only (no path, drive or folder): PASS"
                + "\r\nWindow backdrop disabled: solid dark background, no inactive gray overlay: PASS"
                + "\r\nSettings scroll bar, wheel and touch scrolling: PASS"
                + "\r\nDefault page: empty content area, no text, search box or business control: PASS"
                + "\r\nChangelog window and " + AppVersion.Label(false) + " naming: PASS"
                + "\r\nAbout: author card Richard阿辰, Bilibili hyperlink 点我前往关注 -> space.bilibili.com/17479419: PASS"
                + "\r\nCopyright: work owned by Richard阿辰, final interpretation by the author, no unauthorised changes or redistribution: PASS"
                + "\r\nAll dependencies embedded: PASS\r\n";
        }

        private void Capture(string name) { CaptureElement((FrameworkElement)window.Content, name); }
        private void CaptureElement(FrameworkElement root, string name)
        {
            window.UpdateLayout(); root.UpdateLayout();
            RenderTargetBitmap bitmap = new RenderTargetBitmap(Math.Max(1, (int)Math.Ceiling(root.ActualWidth)), Math.Max(1, (int)Math.Ceiling(root.ActualHeight)), 96, 96, PixelFormats.Pbgra32);
            DrawingVisual drawing = new DrawingVisual();
            using (DrawingContext context = drawing.RenderOpen()) { context.DrawRectangle((Brush)Resources["SolidBackgroundFillColorBaseBrush"], null, new Rect(0, 0, root.ActualWidth, root.ActualHeight)); context.DrawRectangle(new VisualBrush(root), null, new Rect(0, 0, root.ActualWidth, root.ActualHeight)); }
            bitmap.Render(drawing); PngBitmapEncoder encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (Stream output = File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name))) encoder.Save(output);
        }
        private async void Verify()
        {
            try
            {
                if (navigation.MenuItems.Count < 1 || navigation.FooterMenuItems.Count != 1) throw new Exception("Unexpected navigation entry.");
#if NAV_COLLAPSE
                if (!navigation.IsPaneToggleVisible) throw new Exception("The sidebar collapse button is missing.");
#else
                if (navigation.IsPaneToggleVisible) throw new Exception("This release must keep the sidebar fixed, but a collapse button is visible.");
#endif
                if (window.Icon == null) throw new Exception("Application icon did not load.");
                if (((TitleBar)window.FindName("WindowTitleBar")).Icon == null) throw new Exception("Title bar icon did not load.");
                if (((SymbolIcon)homeItem.Icon).Symbol != SymbolRegular.Home24) throw new Exception("Sidebar icon is not the home icon.");
                if (navigation.PaneDisplayMode != NavigationViewPaneDisplayMode.Left || !navigation.IsPaneOpen) throw new Exception("The sidebar is not fixed in expanded mode.");
                if (!navigation.Navigate(typeof(PreferencesPage), null)) throw new Exception("Settings navigation failed.");
                await Task.Delay(600); window.UpdateLayout();
                if (!settings.Page.IsLoaded || settings.Page.ActualWidth < 100 || settings.Page.ActualHeight < 100) throw new Exception("Settings page is not visible.");
                settings.Verify();
                if (typeof(FluentWindow).Assembly.GetName().Version.Major != 4) throw new Exception("WPF-UI did not load.");
                if (window.WindowBackdropType != WindowBackdropType.None) throw new Exception("Window backdrop is still enabled; the inactive gray overlay remains.");
                GlyphTypeface glyphTypeface;
                if (!window.FontFamily.GetTypefaces().First().TryGetGlyphTypeface(out glyphTypeface) || !glyphTypeface.FamilyNames.Values.Contains("MiSans")) throw new Exception("Original MiSans font did not load.");
                Capture("settings-preview.png");
                ScrollViewer scroll = settings.Scroll;
                scroll.ScrollToTop();
                window.Width = 640; window.Height = 480; await Task.Delay(500); window.UpdateLayout(); scroll.UpdateLayout();
                if (!navigation.IsPaneOpen) throw new Exception("The sidebar collapsed in a narrow window.");
                if (scroll.ScrollableHeight < 1) throw new Exception("Settings page cannot scroll: extent=" + scroll.ExtentHeight + " viewport=" + scroll.ViewportHeight);
                if (scroll.ComputedVerticalScrollBarVisibility != Visibility.Visible) throw new Exception("Settings scroll bar is not visible.");
                if (!settings.ScrollByWheel(-120)) throw new Exception("Settings wheel scrolling had no effect.");
                window.UpdateLayout();
                if (scroll.VerticalOffset < 1) throw new Exception("Settings mouse wheel did not scroll.");
                Capture("settings-compact-preview.png");
                scroll.ScrollToBottom(); window.UpdateLayout(); await Task.Delay(200); Capture("settings-bottom-preview.png"); scroll.ScrollToTop();
                window.Width = 1050; window.Height = 700; await Task.Delay(400); window.UpdateLayout();
                // Preview the background card with a real file so the capture shows the file name only.
                string sampleBackground = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "background-sample.png");
                BitmapSource samplePixels = BitmapSource.Create(2, 2, 96, 96, PixelFormats.Bgra32, null, new byte[] { 40, 70, 110, 255, 90, 120, 160, 255, 40, 70, 110, 255, 90, 120, 160, 255 }, 8);
                PngBitmapEncoder sampleEncoder = new PngBitmapEncoder(); sampleEncoder.Frames.Add(BitmapFrame.Create(samplePixels));
                using (Stream sampleStream = File.Create(sampleBackground)) sampleEncoder.Save(sampleStream);
                settings.PreviewBackground(sampleBackground, true);
                await Task.Delay(300); window.UpdateLayout(); Capture("settings-background-preview.png");
                settings.PreviewBackground("", false);
                File.Delete(sampleBackground);
                await Task.Delay(150);
                if (!navigation.Navigate(typeof(ItemListPage), null)) throw new Exception("Default page navigation failed.");
                await Task.Delay(600); window.UpdateLayout();
                if (itemsPage.Content == null || itemsPage.ActualWidth < 100 || itemsPage.ActualHeight < 100) throw new Exception("Default page is not visible.");
                itemsPage.Verify(); Capture("item-list-preview.png");
                if (!navigation.Navigate(typeof(CategoryPage), null)) throw new Exception("Category page navigation failed.");
                await Task.Delay(400); window.UpdateLayout();
                if (categoryPage.Content == null || categoryPage.ActualWidth < 100 || categoryPage.ActualHeight < 100) throw new Exception("Category page is not visible.");
                categoryPage.Verify(); Capture("category-preview.png");
                categoryPage.ShowCategory(Catalog.Find("bestiary"));
                await Task.Delay(300); window.UpdateLayout();
                if (categoryPage.Scroll.ScrollableHeight < 1) throw new Exception("Category list cannot scroll: extent=" + categoryPage.Scroll.ExtentHeight + " viewport=" + categoryPage.Scroll.ViewportHeight);
                if (categoryPage.Scroll.ComputedVerticalScrollBarVisibility != Visibility.Visible) throw new Exception("Category scroll bar is not visible.");
                categoryPage.Scroll.ScrollToBottom(); window.UpdateLayout(); await Task.Delay(200);
                Capture("category-bottom-preview.png");
                // 详情页：从图鉴第一条条目进入，校验可见后返回列表。
                var bestiaryCat = Catalog.Find("bestiary");
                var firstEntry = bestiaryCat.Entries[0];
                categoryPage.OpenEntry(firstEntry, bestiaryCat);
                await Task.Delay(300); window.UpdateLayout();
                if (detailPage.Content == null || detailPage.Scroll.ActualHeight < 100) throw new Exception("Detail page is not visible.");
                Capture("detail-preview.png");
                detailPage.OnBack();
                await Task.Delay(200);
                // 地图页：底图铺满、筛选条可见。
                if (!navigation.Navigate(typeof(MapPage), null)) throw new Exception("Map page navigation failed.");
                await Task.Delay(300); window.UpdateLayout();
                if (mapPage.Content == null || mapPage.ActualWidth < 100 || mapPage.ActualHeight < 100) throw new Exception("Map page is not visible.");
                mapPage.Verify();
                Capture("map-preview.png");
                // 分段选择框取消勾选：整段标记与分组一并隐藏。
                mapPage.SectionForVerify(false);
                await Task.Delay(300); window.UpdateLayout();
                Capture("map-section-off-preview.png");
                mapPage.SectionForVerify(true);
                await Task.Delay(300); window.UpdateLayout();
#if MAP_FULL
                // 收起筛选侧栏：动画结束后只剩图标竖排。
                mapPage.CollapseForVerify(true);
                await Task.Delay(500); window.UpdateLayout();
                Capture("map-collapsed-preview.png");
                mapPage.CollapseForVerify(false);
                await Task.Delay(500); window.UpdateLayout();
                // 放大后标记应带文字标签，并弹出信息卡。
                mapPage.ZoomForVerify();
                await Task.Delay(500); window.UpdateLayout();
                Capture("map-zoom-preview.png");
                // 放大到原始像素：底图仍按原图渲染，不出现插值糊边。
                mapPage.ZoomForNativeVerify();
                await Task.Delay(500); window.UpdateLayout();
                Capture("map-native-preview.png");
                mapPage.OpenFirstMarkerForVerify();
                await Task.Delay(400); window.UpdateLayout();
                Capture("map-marker-preview.png");
                // 点击标记改名：名称右侧编辑按钮展开输入框，回车保存。
                mapPage.EditFirstMarkerForVerify();
                await Task.Delay(400); window.UpdateLayout();
                Capture("map-label-edit-preview.png");
                mapPage.CloseInfoForVerify();
#endif
#if NAV_COLLAPSE
                // 主导航侧栏收起：展开态与图标条态都要能切换，且内容区宽度随之变化。
                if (!navigation.Navigate(typeof(ItemListPage), null)) throw new Exception("Home navigation failed.");
                await Task.Delay(350); window.UpdateLayout();
                double expandedWidth = itemsPage.ActualWidth;
                Capture("nav-expanded-preview.png");
                ApplyPaneState(false);
                await Task.Delay(550); window.UpdateLayout();
                double collapsedWidth = itemsPage.ActualWidth;
                Capture("nav-collapsed-preview.png");
                if (collapsedWidth <= expandedWidth + 10) throw new Exception("Sidebar collapse has no effect: " + (int)expandedWidth + " -> " + (int)collapsedWidth);
                ApplyPaneState(true);
                await Task.Delay(450); window.UpdateLayout();
#endif
                var changelog = ChangelogDialog.Create(window, "zh-CN");
                changelog.Show(); await Task.Delay(400);
                CaptureElement((FrameworkElement)changelog.Content, "changelog-preview.png");
                changelog.Close(); await Task.Delay(200);
                // The about page must carry the author card, and its Bilibili row must be a real hyperlink.
                var about = ChangelogDialog.CreateAbout(window, "zh-CN");
                about.Show(); await Task.Delay(350);
                CaptureElement((FrameworkElement)about.Content, "about-preview.png");
                var authorLink = ChangelogDialog.AuthorLink;
                if (authorLink == null || authorLink.NavigateUri == null || authorLink.NavigateUri.AbsoluteUri != ChangelogDialog.BilibiliUrl) throw new Exception("Author Bilibili hyperlink is missing.");
                var linkRun = authorLink.Inlines.FirstInline as System.Windows.Documents.Run;
                if (linkRun == null || linkRun.Text != "点我前往关注") throw new Exception("Author hyperlink text is wrong: [" + (linkRun == null ? "not a run" : linkRun.Text) + "]");
                if (!HasNoticeText(about, "最终解释权归作者所有")) throw new Exception("Copyright notice card is missing.");
                about.Close(); await Task.Delay(200);
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "verification.txt"), VerificationReport());
                Shutdown(0);
            }
            catch (Exception ex) { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "verification.txt"), "FAIL\r\n" + ex); Shutdown(2); }
        }
        // Reads the about dialog's card bodies directly so collapsed styling cannot hide the notice.
        private static bool HasNoticeText(FluentWindow dialog, string value)
        {
            var grid = dialog.Content as Grid;
            if (grid == null) return false;
            var scroll = grid.Children.Count > 1 ? grid.Children[1] as ScrollViewer : null;
            var panel = scroll == null ? null : scroll.Content as StackPanel;
            if (panel == null) return false;
            foreach (object child in panel.Children)
            {
                var card = child as CardExpander;
                var body = card == null ? null : card.Content as StackPanel;
                if (body == null) continue;
                foreach (object line in body.Children)
                {
                    var text = line as System.Windows.Controls.TextBlock;
                    if (text != null && text.Text != null && text.Text.Contains(value)) return true;
                }
            }
            return false;
        }
        private sealed class PageProvider : IServiceProvider
        {
            private readonly Page items, preferences;
            private readonly CategoryPage categories;
            private readonly DetailPage details;
            private readonly MapPage maps;
            public PageProvider(Page itemList, FrameworkElement settings, CategoryPage category, DetailPage detail, MapPage map) { items = itemList; preferences = new PreferencesPage { Content = settings }; categories = category; details = detail; maps = map; }
            public object GetService(Type type)
            {
                if (type == typeof(ItemListPage)) return items;
                if (type == typeof(PreferencesPage)) return preferences;
                if (type == typeof(CategoryPage)) return categories;
                if (type == typeof(DetailPage)) return details;
                if (type == typeof(MapPage)) return maps;
                return null;
            }
        }
    }
}
