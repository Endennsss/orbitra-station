using Robust.Client.UserInterface;

namespace Content.Client.Access.UI;

public sealed partial class IdCardConsoleWindow
{
    private void InitializeAccessSearch()
    {
        _accessButtons.HorizontalAlignment = HAlignment.Stretch;
        _accessButtons.Columns = 1;
        foreach (var button in _accessButtons.ButtonsList.Values)
        {
            button.HorizontalExpand = true;
            button.ClipText = true;
            button.ToolTip = button.Text;
            button.AddStyleClass("OrbitraConsoleRow");
        }

        AccessScroller.OnResized += () =>
        {
            var columns = Math.Clamp((int) (AccessScroller.Width / 180), 1, 4);
            if (_accessButtons.Columns != columns)
                _accessButtons.Columns = columns;
        };
        AccessSearch.OnTextChanged += _ => FilterAccess();
        FilterAccess();
    }

    private void FilterAccess()
    {
        var any = false;
        var query = AccessSearch.Text.Trim();
        foreach (var button in _accessButtons.ButtonsList.Values)
        {
            button.Visible = button.ToolTip?.Contains(query, StringComparison.CurrentCultureIgnoreCase) == true;
            any |= button.Visible;
        }

        NoAccessMatches.Visible = !any;
        AccessScroller.Visible = any;
    }
}
