using System.Numerics;
using Content.Client.RichText;
using Content.Client.UserInterface.RichText;
using Content.Shared.MassMedia.Systems;
using Robust.Client.UserInterface.RichText;
using Robust.Shared.Utility;

namespace Content.Client.MassMedia.Ui;

public sealed partial class NewsWriterMenu
{
    private static readonly Vector2 EmptySize = new(500, 200);
    private static readonly Vector2 FirstDraftSize = new(500, 420);
    private NewsArticle[] _edition = [];
    private bool _receivedEdition;
    private int _selected = -1;
    private bool _hasDraft;
    private int _cooldownSeconds = -1;

    private void UpdateEdition(NewsArticle[] articles)
    {
        if (!_receivedEdition && articles.Length == 0)
            SetSize = EmptySize;
        else if (_edition.Length == 0 && articles.Length > 0 && (SetSize == EmptySize || SetSize == FirstDraftSize))
            SetSize = new Vector2(760, 480);
        _receivedEdition = true;

        NewsArticle? previous = _selected >= 0 ? _edition[_selected] : null;
        _edition = articles;
        ArticlesContainer.DisposeAllChildren();
        ArticleCount.Text = Loc.GetString("news-write-ui-article-count-text", ("count", articles.Length));
        EmptyEdition.Visible = articles.Length == 0;
        Edition.DetailsAvailable = articles.Length != 0;
        _selected = -1;

        for (var i = articles.Length - 1; i >= 0; i--)
        {
            var article = articles[i];
            var card = new NewsArticleCard
            {
                Title = article.Title,
                Author = article.Author ?? Loc.GetString("news-read-ui-no-author"),
                PublicationTime = article.ShareTime,
                ArticleNumber = i,
            };
            card.ReadPressed += () =>
            {
                SelectArticle(card.ArticleNumber);
                Edition.ShowDetails();
            };
            card.OnDeletePressed += () => DeleteButtonPressed?.Invoke(card.ArticleNumber);
            ArticlesContainer.AddChild(card);
            if (previous is { } old && article.ShareTime == old.ShareTime && article.Title == old.Title &&
                article.Author == old.Author && article.Content == old.Content)
                _selected = i;
        }

        if (articles.Length > 0)
            SelectArticle(_selected >= 0 ? _selected : articles.Length - 1);
    }

    private void SelectArticle(int index)
    {
        _selected = index;
        foreach (NewsArticleCard card in ArticlesContainer.Children)
            card.Selected = card.ArticleNumber == index;
        var article = _edition[index];
        Headline.SetMessage(article.Title);
        var author = article.Author ?? Loc.GetString("news-read-ui-no-author");
        Byline.SetMessage($"{author}   {article.ShareTime:hh\\:mm\\:ss}");
        ArticleBody.SetMessage(FormattedMessage.FromMarkupPermissive(article.Content), UserFormattableTags.BaseAllowedTags);
    }

    private void UpdateCreateButton()
    {
        var seconds = _nextPublish is { } next ? Math.Max(0, (int) Math.Ceiling((next - _gameTiming.CurTime).TotalSeconds)) : 0;
        if (seconds == _cooldownSeconds)
            return;
        _cooldownSeconds = seconds;
        ButtonCreate.Text = seconds > 0
            ? Loc.GetString("orbitra-console-news-wait", ("time", TimeSpan.FromSeconds(seconds).ToString(@"mm\:ss")))
            : Loc.GetString(_hasDraft ? "orbitra-console-news-draft" : "orbitra-console-news-create");
    }
}
