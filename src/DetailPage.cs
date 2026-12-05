using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Wpf.Ui.Controls;
using TextBox = Wpf.Ui.Controls.TextBox;
using TextBlock = System.Windows.Controls.TextBlock;
using Button = Wpf.Ui.Controls.Button;

namespace ItemViewer
{
    // 条目详情页：展示单个物品 / 怪物 / 任务 / 群系等条目的图标位、标题、标签、描述与外链。
    public sealed class DetailPage : Page
    {
        private readonly ScrollViewer scroll;
        private readonly StackPanel panel;

        private readonly Button backButton;
        private readonly SymbolIcon iconGlyph;
        private readonly Border iconBox;
        private readonly TextBlock titleLabel;
        private readonly TextBlock chineseLabel;
        private readonly TextBlock tagsLabel;
        private readonly TextBlock descriptionLabel;
        private readonly TextBlock infoBody;
        private readonly Button linkButton;

        private CatalogEntry entry;
        private CatalogCategory category;

        // 返回上一页的回调，由 App 注入导航行为。
        public Action OnBack;

        public DetailPage()
        {
            scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                PanningMode = PanningMode.VerticalOnly,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            panel = new StackPanel { Margin = (Thickness)Application.Current.FindResource("PagePadding") };

            backButton = new Button
            {
                Content = "← 返回",
                Margin = new Thickness(0, 0, 0, 16),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            backButton.Click += delegate { OnBack?.Invoke(); };

            // 顶部信息卡片：图标占位 + 标题区。
            var headCard = new CardControl { Margin = new Thickness(0, 0, 0, 16) };
            var headGrid = new Grid { Margin = new Thickness(16) };
            headGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            iconGlyph = new SymbolIcon(SymbolRegular.AppGeneric24) { FontSize = 36 };
            iconBox = new Border
            {
                Width = 72,
                Height = 72,
                CornerRadius = new CornerRadius(12),
                Margin = new Thickness(0, 0, 16, 0),
                VerticalAlignment = VerticalAlignment.Top,
                Background = (Brush)Application.Current.FindResource("SubtleFillColorSecondaryBrush"),
                Child = iconGlyph
            };
            Grid.SetColumn(iconBox, 0);

            var headTexts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titleLabel = new TextBlock { FontSize = 22, FontWeight = FontWeights.SemiBold };
            titleLabel.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            chineseLabel = new TextBlock { FontSize = 14, Margin = new Thickness(0, 2, 0, 6) };
            chineseLabel.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
            tagsLabel = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
            tagsLabel.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            headTexts.Children.Add(titleLabel);
            headTexts.Children.Add(chineseLabel);
            headTexts.Children.Add(tagsLabel);
            Grid.SetColumn(headTexts, 1);

            headGrid.Children.Add(iconBox);
            headGrid.Children.Add(headTexts);
            headCard.Content = headGrid;

            // 描述卡片。
            var descCard = new CardControl { Margin = new Thickness(0, 0, 0, 16) };
            var descStack = new StackPanel { Margin = new Thickness(16) };
            var descTitle = new TextBlock { Text = "描述", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) };
            descTitle.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            descriptionLabel = new TextBlock { TextWrapping = TextWrapping.Wrap, LineHeight = 22 };
            descriptionLabel.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            descStack.Children.Add(descTitle);
            descStack.Children.Add(descriptionLabel);
            descCard.Content = descStack;

            // 信息卡片：键值明细。
            var infoCard = new CardControl { Margin = new Thickness(0, 0, 0, 16) };
            var infoStack = new StackPanel { Margin = new Thickness(16) };
            var infoTitle = new TextBlock { Text = "信息", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) };
            infoTitle.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            infoBody = new TextBlock { TextWrapping = TextWrapping.Wrap, LineHeight = 22 };
            infoBody.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            infoStack.Children.Add(infoTitle);
            infoStack.Children.Add(infoBody);
            infoCard.Content = infoStack;

            // 外链按钮（仅有 Url 时显示）。
            linkButton = new Button
            {
                Content = "在原站打开",
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 0, 0, 0),
                Visibility = Visibility.Collapsed
            };
            linkButton.Click += delegate
            {
                if (!string.IsNullOrEmpty(entry?.Url))
                {
                    try { Process.Start(new ProcessStartInfo(entry.Url) { UseShellExecute = true }); }
                    catch { /* 无可用浏览器时忽略 */ }
                }
            };

            panel.Children.Add(backButton);
            panel.Children.Add(headCard);
            panel.Children.Add(descCard);
            panel.Children.Add(infoCard);
            panel.Children.Add(linkButton);
            scroll.Content = panel;
            Content = scroll;
        }

        // 切换到另一条目时复用同一页面实例。
        public void ShowEntry(CatalogEntry target, CatalogCategory source)
        {
            entry = target;
            category = source;
            Render();
        }

        private void Render()
        {
            if (entry == null) return;
            titleLabel.Text = entry.Name;
            chineseLabel.Text = entry.Chinese ?? string.Empty;

            var tags = new List<string>();
            if (category != null) tags.Add(category.Title);
            if (!string.IsNullOrEmpty(entry.Subcategory)) tags.Add(entry.Subcategory);
            if (!string.IsNullOrEmpty(entry.Region)) tags.Add(entry.Region);
            tagsLabel.Text = string.Join("  ·  ", tags);

            descriptionLabel.Text = !string.IsNullOrEmpty(entry.Description)
                ? entry.Description
                : "该条目的详细说明待补充。";

            var info = new List<string>();
            if (!string.IsNullOrEmpty(entry.Subcategory)) info.Add("子分类：" + entry.Subcategory);
            if (!string.IsNullOrEmpty(entry.Region)) info.Add("来源区域：" + entry.Region);
            if (!string.IsNullOrEmpty(entry.Note)) info.Add("备注：" + entry.Note);
            infoBody.Text = info.Count > 0 ? string.Join("\n", info) : "暂无更多信息。";

            linkButton.Visibility = string.IsNullOrEmpty(entry.Url) ? Visibility.Collapsed : Visibility.Visible;
            scroll.ScrollToTop();
        }

        internal ScrollViewer Scroll => scroll;

        internal void Verify() { }
    }
}
