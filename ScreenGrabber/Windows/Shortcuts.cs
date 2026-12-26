using System.Collections.Generic;
using System.Windows.Input;
using System.Windows.Interop;
using ScreenGrabber.Capture;

namespace ScreenGrabber.Windows;

internal sealed class Shortcuts : IDisposable
{
	const int HotKeyMessage = 0x0312;
	const uint NoRepeat = 0x4000;

	readonly HwndSource source;
	readonly Action<Mode, Shortcut> pressed;
	readonly Dictionary<int, Binding> bindings = new();

	readonly record struct Binding(Mode Mode, Shortcut Shortcut);

	public Shortcuts(nint handle, Action<Mode, Shortcut> pressed)
	{
		this.pressed = pressed;
		source = HwndSource.FromHwnd(handle);
		source.AddHook(OnMessage);
	}

	int Find(Mode mode)
	{
		foreach (var (id, binding) in bindings)
		{
			if (binding.Mode == mode)
				return id;
		}

		return 0;
	}

	public bool IsRegistered(Mode mode)
	{
		return Find(mode) != 0;
	}

	public bool TrySet(Mode mode, Shortcut? shortcut)
	{
		int previous = Find(mode);
		if (previous != 0 && bindings[previous].Shortcut == shortcut)
			return true;

		// baj@ Reserve the new key before releasing the old one.
		if (shortcut is Shortcut key)
		{
			if (!key.IsValid() || bindings.Values.Any(binding => binding.Shortcut == key))
				return false;

			int id = 1;
			while (bindings.ContainsKey(id))
				id++;

			uint modifiers = NoRepeat | (uint)key.Modifiers;
			uint virtualKey = (uint)KeyInterop.VirtualKeyFromKey(key.Key);
			if (!Desktop.RegisterHotKey(source.Handle, id, modifiers, virtualKey))
				return false;

			bindings.Add(id, new Binding(mode, key));
		}

		if (previous != 0)
		{
			Desktop.UnregisterHotKey(source.Handle, previous);
			bindings.Remove(previous);
		}
		return true;
	}

	nint OnMessage(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
	{
		if (message == HotKeyMessage && bindings.TryGetValue((int)wParam, out var binding))
		{
			handled = true;
			pressed(binding.Mode, binding.Shortcut);
		}
		return 0;
	}

	public void Dispose()
	{
		source.RemoveHook(OnMessage);
		foreach (int id in bindings.Keys)
			Desktop.UnregisterHotKey(source.Handle, id);
		bindings.Clear();
	}
}
