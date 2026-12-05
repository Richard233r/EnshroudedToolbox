using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Wpf.Ui.Controls;
using TextBox = Wpf.Ui.Controls.TextBox;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ItemViewer
{
    // 通用分类列表页：按大类展示条目，支持关键词搜索、子分类筛选与排序。
    public sealed class CategoryPage : Page
    {
        private readonly ViewerSettings settings;
        private CatalogCategory category;

        // 点击条目卡片进入详情页的回调，由 App 注入。
        public Action<CatalogEntry, CatalogCategory> OpenEntry;

        private readonly TextBlock titleLabel;
        private readonly TextBlock subtitleLabel;
        private readonly TextBox searchBox;
        private readonly ComboBox sortBox;
        private readonly ComboBox filterBox;
        private readonly TextBlock countLabel;
        private readonly StackPanel entryPanel;
        private readonly ScrollViewer scroll;
        private FrameworkElement viewport;
        private bool loading;

        public CategoryPage(CatalogCategory category, ViewerSettings settings)
        {
            this.settings = settings;
            this.category = category;

            scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                PanningMode = PanningMode.VerticalOnly,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            var panel = new StackPanel { Margin = (Thickness)Application.Current.FindResource("PagePadding") };

            titleLabel = new TextBlock { FontSize = 22, FontWeight = FontWeights.SemiBold };
            titleLabel.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            subtitleLabel = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 16) };
            subtitleLabel.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");

            var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
            searchBox = new TextBox { MinWidth = 220, MaxWidth = 360 };
            searchBox.TextChanged += delegate { Refresh(); };
            sortBox = new ComboBox { MinWidth = 150, Margin = new Thickness(12, 0, 0, 0) };
            sortBox.SelectionChanged += delegate { Refresh(); };
            filterBox = new ComboBox { MinWidth = 180, Margin = new Thickness(12, 0, 0, 0) };
            filterBox.SelectionChanged += delegate { Refresh(); };
            toolbar.Children.Add(searchBox);
            toolbar.Children.Add(sortBox);
            toolbar.Children.Add(filterBox);

            countLabel = new TextBlock { Margin = new Thickness(0, 0, 0, 12) };
            countLabel.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
            entryPanel = new StackPanel();

            panel.Children.Add(titleLabel);
            panel.Children.Add(subtitleLabel);
            panel.Children.Add(toolbar);
            panel.Children.Add(countLabel);
            panel.Children.Add(entryPanel);
            scroll.Content = panel;
            Content = scroll;

            LoadFilterOptions();
            RenderLanguage();
            Refresh();
        }

        // 绑定导航视口，按其高度约束滚动视图，内容超出时才出现滚动条。
        public void AttachViewport(FrameworkElement navigationViewport)
        {
            viewport = navigationViewport;
            viewport.SizeChanged += delegate { ResizeScrollViewport(); };
            ResizeScrollViewport();
        }

        private void ResizeScrollViewport()
        {
            if (viewport != null && viewport.ActualHeight > 1) scroll.MaxHeight = viewport.ActualHeight;
        }

        // 切换到另一个大类时复用同一页面实例。
        public void ShowCategory(CatalogCategory target)
        {
            category = target;
            LoadFilterOptions();
            RenderLanguage();
            Refresh();
        }

        private bool IsEnglish => settings != null && settings.Language == "en-US";

        private void LoadFilterOptions()
        {
            loading = true;
            filterBox.Items.Clear();
            filterBox.Items.Add(new ComboBoxItem { Content = IsEnglish ? "All categories" : "全部分类", Tag = "" });
            if (category != null)
            {
                foreach (var group in category.Entries.Select(e => e.Subcategory).Distinct().OrderBy(x => x))
                    filterBox.Items.Add(new ComboBoxItem { Content = group, Tag = group });
            }
            filterBox.SelectedIndex = 0;
            loading = false;
        }

        public void RenderLanguage()
        {
            loading = true;
            if (category != null)
            {
                titleLabel.Text = IsEnglish ? category.TitleEn : category.Title;
                subtitleLabel.Text = category.Description;
            }
            searchBox.PlaceholderText = IsEnglish ? "Search by name…" : "按名称搜索…";

            sortBox.Items.Clear();
            sortBox.Items.Add(new ComboBoxItem { Content = IsEnglish ? "Name A→Z" : "名称 A→Z" });
            sortBox.Items.Add(new ComboBoxItem { Content = IsEnglish ? "Name Z→A" : "名称 Z→A" });
            sortBox.Items.Add(new ComboBoxItem { Content = IsEnglish ? "By category" : "按子分类" });
            sortBox.SelectedIndex = 0;
            loading = false;
        }

        private void Refresh()
        {
            if (loading || category == null) return;

            IEnumerable<CatalogEntry> entries = category.Entries;
            string keyword = (searchBox.Text ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(keyword))
            {
                entries = entries.Where(e =>
                    e.Name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (e.Chinese ?? string.Empty).IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            string filter = (filterBox.SelectedItem as ComboBoxItem)?.Tag as string;
            if (!string.IsNullOrEmpty(filter))
                entries = entries.Where(e => e.Subcategory == filter);

            int sort = sortBox.SelectedIndex;
            if (sort == 1)
                entries = entries.OrderByDescending(e => e.Name, StringComparer.OrdinalIgnoreCase);
            else if (sort == 2)
                entries = entries.OrderBy(e => e.Subcategory).ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase);
            else
                entries = entries.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase);

            var list = entries.ToList();
            RenderEntries(list);
            countLabel.Text = IsEnglish
                ? $"{list.Count} item(s)"
                : $"共 {list.Count} 条";
        }

        private void RenderEntries(List<CatalogEntry> entries)
        {
            entryPanel.Children.Clear();
            if (entries.Count == 0)
            {
                var empty = new TextBlock
                {
                    Text = IsEnglish ? "No items match the current filter." : "没有符合当前筛选条件的条目。",
                    Margin = new Thickness(0, 8, 0, 0)
                };
                empty.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
                entryPanel.Children.Add(empty);
                return;
            }
            foreach (var entry in entries) entryPanel.Children.Add(EntryCard(entry));
        }

        private CardControl EntryCard(CatalogEntry entry)
        {
            var header = new StackPanel();
            var name = new TextBlock { Text = entry.Name, FontWeight = FontWeights.SemiBold, FontSize = 14 };
            name.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            header.Children.Add(name);
            if (!string.IsNullOrEmpty(entry.Chinese))
            {
                var chinese = new TextBlock { Text = entry.Chinese, FontSize = 12 };
                chinese.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
                header.Children.Add(chinese);
            }

            var tags = new List<string>();
            if (!string.IsNullOrEmpty(entry.Subcategory)) tags.Add(entry.Subcategory);
            if (!string.IsNullOrEmpty(entry.Region)) tags.Add(entry.Region);
            if (!string.IsNullOrEmpty(entry.Note)) tags.Add(entry.Note);
            var meta = new TextBlock
            {
                Text = string.Join("  ·  ", tags),
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12
            };
            meta.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");

            var card = new CardControl { Margin = new Thickness(0, 0, 0, 10), Header = header, Content = meta };
            card.Cursor = System.Windows.Input.Cursors.Hand;
            card.MouseLeftButtonUp += delegate { OpenEntry?.Invoke(entry, category); };
            return card;
        }

        internal ScrollViewer Scroll => scroll;

        // 列表页没有需要持久化校验的状态，保留空入口供启动流程调用。
        internal void Verify() { }
    }
}
