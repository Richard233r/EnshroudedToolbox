using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Navigation;
using Wpf.Ui.Controls;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ItemViewer
{
    // Same changelog window composition as the translation toolbox: FluentWindow, TitleBar,
    // scrolling stack of CardExpander entries.
    public static class ChangelogDialog
    {
        private static string language = "zh-CN";
        private static string L(string zh, string en) { return language == "en-US" ? en : zh; }

        // Author details shown on the about page; the address opens in the default browser.
        internal const string AuthorName = "Richard阿辰";
        internal const string BilibiliUrl = "https://space.bilibili.com/17479419";
        internal const string CopyrightNotice = "本作归属 Richard阿辰，最终解释权归作者所有，任何人不得随意修改、转发或魔改。";
        internal static Hyperlink AuthorLink { get; private set; }

        private static TextBlock Text(string value, bool secondary = false)
        {
            var label = new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap };
            label.SetResourceReference(TextBlock.ForegroundProperty, secondary ? "TextFillColorTertiaryBrush" : "TextFillColorPrimaryBrush");
            if (secondary) label.FontSize = 12;
            return label;
        }
        private static void AddCard(StackPanel parent, string titleText, string detail, bool expanded, SymbolRegular icon, params string[] changes)
        {
            var header = new StackPanel();
            var title = Text(titleText);
            title.FontWeight = FontWeights.SemiBold;
            header.Children.Add(title);
            header.Children.Add(Text(detail, true));
            var body = new StackPanel();
            foreach (string change in changes)
            {
                var item = Text("•  " + change);
                item.Margin = new Thickness(16, 8, 18, 4);
                body.Children.Add(item);
            }
            var card = new CardExpander
            {
                Header = header,
                Icon = new SymbolIcon(icon),
                Content = body,
                ContentPadding = new Thickness(0, 4, 0, 12),
                Margin = new Thickness(0, 0, 0, 10),
                IsExpanded = expanded
            };
            parent.Children.Add(card);
        }
        // Same expander shell as AddCard, but the body is a custom element (used for the author link).
        private static void AddCardContent(StackPanel parent, string titleText, string detail, bool expanded, SymbolRegular icon, UIElement content)
        {
            var header = new StackPanel();
            var title = Text(titleText);
            title.FontWeight = FontWeights.SemiBold;
            header.Children.Add(title);
            header.Children.Add(Text(detail, true));
            var card = new CardExpander
            {
                Header = header,
                Icon = new SymbolIcon(icon),
                Content = content,
                ContentPadding = new Thickness(0, 4, 0, 12),
                Margin = new Thickness(0, 0, 0, 10),
                IsExpanded = expanded
            };
            parent.Children.Add(card);
        }
        private static void OpenAuthorLink(object sender, RequestNavigateEventArgs e)
        {
            try { Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }); } catch { }
            e.Handled = true;
        }
        private static void AddAuthorCard(StackPanel parent)
        {
            var body = new StackPanel();
            var author = Text(L("作者 ID：" + AuthorName, "Author ID: " + AuthorName));
            author.FontSize = 13;
            author.Margin = new Thickness(16, 8, 18, 4);
            body.Children.Add(author);
            // The page itself carries only the link text; the address is in the tooltip.
            var account = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13, Margin = new Thickness(16, 4, 18, 4) };
            account.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            account.Inlines.Add(new Run(L("哔哩哔哩：", "Bilibili: ")));
            AuthorLink = new Hyperlink(new Run(L("点我前往关注", "Follow me on Bilibili")))
            {
                NavigateUri = new Uri(BilibiliUrl),
                ToolTip = BilibiliUrl,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            AuthorLink.RequestNavigate += OpenAuthorLink;
            account.Inlines.Add(AuthorLink);
            body.Children.Add(account);
            var hint = Text(L("点击链接会用默认浏览器打开主页。", "The link opens the page in your default browser."), true);
            hint.Margin = new Thickness(16, 4, 18, 4);
            body.Children.Add(hint);
            AddCardContent(parent, L("作者资料", "Author"), L("制作与维护", "Made and maintained by"), true, SymbolRegular.Person24, body);
        }
        private static void AddEntry(StackPanel parent, string version, string date, bool current, params string[] changes)
        {
            AddCard(parent, version + (current ? L(" · 本次更新", " · Current release") : ""), date, current,
                current ? SymbolRegular.ArrowDownload24 : SymbolRegular.History24, changes);
        }

        public static FluentWindow Create(Window owner, string uiLanguage)
        {
            language = uiLanguage == "en-US" ? "en-US" : "zh-CN";
            var dialog = new FluentWindow
            {
                Title = L("更新日志", "Changelog"),
                Width = 560,
                Height = 440,
                MinWidth = 450,
                MinHeight = 330,
                Owner = owner,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ExtendsContentIntoTitleBar = true,
                WindowBackdropType = WindowBackdropType.None
            };
            dialog.SetResourceReference(Control.FontFamilyProperty, "TextThemeFontFamily");
            dialog.SetResourceReference(Control.ForegroundProperty, "TextFillColorPrimaryBrush");
            dialog.SetResourceReference(Control.BackgroundProperty, "SolidBackgroundFillColorBaseBrush");
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var titleBar = new TitleBar { Title = dialog.Title };
            grid.Children.Add(titleBar);
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Visible, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, PanningMode = PanningMode.VerticalOnly };
            Grid.SetRow(scroll, 1);
            var panel = new StackPanel { Margin = new Thickness(24, 16, 24, 24) };
            var intro = Text(L("查看本次更新内容及之前版本的改动。", "Review this release and earlier changes."), true);
            intro.Margin = new Thickness(0, 0, 0, 16);
            panel.Children.Add(intro);
            // 四个版本各自记录自己的改动；当前运行的版本自动高亮。
            var releases = new[]
            {
                new
                {
                    Version = "1.0.5",
                    Date = "2026-12-14",
                    Changes = new[]
                    {
                        L("应用全局图标更换为雾锁王国场景图：窗口标题栏、任务栏、EXE 文件图标与系统托盘统一使用同一套新图标。", "The global app icon is replaced with an Enshrouded scene artwork: the title bar, taskbar, EXE file icon and system tray now share one set of icons."),
                        L("系统托盘图标由 Windows 默认应用图标改为与应用一致的新图标。", "The tray icon no longer uses the Windows default application icon; it now matches the app icon.")
                    }
                },
                new
                {
                    Version = "1.0.4",
                    Date = "2026-12-05",
                    Changes = new[]
                    {
                        L("地图改用底图原始像素画布，缩放上限按原图算（约 1.2 倍原始像素），放大后线条与文字依旧清晰，不再二次放大糊边。", "The map now renders on the source image's native pixel canvas; zoom stops at about 1.2x native so terrain lines stay sharp."),
                        L("标记与文字标签在任何缩放下都保持恒定屏幕尺寸；缩放超过底图 50% 后自动显示名称。", "Markers and labels keep a constant on-screen size at any zoom, and names appear once the map passes half of its native size."),
                        L("点击标记弹出信息卡，名称右侧新增编辑按钮，点开即可改名，回车直接保存。", "Clicking a marker opens an info card with an edit button next to the name; press Enter to save the new name."),
                        L("自定义名称写入本地 marker-labels.tsv，重启后仍生效；清空名称并回车即恢复原站名称。", "Custom names are stored in the local marker-labels.tsv and survive restarts; clearing the name restores the original title."),
                        L("滚轮缩放、拖动平移与左侧筛选侧栏保持不变。", "Wheel zoom, drag panning and the filter sidebar are unchanged."),
                        L("标记改为整层统一绘制：全选 1667 个标记时也只是重画一层，勾选、拖动与缩放不再卡顿。", "Markers are now drawn as one layer, so toggling all 1667 markers, dragging and zooming no longer stutter."),
                        L("筛选侧栏每个分段标题右侧加了选择框，勾选显示整段分类，取消勾选即整段隐藏，段内只勾了一部分时显示半选状态。", "Every section title in the filter sidebar now has a checkbox: tick it to show the whole category, clear it to hide the whole category, and a partial selection shows as indeterminate."),
                        L("古代尖塔与灰烬摇篮快速旅行的图标去掉白色底板，改为透明背景，叠在地图上不再有白方块。", "The Ancient Spire and Cinder Vault fast-travel icon lost its white plate and is now transparent, so it no longer shows a white square on the map.")
                    }
                },
                new
                {
                    Version = "1.0.3",
                    Date = "2026-12-05",
                    Changes = new[]
                    {
                        L("主窗口左侧导航栏支持收起与展开：折叠按钮可把侧栏压成图标条，内容区随之加宽。", "The main navigation sidebar collapses into an icon rail and the content area widens accordingly."),
                        L("收起状态写入本地设置，下次启动保持在收起或展开形态。", "The collapsed state is saved in settings and restored on the next launch."),
                        L("修复主页分类卡片长名称被裁切的问题。", "Fixed clipped long category names on the home cards.")
                    }
                },
                new
                {
                    Version = "1.0.2",
                    Date = "2026-12-05",
                    Changes = new[]
                    {
                        L("地图作为筛选视图：勾选分类后，条目以“图标 + 文字”叠加显示在底图的真实坐标上。", "The map becomes a filter view: checked categories overlay their entries on the real coordinates as icon plus text."),
                        L("筛选移入地图左侧侧栏：目录标题、搜索框、查看全部/全部隐藏，并按地标、据点、任务、文献、藏品、固定来源分段，每行显示原站图标与条目数量。", "Filters move into a left sidebar with a header, search box, show-all/hide-all, and six grouped sections, each row showing the original icon and count."),
                        L("接入原站地图数据：57 个标记分类、1667 个坐标与 39 个官方图标全部本地化打包。", "Original map data is packaged locally: 57 categories, 1667 coordinates and 39 official icons."),
                        L("滚轮缩放与左键拖动保留，标记在屏幕上尺寸恒定，放大后文字标签自动出现并相互避让。", "Wheel zoom and drag-to-pan are kept; markers stay a constant size and text labels appear and avoid each other as you zoom in."),
                        L("点击标记弹出信息卡，显示英文原名、游戏坐标，并可跳转原站条目。", "Clicking a marker opens an info card with the original name, in-game coordinates and a link to the source page."),
                        L("右下角提供放大、缩小与复位视图按钮。", "Zoom in, zoom out and reset buttons sit at the bottom right.")
                    }
                },
                new
                {
                    Version = "1.0.1",
                    Date = "2026-12-05",
                    Changes = new[]
                    {
                        L("地图页整页铺展地形底图，按窗口比例自适应铺满。", "The map page fills the whole page with the terrain map and adapts to the window."),
                        L("新增鼠标滚轮以光标为中心缩放，以及长按左键拖动平移。", "Added wheel zoom centred on the cursor and panning by holding the left button."),
                        L("缩放设有上下限，并提供复位视图。", "Zoom is clamped and the view can be reset.")
                    }
                },
                new
                {
                    Version = "1.0.0",
                    Date = "2026-12-05",
                    Changes = new[]
                    {
                        L("确定工具箱默认页：跨分类全局搜索加十四个板块入口卡片。", "Settled the default page: cross-section global search plus fourteen section cards."),
                        L("侧栏固定展示主页、十四个板块入口与设置。", "The sidebar holds Home, fourteen sections and Settings."),
                        L("分类列表页支持名称关键词搜索、子分类筛选，以及名称 A→Z、名称 Z→A、按子分类三种排序。", "The list page supports keyword search, subcategory filtering and three sort orders."),
                        L("新增条目详情页：分类、标签、描述、信息明细与原站外链。", "Added the entry detail page with section, tags, description, details and an outbound link."),
                        L("统一文字层级与深色底配色，首页、分类页与详情页共用同一套字号与色阶。", "Unified text hierarchy and dark-theme colours across pages."),
                        L("地图页整页铺展本地地形底图，作为后续地图功能的底座。", "The map page fills the page with the local terrain map as the base for later map work.")
                    }
                }
            };
            foreach (var release in releases)
            {
                // 只列出当前版本及更早的版本，避免在旧版本里显示尚未发布的更新。
                if (string.CompareOrdinal(release.Version, AppVersion.Number) > 0) continue;
                AddEntry(panel, release.Version, release.Date, release.Version == AppVersion.Number, release.Changes);
            }
            AddEntry(panel, "v2", "2026-12-04", false,
                L("在界面骨架上扩展分类导航与通用分类列表页，落地搜索、筛选与排序。", "Added category navigation and a shared list page with search, filtering and sorting on top of the UI skeleton."));
            AddEntry(panel, "v1", "2026-12-04", false,
                L("纯界面骨架，Fluent 深色风格，不内置任何业务数据或功能。", "A pure UI skeleton with the Fluent dark style and no embedded business data or features."));
            scroll.Content = panel;
            grid.Children.Add(scroll);
            dialog.Content = grid;
            return dialog;
        }

        public static FluentWindow CreateAbout(Window owner, string uiLanguage)
        {
            // Reuse the changelog's exact FluentWindow, TitleBar, ScrollViewer and card composition.
            var dialog = Create(owner, uiLanguage);
            dialog.Title = L("关于雾锁王国工具箱", "About Enshrouded Toolbox");
            var grid = (Grid)dialog.Content;
            ((TitleBar)grid.Children[0]).Title = dialog.Title;
            var scroll = (ScrollViewer)grid.Children[1];
            var panel = (StackPanel)scroll.Content;
            panel.Children.Clear();
            var intro = Text(L("查看雾锁王国工具箱的版本、项目概况与界面说明。", "Version, overview and interface notes of the Enshrouded Toolbox."), true);
            intro.Margin = new Thickness(0, 0, 0, 16);
            panel.Children.Add(intro);
            AddAuthorCard(panel);
            AddCard(panel, L("版权归属", "Copyright"), L("归属作者所有", "All rights reserved by the author"), true, SymbolRegular.Shield24,
                L("本作归属 " + AuthorName + "，最终解释权归作者所有。", "This work belongs to " + AuthorName + "; the author holds the final right of interpretation."),
                L("任何人不得随意修改、转发或魔改本作及其衍生版本。", "No one may modify, redistribute or rework this work or its derivatives without permission."),
                L("转载、引用或二次分发请先征得作者同意，并保留作者署名与来源。", "Quoting or redistributing requires the author's consent, with the author credit and source kept."),
                L("作者主页：哔哩哔哩 " + BilibiliUrl, "Author page: Bilibili " + BilibiliUrl));
            AddCard(panel, AppVersion.Label(language), L("项目概况", "Overview"), false, SymbolRegular.AppGeneric24,
                L("雾锁王国工具箱，界面使用 Fluent 深色风格。", "Enshrouded Toolbox with a Fluent dark interface."),
                L("侧边栏包含主页、九个分类入口与设置。", "The sidebar contains the home page, nine category entries and settings."),
                L("分类列表页支持名称搜索、子分类筛选与排序，目录按 Wiki 归类整理。", "The category list page supports name search, subcategory filtering and sorting; the catalog follows the Wiki taxonomy."));
            AddCard(panel, L("界面来源与许可", "Interface and licenses"), L("控件与字体", "Controls and fonts"), false, SymbolRegular.LockClosed24,
                L("使用 WPF-UI 4.3.0 控件、Fluent 图标与侧栏选中动画。", "Uses WPF-UI 4.3.0 controls, Fluent icons and the sidebar selection animation."),
                L("WPF-UI 遵循 MIT 许可；MiSans 字体版权归北京小米移动软件有限公司所有。", "WPF-UI follows the MIT license; the MiSans font is copyright Beijing Xiaomi Mobile Software Co., Ltd."),
                L("运行需要 Windows .NET Framework 4.8。", "Requires Windows .NET Framework 4.8."));
            return dialog;
        }

        public static void Show(Window owner, string uiLanguage) { Create(owner, uiLanguage).ShowDialog(); }
        public static void ShowAbout(Window owner, string uiLanguage) { CreateAbout(owner, uiLanguage).ShowDialog(); }
    }
}
