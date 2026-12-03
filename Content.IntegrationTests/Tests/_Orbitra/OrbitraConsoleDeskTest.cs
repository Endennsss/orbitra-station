using System;
using System.Numerics;
using Content.Client._Orbitra.UserInterface;
using Content.Client.MassMedia.Ui;
using Content.Client.Cargo.UI;
using Content.Shared.Cargo;
using Content.Shared.Cargo.Components;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Content.IntegrationTests.Fixtures;
using Content.Shared.MassMedia.Systems;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Maths;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._Orbitra;

public sealed class OrbitraConsoleDeskTest : GameTest
{
    [Test]
    public async Task CompactNavigationKeepsControlsAndFitsBothWidePanes()
    {
        await Client.WaitAssertion(() =>
        {
            using var pages = new OrbitraConsolePages { DetailsFirstWide = true, DetailLabel = "Map" };
            var search = new LineEdit { Text = "Taylor", HorizontalExpand = true, VerticalExpand = true };
            var map = new Control { SizeFlagsStretchRatio = 2, VerticalExpand = true };
            pages.AddChild(search);
            pages.AddChild(map);

            void Layout(float width)
            {
                var size = new Vector2(width, 320);
                pages.Measure(size);
                pages.Arrange(UIBox2.FromDimensions(Vector2.Zero, size));
            }

            Layout(900);
            Assert.That(map.Rect.Right, Is.LessThan(search.Rect.Left));
            Assert.That(map.Width, Is.GreaterThan(search.Width));
            pages.Arrange(UIBox2.FromDimensions(0, 0, 400, 320));
            Assert.That(search.Visible && !map.Visible, Is.True);
            pages.ShowDetails();
            Layout(400);
            Assert.That(map.Visible && !search.Visible, Is.True);
            Assert.That(map.Width, Is.EqualTo(400));
            pages.ShowList();
            Layout(400);
            Assert.That(search.Visible && search.Text == "Taylor", Is.True);

            pages.DetailsAvailable = false;
            Layout(900);
            Assert.That(map.Visible, Is.False);
            Assert.That(search.Width, Is.EqualTo(900));
        });
    }

    [Test]
    public async Task ApprovedOrdersMoveFromRequestsToReadOnlyQueue()
    {
        await Client.WaitAssertion(() =>
        {
            var owner = CEntMan.SpawnEntity(null, MapCoordinates.Nullspace);
            try
            {
                CEntMan.EnsureComponent<CargoOrderConsoleComponent>(owner);
                using var desk = new CargoConsoleMenu(owner, CEntMan, CProtoMan, CEntMan.System<SpriteSystem>());
                var order = new CargoOrderData(1, "FoodPizza", 2, "Taylor", "", "Cargo");
                var pending = desk.FindControl<BoxContainer>("Requests");
                var approved = desk.FindControl<BoxContainer>("ApprovedOrders");
                desk.PopulateOrders([order]);
                Assert.That(pending.ChildCount, Is.EqualTo(1));
                Assert.That(approved.ChildCount, Is.Zero);
                order.Approved = true;
                desk.PopulateOrders([order]);
                Assert.That(pending.ChildCount, Is.Zero);
                Assert.That(approved.ChildCount, Is.EqualTo(1));
                Assert.That(((CargoOrderRow) approved.GetChild(0)).Actions.Visible, Is.False);
            }
            finally
            {
                CEntMan.DeleteEntity(owner);
            }
        });
    }

    [Test]
    public async Task NewsDeskShowsEditionAndValidatesBothDraftFields()
    {
        await Client.WaitAssertion(() =>
        {
            using var desk = new NewsWriterMenu();
            var empty = desk.FindControl<RichTextLabel>("EmptyEdition");
            var pages = desk.FindControl<OrbitraConsolePages>("Edition");
            desk.UpdateUI([], true, TimeSpan.Zero, "", "");
            Assert.That(empty.Visible && !pages.DetailsAvailable, Is.True);

            var article = new NewsArticle { Title = "Station bulletin", Content = "Medical is open.", Author = "Taylor" };
            var draft = "Recovered draft";
            desk.UpdateUI([article], true, TimeSpan.Zero, draft, "First line.");
            Assert.That(empty.Visible, Is.False);
            Assert.That(desk.FindControl<RichTextLabel>("Headline").GetMessage(), Is.EqualTo(article.Title));
            Assert.That(desk.FindControl<RichTextLabel>("ArticleBody").GetMessage(), Does.Contain(article.Content));
            Assert.That(desk.ArticleEditorPanel.TitleField.Text, Is.EqualTo(draft));
            var editor = desk.ArticleEditorPanel;
            var echoed = false;
            editor.ArticleDraftUpdated += (_, _) => echoed = true;
            editor.LoadDraft(new string('a', SharedNewsSystem.MaxTitleLength + 1), "Valid body");
            Assert.That(echoed, Is.False);
            Assert.That(editor.ButtonPublish.Disabled, Is.True);
            editor.LoadDraft("OK", "   ");
            Assert.That(editor.ButtonPublish.Disabled, Is.True);
            editor.LoadDraft("OK", "Ready to print");
            Assert.That(editor.ButtonPublish.Disabled, Is.False);
            desk.UpdateUI([], true, TimeSpan.Zero, "", "");
            Assert.That(empty.Visible && !pages.DetailsAvailable, Is.True);
        });
    }
}
