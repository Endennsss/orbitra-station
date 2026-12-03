using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Orbitra.UserInterface;

internal static class OrbitraEngineeringConsole
{
    /// <summary>Сохраняет привязку кнопки к устройству, даже если во время нажатия пришёл новый порядок строк.</summary>
    internal static void SyncRows<TData, TRow>(BoxContainer table, TData[] entries,
        Func<TData, NetEntity> device, Func<TRow, NetEntity> rowDevice, Func<TData, TRow> create,
        Action<TRow, TData> update) where TRow : Control
    {
        var previous = new Dictionary<NetEntity, TRow>(table.ChildCount);
        foreach (TRow row in table.Children)
            previous.Add(rowDevice(row), row);

        for (var i = 0; i < entries.Length; i++)
        {
            var entry = entries[i];
            if (!previous.Remove(device(entry), out var row))
            {
                row = create(entry);
                table.AddChild(row);
            }
            if (table.GetChild(i) != row)
                row.SetPositionInParent(i);
            update(row, entry);
        }
        foreach (var removed in previous.Values)
            removed.Dispose();
    }

    /// <summary>Переходит к выбранной строке после раскладки списка и компактной страницы.</summary>
    internal static bool ScrollToSelection(BoxContainer table, Predicate<Control> selected)
    {
        if (!table.VisibleInTree || table.Parent is not ScrollContainer scroll)
            return false;

        foreach (var row in table.Children)
        {
            if (!row.Visible || !selected(row))
                continue;
            if (row.Height <= 0)
                return false;

            scroll.VScrollTarget = row.Position.Y;
            break;
        }

        return true;
    }
}
