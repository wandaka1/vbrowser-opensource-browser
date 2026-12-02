using System.Collections.ObjectModel;
using VBrowser.Core;

namespace VBrowser.Platforms.Android;

internal sealed class TabOverview : ContentPage
{
    internal sealed class Card(TabState tab, bool active, TabPreviewCache.Preview? preview)
    {
        internal TabState Tab { get; } = tab;
        internal bool Active { get; private set; } = active;
        internal TabPreviewCache.Preview? Preview { get; private set; } = preview;
        internal string Title { get; private set; } = tab.Title;
        internal bool Loading { get; private set; } = tab.Loading;
        internal string Url { get; private set; } = tab.Url;
        internal event Action? Changed;
        internal void Update(Card next) {
            if (Active == next.Active && Title == next.Title && Url == next.Url && Loading == next.Loading && Preview?.Image == next.Preview?.Image && Preview?.Icon == next.Preview?.Icon) return;
            Active = next.Active; Title = next.Title; Url = next.Url; Loading = next.Loading; Preview = next.Preview; Changed?.Invoke();
        }
    }
    readonly ObservableCollection<Card> cards = [];
    readonly Func<Card[]> read;
    readonly Action<TabState> select;
    readonly Func<TabState, Task> close;
    readonly Func<TabState, ContentPage, Task> actions;
    readonly Func<Task> newTab, closeAll;
    readonly Label heading = new() { FontSize = 19, FontAttributes = FontAttributes.Bold, VerticalOptions = LayoutOptions.Center };
    readonly Button closeAllButton = new() { Text = "Close all", HeightRequest = 44, FontSize = 14 };
    readonly GridItemsLayout grid = new(2, ItemsLayoutOrientation.Vertical) { HorizontalItemSpacing = 12, VerticalItemSpacing = 12 };
    bool visible, busy;
    int generation;

