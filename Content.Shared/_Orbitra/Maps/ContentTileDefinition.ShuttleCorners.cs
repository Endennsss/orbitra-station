namespace Content.Shared.Maps;

public sealed partial class ContentTileDefinition
{
    /// <summary>Без поворота материал занимает юго-западную половину клетки. Сканер использует тот же срез, что и спрайт.</summary>
    [DataField]
    public bool OrbitraDiagonalHull { get; private set; }
}
