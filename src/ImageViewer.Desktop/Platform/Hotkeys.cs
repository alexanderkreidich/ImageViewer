using Avalonia.Input;
using ImageViewer.Core.Commands;

namespace ImageViewer.Desktop.Platform;

/// <summary>Находит команду по нажатой клавише.</summary>
internal static class Hotkeys
{
    private static readonly Dictionary<(Key, KeyModifiers), ViewerCommand> Commands = ViewerCommands.All
        .SelectMany(command => command.Gestures, (command, gesture) => (Gesture: Parse(gesture), Command: command))
        .ToDictionary(pair => (pair.Gesture.Key, pair.Gesture.KeyModifiers), pair => pair.Command);

    public static ViewerCommand? Find(KeyEventArgs e)
    {
        var modifiers = e.KeyModifiers;
        if (OperatingSystem.IsMacOS() && modifiers.HasFlag(KeyModifiers.Meta))
        {
            modifiers = (modifiers & ~KeyModifiers.Meta) | KeyModifiers.Control;
        }

        // В русской раскладке клавиша A даёт «ф», поэтому команду ищем по месту клавиши.
        var key = e.KeySymbol is [> '\x7F'] ? e.PhysicalKey.ToQwertyKey() : e.Key;
        return Commands.GetValueOrDefault((key, modifiers));
    }

    /// <summary>Разбирает запись вида «Ctrl+O», «+» или «Shift++».</summary>
    public static KeyGesture Parse(string gesture)
    {
        var modifiers = KeyModifiers.None;
        var key = gesture;
        while (key.IndexOf('+') is var plus and > 0)
        {
            modifiers |= key[..plus] switch
            {
                "Ctrl" => KeyModifiers.Control,
                "Shift" => KeyModifiers.Shift,
                var other => throw new FormatException($"Неизвестный модификатор {other} в «{gesture}»."),
            };
            key = key[(plus + 1)..];
        }

        return new KeyGesture(
            key switch
            {
                "+" => Key.OemPlus,
                "-" => Key.OemMinus,
                [>= '0' and <= '9'] => Key.D0 + (key[0] - '0'),
                _ => Enum.Parse<Key>(key),
            },
            modifiers);
    }
}