    internal TabOverview(Func<Card[]> read, Action<TabState> select, Func<TabState, Task> close,
        Func<TabState, ContentPage, Task> actions, Func<Task> newTab, Func<Task> closeAll)
    {
        this.read = read; this.select = select; this.close = close; this.actions = actions;
        this.newTab = newTab; this.closeAll = closeAll;
        SetDynamicResource(BackgroundColorProperty, "CanvasBackground");
        var done = new Button { Text = "Done", HeightRequest = 44, Padding = new Thickness(16, 0), FontSize = 14 };
        SemanticProperties.SetDescription(done, "Close tab overview");
        done.Clicked += async (_, _) => { if (!busy) await Navigation.PopModalAsync(false); };
        var header = new Grid { Padding = new Thickness(16, 8), ColumnDefinitions = new ColumnDefinitionCollection(new(GridLength.Star), new(GridLength.Auto)) };
        header.Add(heading, 0); header.Add(done, 1);
        var collection = new CollectionView {
            ItemsSource = cards, ItemsLayout = grid, SelectionMode = SelectionMode.None,
            Margin = new Thickness(12, 4), ItemSizingStrategy = ItemSizingStrategy.MeasureFirstItem,
            ItemTemplate = new DataTemplate(() => {
                var border = new Border { HeightRequest = 258, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 } };
                border.SetDynamicResource(BackgroundColorProperty, "DialogBackground");
                Action? detach = null;
                border.BindingContextChanged += (_, _) => { detach?.Invoke(); detach = border.BindingContext is Card card ? BuildCard(border, card) : null; };
                return border;
            })
        };
        var add = new Button { Text = "+ New tab", HeightRequest = 44, FontSize = 14 };
        add.Clicked += async (_, _) => await Run(async () => { await Navigation.PopModalAsync(false); await this.newTab(); });
        closeAllButton.Clicked += async (_, _) => await Run(async () => {
            if (!await DisplayAlertAsync("Close all tabs?", "Unfinished work in these pages will be lost.", "Close all", "Cancel")) return;
            await this.closeAll(); Refresh();
        });
        var footer = new Grid { Padding = new Thickness(12, 8), ColumnSpacing = 12, ColumnDefinitions = new ColumnDefinitionCollection(new(GridLength.Star), new(GridLength.Star)) };
        footer.SetDynamicResource(BackgroundColorProperty, "ToolbarBackground");
        footer.Add(closeAllButton, 0); footer.Add(add, 1);
        var layout = new Grid { RowDefinitions = new RowDefinitionCollection(new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)) };
        layout.Add(header, 0, 0); layout.Add(collection, 0, 1); layout.Add(footer, 0, 2);
        Content = layout;
        SizeChanged += (_, _) => grid.Span = Width >= 900 ? 4 : Width >= 600 ? 3 : Width >= 280 ? 2 : 1;
    }

    Action BuildCard(Border border, Card card)
    {
        border.StrokeThickness = card.Active ? 2 : 1;
        border.SetDynamicResource(Border.StrokeProperty, card.Active ? "AccentBrush" : "ChromeBorderBrush");
        var title = string.IsNullOrWhiteSpace(card.Title) ? "New tab" : card.Title;
        Task Open() => Run(async () => { await Navigation.PopModalAsync(false); select(card.Tab); });
        var selectHeader = new Button { BackgroundColor = Colors.Transparent, BorderWidth = 0, Padding = 0, HeightRequest = 44 };
        SemanticProperties.SetDescription(selectHeader, "Open " + title + (card.Active ? ", current tab" : ""));
        selectHeader.Clicked += async (_, _) => await Open();
        var icon = new Image { WidthRequest = 20, HeightRequest = 20, Aspect = Aspect.AspectFit, InputTransparent = true };
        if (card.Preview?.Icon is { Length: > 0 } favicon) icon.Source = Source(favicon);
        else if (string.IsNullOrEmpty(card.Url)) icon.SetDynamicResource(Image.SourceProperty, "BrandImage");
        else icon.Source = null;
        var label = new Label { Text = title, FontSize = 12, FontAttributes = FontAttributes.Bold, MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation, VerticalOptions = LayoutOptions.Center, InputTransparent = true };
        var text = new Grid { Padding = new Thickness(8, 0, 0, 0), ColumnSpacing = 6, InputTransparent = true, ColumnDefinitions = new ColumnDefinitionCollection(new(GridLength.Auto), new(GridLength.Star)) };
        var initial = new Label { FontSize = 14, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center, InputTransparent = true };
        text.Add(new Grid { WidthRequest = 20, HeightRequest = 20, Children = { icon, initial } }, 0); text.Add(label, 1);
        var titleArea = new Grid { Children = { selectHeader, text } };
        var closeButton = new Button { Text = "×", FontSize = 22, WidthRequest = 44, HeightRequest = 44, Padding = 0, BackgroundColor = Colors.Transparent, BorderWidth = 0 };
        SemanticProperties.SetDescription(closeButton, "Close " + title);
        closeButton.Clicked += async (_, _) => await Run(async () => { await close(card.Tab); Refresh(); });
        var header = new Grid { ColumnDefinitions = new ColumnDefinitionCollection(new(GridLength.Star), new(GridLength.Auto)) };
        header.Add(titleArea, 0); header.Add(closeButton, 1);
        var openPreview = new Button { BackgroundColor = Colors.Transparent, BorderWidth = 0, Padding = 0 };
        SemanticProperties.SetDescription(openPreview, "Switch to " + title);
        openPreview.Clicked += async (_, _) => await Open();
        var preview = new Grid { Children = { openPreview } };
        preview.SetDynamicResource(BackgroundColorProperty, "CanvasBackground");
        var thumbnail = new Image { Aspect = Aspect.AspectFill, InputTransparent = true };
        var placeholder = new Image { WidthRequest = 48, HeightRequest = 48, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, InputTransparent = true, Opacity = .7 };
        if (string.IsNullOrEmpty(card.Url)) placeholder.SetDynamicResource(Image.SourceProperty, "BrandImage");
        else if (card.Preview?.Icon is { Length: > 0 } siteIcon) placeholder.Source = Source(siteIcon);
        var siteName = new Label { FontSize = 36, FontAttributes = FontAttributes.Bold, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, InputTransparent = true };
        preview.Children.Add(thumbnail); preview.Children.Add(placeholder); preview.Children.Add(siteName);
        var host = HostText(card);
        var hostLabel = new Label { Text = host, FontSize = 11, MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation, Margin = new Thickness(8, 0), VerticalOptions = LayoutOptions.Center, InputTransparent = true };
        hostLabel.SetDynamicResource(Label.TextColorProperty, "TextSecondary");
        var more = new Button { Text = "⋮", FontSize = 20, WidthRequest = 44, HeightRequest = 44, Padding = 0, BorderWidth = 0, BackgroundColor = Colors.Transparent };
        SemanticProperties.SetDescription(more, "More actions for " + title);
        more.Clicked += async (_, _) => await Run(async () => { await actions(card.Tab, this); Refresh(); });
        var footer = new Grid { ColumnDefinitions = new ColumnDefinitionCollection(new(GridLength.Star), new(GridLength.Auto)) };
        var openHost = new Button { HeightRequest = 44, Padding = 0, BackgroundColor = Colors.Transparent, BorderWidth = 0 };
        SemanticProperties.SetDescription(openHost, "Switch to " + title);
        openHost.Clicked += async (_, _) => await Open();
        footer.Add(new Grid { Children = { openHost, hostLabel } }, 0); footer.Add(more, 1);
        var content = new Grid { RowDefinitions = new RowDefinitionCollection(new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)) };
        content.Add(header, 0, 0); content.Add(preview, 0, 1); content.Add(footer, 0, 2);
        border.Content = content;
        byte[]? lastImage = null, lastIcon = null;
        void UpdateVisuals() {
            border.StrokeThickness = card.Active ? 2 : 1;
            border.SetDynamicResource(Border.StrokeProperty, card.Active ? "AccentBrush" : "ChromeBorderBrush");
            label.Text = string.IsNullOrWhiteSpace(card.Title) ? "New tab" : card.Title;
            hostLabel.Text = HostText(card);
            var image = card.Preview?.Image;
            if (lastImage != image) { thumbnail.Source = image is { Length: > 0 } ? Source(image) : null; lastImage = image; }
            placeholder.IsVisible = image is not { Length: > 0 };
            var favicon = card.Preview?.Icon;
            var siteHost = Uri.TryCreate(card.Url, UriKind.Absolute, out var site) ? site.IdnHost : "";
            if (siteHost.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) siteHost = siteHost[4..];
            var monogram = siteHost.Length > 0 ? siteHost[..1].ToUpperInvariant() : "";
            initial.Text = monogram; initial.IsVisible = !string.IsNullOrEmpty(card.Url) && favicon is not { Length: > 0 };
            siteName.Text = monogram; siteName.IsVisible = initial.IsVisible && image is not { Length: > 0 };
            if (!string.IsNullOrEmpty(card.Url)) placeholder.Source = favicon is { Length: > 0 } ? Source(favicon) : null;
            if (lastIcon != favicon || favicon is null) {
                if (favicon is { Length: > 0 }) icon.Source = Source(favicon);
                else if (string.IsNullOrEmpty(card.Url)) icon.SetDynamicResource(Image.SourceProperty, "BrandImage");
                else icon.Source = null;
                lastIcon = favicon;
            }
            SemanticProperties.SetDescription(selectHeader, "Open " + label.Text + (card.Active ? ", current tab" : ""));
            SemanticProperties.SetDescription(closeButton, "Close " + label.Text);
            SemanticProperties.SetDescription(openPreview, "Switch to " + label.Text);
            SemanticProperties.SetDescription(more, "More actions for " + label.Text);
            SemanticProperties.SetDescription(openHost, "Switch to " + label.Text);
        }
        card.Changed += UpdateVisuals; UpdateVisuals();
        return () => card.Changed -= UpdateVisuals;
    }

    static string HostText(Card card) => Uri.TryCreate(card.Url, UriKind.Absolute, out var uri) ? uri.IdnHost + (card.Loading ? " · Loading…" : "") : "New tab";
    static ImageSource Source(byte[] bytes) => ImageSource.FromStream(() => new MemoryStream(bytes, false));
    async Task Run(Func<Task> action)
    {
        if (busy || !visible) return;
        busy = true;
        try { await action(); }
        catch (Exception) { if (visible) await DisplayAlertAsync("Tabs", "That tab action couldn’t finish. Please try again.", "OK"); }
        finally { busy = false; }
    }
    void Refresh()
    {
        var latest = read();
        foreach (var old in cards.Where(old => !latest.Any(card => card.Tab.Id == old.Tab.Id)).ToArray()) cards.Remove(old);
        for (var index = 0; index < latest.Length; index++) {
            var card = latest[index];
            var existing = cards.ToList().FindIndex(old => old.Tab.Id == card.Tab.Id);
            if (existing < 0) cards.Insert(index, card);
            else {
                if (existing != index) cards.Move(existing, index);
                cards[index].Update(card);
            }
        }
        heading.Text = $"Tabs · {cards.Count}";
        closeAllButton.IsEnabled = cards.Count > 1 || cards.Any(card => card.Tab.Url.Length > 0);
    }
    protected override void OnAppearing()
    {
        base.OnAppearing(); visible = true; var current = ++generation; Refresh();
        Dispatcher.StartTimer(TimeSpan.FromSeconds(2), () => {
            if (!visible || current != generation) return false;
            if (!busy) Refresh();
            return true;
        });
    }
    protected override void OnDisappearing() { visible = false; generation++; base.OnDisappearing(); }
    protected override bool OnBackButtonPressed() { if (!busy) _ = Navigation.PopModalAsync(false); return true; }
}
