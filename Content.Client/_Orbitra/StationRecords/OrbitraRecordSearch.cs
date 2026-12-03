using Robust.Client.UserInterface.Controls;

namespace Content.Client._Orbitra.StationRecords;

/// <summary>Сохраняет ещё не отправленный поиск при обновлениях списка и карточки сотрудника.</summary>
public sealed class OrbitraRecordSearch : LineEdit
{
    private string _applied = string.Empty;

    public void SetAppliedFilter(string? value)
    {
        value ??= string.Empty;
        if (value == _applied)
            return;

        _applied = value;
        Text = value;
    }
}
