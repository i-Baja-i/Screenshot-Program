using System.Windows.Input;

namespace ScreenGrabber.Windows;

internal readonly record struct Shortcut(ModifierKeys Modifiers, Key Key)
{
	public bool IsValid()
	{
		return Enum.IsDefined(Key) && KeyInterop.VirtualKeyFromKey(Key) != 0;
	}

	public static bool IsModifier(Key key)
	{
		return key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
			or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin;
	}

	public override string ToString()
	{
		string label = "";
		if (Modifiers.HasFlag(ModifierKeys.Control))
			label += "Ctrl + ";
		if (Modifiers.HasFlag(ModifierKeys.Alt))
			label += "Alt + ";
		if (Modifiers.HasFlag(ModifierKeys.Shift))
			label += "Shift + ";
		if (Modifiers.HasFlag(ModifierKeys.Windows))
			label += "Win + ";
		if (Key == Key.PrintScreen)
			return label + "Print Screen";
		return label + new KeyConverter().ConvertToString(Key);
	}
}
