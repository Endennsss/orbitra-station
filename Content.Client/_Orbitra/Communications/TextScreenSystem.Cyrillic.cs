using Robust.Shared.Utility;

namespace Content.Client.TextScreen;

public sealed partial class TextScreenSystem
{
    private static readonly ResPath LatinDisplayFont = new(TextPath);
    private static readonly ResPath CyrillicDisplayFont = new("_Orbitra/Effects/text_cyrillic.rsi");

    /// <summary>Совпадающие начертания используют штатный шрифт табло. Остальные буквы лежат в отдельном атласе.</summary>
    private static string? GetCyrillicState(char character)
    {
        return char.ToLowerInvariant(character) switch
        {
            'а' => "a", 'б' => "ru-be", 'в' => "b", 'г' => "ru-ghe", 'д' => "ru-de",
            'е' => "e", 'ё' => "ru-yo", 'ж' => "ru-zhe", 'з' => "ru-ze", 'и' => "ru-i",
            'й' => "ru-ishort", 'к' => "k", 'л' => "ru-el", 'м' => "m", 'н' => "h",
            'о' => "o", 'п' => "ru-pe", 'р' => "p", 'с' => "c", 'т' => "t", 'у' => "ru-u",
            'ф' => "ru-ef", 'х' => "x", 'ц' => "ru-tse", 'ч' => "ru-che", 'ш' => "ru-sha",
            'щ' => "ru-shcha", 'ъ' => "ru-hard", 'ы' => "ru-yeru", 'ь' => "ru-soft",
            'э' => "ru-e", 'ю' => "ru-yu", 'я' => "ru-ya",
            _ => null,
        };
    }
}
