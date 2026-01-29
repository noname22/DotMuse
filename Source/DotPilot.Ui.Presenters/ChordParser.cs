using System.Collections.Immutable;
using Avalonia.Input;

namespace DotPilot.Ui.Presenters;

public readonly record struct ShortcutBinding(ImmutableArray<KeyGesture> Gestures)
{
    public bool IsChord => Gestures.Length > 1;
}

public static class ChordParser
{
    public static ShortcutBinding? Parse(string? shortcut)
    {
        if (string.IsNullOrWhiteSpace(shortcut))
            return null;

        // Split by comma for chord support (e.g., "Ctrl+K, Ctrl+C")
        var parts = shortcut.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var gestures = new List<KeyGesture>();

        foreach (var part in parts)
        {
            var gesture = ParseSingleGesture(part);
            if (gesture is null)
                return null;
            gestures.Add(gesture);
        }

        return gestures.Count > 0 ? new ShortcutBinding([.. gestures]) : null;
    }

    private static KeyGesture? ParseSingleGesture(string gesture)
    {
        if (string.IsNullOrWhiteSpace(gesture))
            return null;

        var parts = gesture.Split('+');
        var modifiers = KeyModifiers.None;
        Key key = Key.None;

        foreach (var part in parts)
        {
            var trimmed = part.Trim();
            var normalized = trimmed.ToUpperInvariant();

            switch (normalized)
            {
                case "CTRL" or "CONTROL":
                    modifiers |= KeyModifiers.Control;
                    break;
                case "ALT":
                    modifiers |= KeyModifiers.Alt;
                    break;
                case "SHIFT":
                    modifiers |= KeyModifiers.Shift;
                    break;
                case "META" or "WIN" or "CMD":
                    modifiers |= KeyModifiers.Meta;
                    break;
                default:
                    key = ParseKey(trimmed);
                    break;
            }
        }

        return key == Key.None ? null : new KeyGesture(key, modifiers);
    }

    private static Key ParseKey(string keyName)
    {
        var normalized = keyName.ToUpperInvariant();

        return normalized switch
        {
            // Special keys for plus/minus that are commonly used
            "OEMPLUS" or "PLUS" or "=" => Key.OemPlus,
            "OEMMINUS" or "MINUS" or "-" => Key.OemMinus,

            // Function keys
            "F1" => Key.F1,
            "F2" => Key.F2,
            "F3" => Key.F3,
            "F4" => Key.F4,
            "F5" => Key.F5,
            "F6" => Key.F6,
            "F7" => Key.F7,
            "F8" => Key.F8,
            "F9" => Key.F9,
            "F10" => Key.F10,
            "F11" => Key.F11,
            "F12" => Key.F12,

            // Navigation keys
            "ESC" or "ESCAPE" => Key.Escape,
            "TAB" => Key.Tab,
            "ENTER" or "RETURN" => Key.Enter,
            "SPACE" => Key.Space,
            "BACKSPACE" or "BACK" => Key.Back,
            "DELETE" or "DEL" => Key.Delete,
            "INSERT" or "INS" => Key.Insert,
            "HOME" => Key.Home,
            "END" => Key.End,
            "PAGEUP" or "PGUP" => Key.PageUp,
            "PAGEDOWN" or "PGDN" => Key.PageDown,
            "UP" => Key.Up,
            "DOWN" => Key.Down,
            "LEFT" => Key.Left,
            "RIGHT" => Key.Right,

            // Try to parse as a single letter or use Enum.TryParse
            _ => TryParseKey(keyName)
        };
    }

    private static Key TryParseKey(string keyName)
    {
        // Try single letter (A-Z)
        if (keyName.Length == 1 && char.IsLetter(keyName[0]))
        {
            var letter = char.ToUpperInvariant(keyName[0]);
            if (Enum.TryParse<Key>(letter.ToString(), out var letterKey))
                return letterKey;
        }

        // Try single digit (0-9)
        if (keyName.Length == 1 && char.IsDigit(keyName[0]) &&
            Enum.TryParse<Key>("D" + keyName[0], out var digitKey))
        {
            return digitKey;
        }

        // Fallback to enum parsing
        if (Enum.TryParse<Key>(keyName, ignoreCase: true, out var key))
            return key;

        return Key.None;
    }

    public static string GestureToString(KeyGesture gesture)
    {
        var parts = new List<string>();

        if (gesture.KeyModifiers.HasFlag(KeyModifiers.Control))
            parts.Add("Ctrl");
        if (gesture.KeyModifiers.HasFlag(KeyModifiers.Alt))
            parts.Add("Alt");
        if (gesture.KeyModifiers.HasFlag(KeyModifiers.Shift))
            parts.Add("Shift");
        if (gesture.KeyModifiers.HasFlag(KeyModifiers.Meta))
            parts.Add("Meta");

        parts.Add(KeyToString(gesture.Key));

        return string.Join("+", parts);
    }

    private static string KeyToString(Key key)
    {
        return key switch
        {
            Key.OemPlus => "OemPlus",
            Key.OemMinus => "OemMinus",
            >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(),
            >= Key.A and <= Key.Z => key.ToString(),
            >= Key.F1 and <= Key.F12 => key.ToString(),
            _ => key.ToString()
        };
    }
}
