namespace Content.Client.CriminalRecords;

public sealed partial class CriminalRecordsConsoleWindow
{
    private void CloseRecord()
    {
        _selectedRecord = null;
        _reasonDialog?.Close();
        OnHistoryClosed?.Invoke();
        PersonContainer.Visible = false;
        RecordUnselected.Visible = true;
    }
}
