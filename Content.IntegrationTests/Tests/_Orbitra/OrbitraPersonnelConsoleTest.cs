using System.Collections.Generic;
using System.Linq;
using Content.Client._Orbitra.UserInterface;
using Content.Client.StationRecords;
using Content.IntegrationTests.Fixtures;
using Content.Shared.StationRecords;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._Orbitra;

public sealed class OrbitraPersonnelConsoleTest : GameTest
{
    [Test]
    public async Task DuplicateNamesAndFilteredRecordsStayBoundToTheirKeys()
    {
        await Client.WaitAssertion(() =>
        {
            using var window = new GeneralStationRecordConsoleWindow();
            var list = window.FindControl<OrbitraConsoleSelectionList>("RecordListing");
            var details = window.FindControl<Control>("RecordContainer");
            var search = window.FindControl<LineEdit>("StationRecordsFiltersValue");
            var listing = new Dictionary<uint, string> { [1] = "Taylor", [2] = "Taylor" };
            var record = new GeneralStationRecord { Name = "Taylor", Species = "Human", JobTitle = "Engineer" };
            var filter = new StationRecordsFilter(StationRecordFilterType.Name, "Taylor");
            var changes = 0;
            window.OnKeySelected += _ => changes++;

            window.UpdateState(2, record, listing, filter, true);
            Assert.That(list.Count, Is.EqualTo(2));
            Assert.That(list[0].Text, Is.Not.EqualTo(list[1].Text));
            Assert.That(list.Single(i => i.Selected).Metadata, Is.EqualTo(2u));
            Assert.That(details.Visible, Is.True);

            search.Text = "unsigned draft";
            listing.Remove(1);
            window.UpdateState(2, record, listing, filter, true);
            Assert.That(list.Single().Metadata, Is.EqualTo(2u));
            Assert.That(list.Single().Selected, Is.True);
            Assert.That(search.Text, Is.EqualTo("unsigned draft"));

            listing.Clear();
            window.UpdateState(2, record, listing, filter, true);
            Assert.That(list.Count, Is.Zero);
            Assert.That(details.Visible, Is.False);
            Assert.That(details.ChildCount, Is.Zero);
            Assert.That(changes, Is.Zero);
        });
    }
}
