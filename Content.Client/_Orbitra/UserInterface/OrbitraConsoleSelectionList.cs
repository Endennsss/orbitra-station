using System.Linq;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;

namespace Content.Client._Orbitra.UserInterface;

/// <summary>Сохраняет прокрутку и выделение строк по ключам при обновлении списка с консоли.</summary>
public sealed class OrbitraConsoleSelectionList : ItemList
{
    private bool _updating;

    /// <summary>Выбранная пользователем строка или null при снятии выделения.</summary>
    public event Action<Item?>? RowActivated;
    /// <summary>Позволяет открывать уже выбранную строку повторным нажатием.</summary>
    public Func<bool>? ReopenSelected { get; set; }

    public OrbitraConsoleSelectionList()
    {
        AddStyleClass("OrbitraConsoleList");
        OnItemSelected += args =>
        {
            if (!_updating)
                RowActivated?.Invoke(this[args.ItemIndex]);
        };
        OnItemDeselected += _ =>
        {
            // При переходе на соседнюю строку ItemList сначала снимает прежнее выделение.
            if (!_updating && !this.Any(item => item.Selected))
                RowActivated?.Invoke(null);
        };
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        if (args.Function == EngineKeyFunctions.UIClick && ReopenSelected?.Invoke() == true)
        {
            foreach (var item in this)
            {
                if (!item.Selected || item.Region?.Contains(args.RelativePixelPosition) != true)
                    continue;

                RowActivated?.Invoke(item);
                args.Handle();
                return;
            }
        }

        base.KeyBindDown(args);
    }

    /// <summary>Синхронизирует строки с источником, сохраняя идентичность и позицию списка.</summary>
    public void SetRows<T>(IEnumerable<(T Id, string Label)> rows, T? selected) where T : struct, IComparable<T>
    {
        var items = rows.Select(row => new Item(this)
        {
            Text = row.Label,
            TooltipText = row.Label,
            Metadata = row.Id,
        }).ToList();

        static int Compare(Item a, Item b)
        {
            var byText = string.Compare(a.Text, b.Text, StringComparison.CurrentCulture);
            return byText != 0 ? byText : ((T) a.Metadata!).CompareTo((T) b.Metadata!);
        }

        items.Sort(Compare);
        _updating = true;
        try
        {
            SetItems(items, Compare);
            foreach (var item in this)
                item.Selected = selected.HasValue && ((T) item.Metadata!).Equals(selected.Value);
        }
        finally
        {
            _updating = false;
        }
    }

    /// <summary>Добавляет номер дела в подпись, когда несколько сотрудников носят одинаковое имя.</summary>
    public void SetRecords(Dictionary<uint, string>? records, uint? selected)
    {
        if (records == null)
        {
            Clear();
            return;
        }

        var rows = records.GroupBy(pair => pair.Value)
            .SelectMany(group => group.Select(pair => (pair.Key, group.Count() == 1
                ? pair.Value
                : Loc.GetString("orbitra-console-record-number", ("name", pair.Value), ("id", pair.Key.ToString())))));
        SetRows(rows, selected);
    }
}
