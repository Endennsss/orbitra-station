using Content.Client._Orbitra.UserInterface;

namespace Content.Client.Cargo.UI;

public sealed partial class CargoConsoleMenu
{
    private (int Balance, int Limit)? _displayedFunds;

    private void UpdateBalanceDisplay(int balance, int limit)
    {
        if (_displayedFunds == (balance, limit))
            return;

        _displayedFunds = (balance, limit);
        PointsLabel.Text = Loc.GetString("cargo-console-menu-points-amount", ("amount", balance));
        TransferLimitLabel.Text = Loc.GetString("cargo-console-menu-account-action-transfer-limit", ("limit", limit));
    }

    private void InitializeOrbitraLayout()
    {
        SearchBar.MinHeight = OrbitraUiMetrics.ElementHeight;
        Categories.SetWidth = OrbitraUiMetrics.LabelWidth;
    }

    private void UpdateAccountAction()
    {
        AccountActionButton.Text = Loc.GetString(ActionOptions.ItemCount > 0 && ActionOptions.SelectedMetadata != null
            ? "cargo-console-menu-account-action-button"
            : "cargo-console-menu-account-action-option-withdraw");
    }
}
