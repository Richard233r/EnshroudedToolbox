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
    // 首页：软件概览、跨分类全局搜索，以及各大类入口卡片。
    public sealed class ItemListPage : Page
    {
        private readonly ViewerSettings settings;
        private readonly TextBox searchBox;
        private readonly StackPanel resultPanel;
        private readonly WrapPanel categoryPanel;
        private readonly TextBlock resultCount;

        // 由 App 注入的导航回调。
        public Action<CatalogEntry, CatalogCategory> OpenEntry;
        public Action<CatalogCategory> OpenCategory;

        public ItemListPage(Window target, ViewerSettings preferences, string dataDirectory)
        {
            settings = preferences;

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                PanningMode = PanningMode.VerticalOnly,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            var panel = new StackPanel { Margin = (Thickness)Application.Current.FindResource("PagePadding") };

            var title = new TextBlock { Text = "雾锁王国工具箱", FontSize = 26, FontWeight = FontWeights.SemiBold };
            title.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            var subtitle = new TextBlock
            {
                Text = "Enshrouded Toolbox · 图鉴 / 装备 / 任务 / 怪物 / 藏品一站式浏览",
                Margin = new Thickness(0, 4, 0, 20),
                TextWrapping = TextWrapping.Wrap
            };
            subtitle.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");

            searchBox = new TextBox { MinWidth = 260, MaxWidth = 420, Margin = new Thickness(0, 0, 0, 12) };
            searchBox.PlaceholderText = "全局搜索物品、怪物、任务、群系…";
            searchBox.TextChanged += delegate { RenderSearch(); };

            resultCount = new TextBlock { Margin = new Thickness(0, 0, 0, 10) };
            resultCount.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
            resultPanel = new StackPanel();
            categoryPanel = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };

            panel.Children.Add(title);
            panel.Children.Add(subtitle);
            panel.Children.Add(searchBox);
            panel.Children.Add(resultCount);
            panel.Children.Add(resultPanel);
            panel.Children.Add(categoryPanel);
            scroll.Content = panel;
            Content = scroll;

            RenderCategories();
        }

        private bool IsEnglish => settings != null && settings.Language == "en-US";

        private void RenderSearch()
        {
            var keyword = (searchBox.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(keyword))
            {
                resultPanel.Children.Clear();
                resultCount.Text = string.Empty;
                categoryPanel.Visibility = Visibility.Visible;
                return;
            }

            categoryPanel.Visibility = Visibility.Collapsed;
            var hits = Catalog.SearchAll(keyword);
            resultPanel.Children.Clear();
            resultCount.Text = IsEnglish ? $"{hits.Count} result(s)" : $"共找到 {hits.Count} 条结果";

            foreach (var hit in hits)
            {
                resultPanel.Children.Add(ResultCard(hit));
            }
        }

        private CardControl ResultCard(Catalog.Hit hit)
        {
            var header = new StackPanel();
            var name = new TextBlock { Text = hit.Entry.Name, FontWeight = FontWeights.SemiBold, FontSize = 14 };
            name.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            header.Children.Add(name);
            if (!string.IsNullOrEmpty(hit.Entry.Chinese))
            {
                var chinese = new TextBlock { Text = hit.Entry.Chinese, FontSize = 12 };
                chinese.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
                header.Children.Add(chinese);
            }

            var meta = new TextBlock
            {
                Text = hit.Category.Title + (string.IsNullOrEmpty(hit.Entry.Subcategory) ? "" : "  ·  " + hit.Entry.Subcategory),
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12
            };
            meta.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");

            var card = new CardControl { Margin = new Thickness(0, 0, 0, 10), Header = header, Content = meta };
            card.Cursor = System.Windows.Input.Cursors.Hand;
            card.MouseLeftButtonUp += delegate { OpenEntry?.Invoke(hit.Entry, hit.Category); };
            return card;
        }

        private void RenderCategories()
        {
            categoryPanel.Children.Clear();
            foreach (var category in Catalog.Categories)
            {
                var card = new CardControl
                {
                    Width = 246,
                    Margin = new Thickness(0, 0, 14, 14),
                    Header = new StackPanel()
                };
                var header = (StackPanel)card.Header;

                var icon = new SymbolIcon(category.Icon) { FontSize = 22, Margin = new Thickness(0, 0, 10, 0) };
                var headRow = new StackPanel { Orientation = Orientation.Horizontal };
                headRow.Children.Add(icon);
                var headText = new TextBlock { Text = category.Title, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
                headText.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
                headRow.Children.Add(headText);
                header.Children.Add(headRow);

                var countText = new TextBlock
                {
                    Text = category.Entries.Count + " 条 · " + category.TitleEn,
                    FontSize = 11.5,
                    TextWrapping = TextWrapping.Wrap,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                countText.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
                card.Content = countText;

                card.Cursor = System.Windows.Input.Cursors.Hand;
                var captured = category;
                card.MouseLeftButtonUp += delegate { OpenCategory?.Invoke(captured); };
                categoryPanel.Children.Add(card);
            }
        }

        public void RenderLanguage() { }

        internal void Verify() { }
    }
}
