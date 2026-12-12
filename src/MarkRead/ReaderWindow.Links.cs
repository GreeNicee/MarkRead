using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using MarkRead.Core;

namespace MarkRead;

internal sealed partial class ReaderWindow
{
    readonly Dictionary<Uri, LinkCard> _cards = [];
    CancellationTokenSource? _hoverToken;
    Destination? _hovered;

    internal void HideCard()
    {
        _hoverToken?.Cancel();
        _hoverToken?.Dispose();
        _hoverToken = null;
        _hovered = null;
        _overlay.Children.Clear();
    }

    internal async void Hover(Destination? link, Point location)
    {
        if (link == _hovered) return;
        HideCard();
        if (link is null) return;
        _hovered = link;
        _hoverToken = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        var token = _hoverToken.Token;
        try
        {
            await Task.Delay(480, token);
            if (!Uri.TryCreate(link.Address, UriKind.Absolute, out var url))
            {
                ShowCard(new(link.Address.StartsWith('#') ? "В документе" : "Локальная ссылка",
                    link.Label, link.Address), location);
                return;
            }
            if (!WebPolicy.Permitted(url))
            {
                ShowCard(new("Ссылка", link.Label, "Этот адрес не поддерживается."), location);
                return;
            }
            if (!Online)
            {
                ShowCard(new(url.IdnHost, link.Title ?? link.Label, "Предпросмотр отключён в настройках сети."), location);
                return;
            }
            if (!_cards.TryGetValue(url, out var card))
            {
                ShowCard(new(url.IdnHost, link.Title ?? link.Label, "Загружаем описание…"), location);
                try
                {
                    card = await _remote.CardAsync(url, token);
                    if (token.IsCancellationRequested) return;
                    if (_cards.Count >= 128) _cards.Clear();
                    _cards[url] = card;
                }
                catch (Exception) when (!token.IsCancellationRequested)
                {
                    card = new(url.IdnHost, link.Title ?? link.Label, "Описание страницы недоступно.");
                }
            }
            if (!token.IsCancellationRequested) ShowCard(card, location);
        }
        catch (Exception) when (token.IsCancellationRequested) { }
        catch (Exception) { HideCard(); }
    }

    void ShowCard(LinkCard card, Point location)
    {
        var p = _palette;
        var stack = new StackPanel { Spacing = 5 };
        var host = p.Label(card.Host, 12, p.Accent);
        host.TextTrimming = TextTrimming.CharacterEllipsis;
        stack.Children.Add(host);
        var title = p.Label(card.Title, 16, p.Title);
        title.FontWeight = FontWeight.SemiBold;
        title.MaxLines = 2;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.TextWrapping = TextWrapping.Wrap;
        stack.Children.Add(title);
        if (!string.IsNullOrEmpty(card.Description))
        {
            var body = p.Label(card.Description, 14, p.Muted);
            body.MaxLines = 4;
            body.LineHeight = 20;
            body.TextWrapping = TextWrapping.Wrap;
            body.TextTrimming = TextTrimming.CharacterEllipsis;
            stack.Children.Add(body);
        }
        var box = new Border
        {
            Width = Math.Min(334, Math.Max(100, Bounds.Width - 36)),
            Padding = new(15, 13), CornerRadius = new(10), Background = p.Card, BorderBrush = p.Line,
            BorderThickness = new(1), BoxShadow = BoxShadows.Parse("0 5 18 0 #20000000"), Child = stack
        };
        _overlay.Children.Clear();
        _overlay.Children.Add(box);
        box.Measure(new Size(box.Width, double.PositiveInfinity));
        var height = box.DesiredSize.Height;
        Canvas.SetLeft(box, Math.Clamp(location.X - 26, 12, Math.Max(12, Bounds.Width - box.Width - 12)));
        Canvas.SetTop(box, location.Y + height + 32 < Bounds.Height ? location.Y + 22 : Math.Max(12, location.Y - height - 19));
    }

    internal async void Follow(Destination link, Control source)
    {
        HideCard();
        var address = link.Address;
        if (address.StartsWith('#')) { Jump(address[1..]); return; }
        if (!Uri.TryCreate(address, UriKind.Absolute, out var url))
        {
            var file = _document?.ResolveLocal(address, false);
            if (file is null) { Notify("Доступны только соседние Markdown-файлы и ссылки на заголовки."); return; }
            await OpenAsync(file, true, address.Split('#', 2).ElementAtOrDefault(1));
            return;
        }
        if (!WebPolicy.Permitted(url)) { Notify("Этот адрес не поддерживается."); return; }
        if (!Online) { Notify("Сеть отключена для этого документа."); return; }

        var prompt = new Flyout();
        var p = _palette;
        var heading = p.Label("Открыть в браузере?", 16, p.Title);
        heading.FontWeight = FontWeight.SemiBold;
        var display = new UriBuilder(url) { Host = url.IdnHost };
        var target = p.Label(display.Uri.AbsoluteUri, 13, p.Muted);
        target.TextWrapping = TextWrapping.Wrap;
        target.MaxLines = 5;
        target.TextTrimming = TextTrimming.CharacterEllipsis;
        var current = _document;
        var yes = p.Button("Открыть", "В системном браузере", async () =>
        {
            prompt.Hide();
            try
            {
                if (!await WebPolicy.CanOpenAsync(url, _lifetime.Token))
                {
                    Notify("Переход по этому адресу недоступен.");
                    return;
                }
                if (_document != current || !Online || _lifetime.IsCancellationRequested) return;
                if (!await Launcher.LaunchUriAsync(url)) Notify("Не удалось открыть браузер.");
            }
            catch (Exception) { Notify("Не удалось открыть браузер."); }
        }, true);
        prompt.Content = new StackPanel
        {
            Width = 286, Spacing = 10, Children =
            {
                heading, target, Row(7, yes, p.Button("Отмена", "Закрыть", prompt.Hide))
            }
        };
        prompt.ShowAt(source);
    }
}
