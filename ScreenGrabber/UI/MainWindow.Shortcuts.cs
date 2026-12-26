using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using ScreenGrabber.Capture;
using ScreenGrabber.Windows;

namespace ScreenGrabber.UI;

public partial class MainWindow
{
	const string DefaultHint = "Click a field and press any key or combination.";
	Button? editing;
	Key pendingModifier;

	void RegisterShortcuts()
	{
		var handle = new WindowInteropHelper(this).Handle;
		shortcuts = new Shortcuts(handle, OnShortcut);

		foreach (Mode mode in Enum.GetValues<Mode>())
			shortcuts.TrySet(mode, settings.GetShortcut(mode));

		DisplayKeys();
	}

	async void OnShortcut(Mode mode, Shortcut key)
	{
		if (editing != null)
			ChangeKey(editing, key);
		else
			await RunCapture(mode);
	}

	void DisplayKeys()
	{
		KeyHint.Text = DefaultHint;
		Status.Text = "Closing this window keeps ScreenGrabber in the tray.";
		DisplayKey(BindArea, ClearArea, AreaKey);
		DisplayKey(BindWindow, ClearWindow, WindowKey);
		DisplayKey(BindActive, ClearActive, ActiveKey);
	}

	void DisplayKey(Button field, Button clear, TextBlock label)
	{
		Mode mode = (Mode)field.Tag;
		Shortcut? key = settings.GetShortcut(mode);
		string? text = key?.ToString();
		field.Content = text ?? "Unassigned";
		clear.IsEnabled = key.HasValue;
		label.Text = text ?? "";

		if (key.HasValue && shortcuts?.IsRegistered(mode) == false)
		{
			label.Text = "Unavailable";
			field.Content = text + " (in use)";
			Status.Text = "A shortcut is unavailable. Choose a different one in Settings.";
		}
	}

	void FinishEditing()
	{
		editing = null;
		pendingModifier = Key.None;
		DisplayKeys();
	}

	void EditKey(object sender, RoutedEventArgs e)
	{
		if (editing == sender)
		{
			FinishEditing();
			return;
		}

		editing = (Button)sender;
		editing.Focus();
		editing.Content = "Press keys...";
		KeyHint.Text = "Press any key or combination. Click the field again to cancel.";
	}

	void EndEdit(object sender, KeyboardFocusChangedEventArgs e)
	{
		if (editing == sender)
			FinishEditing();
	}

	void ClearKey(object sender, RoutedEventArgs e)
	{
		ChangeKey((Button)sender, null);
	}

	void ChangeKey(Button field, Shortcut? key)
	{
		if (shortcuts == null)
			return;

		Mode mode = (Mode)field.Tag;
		Shortcut? previous = settings.GetShortcut(mode);
		if (!shortcuts.TrySet(mode, key))
		{
			FinishEditing();
			KeyHint.Text = "Shortcut unavailable. Choose another key or combination.";
			return;
		}

		if (!SaveSettings(settings.WithShortcut(mode, key)))
			shortcuts.TrySet(mode, previous);

		FinishEditing();
	}

	protected override void OnPreviewKeyDown(KeyEventArgs e)
	{
		if (editing == null)
		{
			base.OnPreviewKeyDown(e);
			return;
		}

		e.Handled = true;
		Key key = e.Key == Key.System ? e.SystemKey : e.Key;

		if (e.IsRepeat)
			return;
		if (Shortcut.IsModifier(key))
		{
			pendingModifier = key;
			return;
		}

		ChangeKey(editing, new Shortcut(Keyboard.Modifiers, key));
	}

	protected override void OnPreviewKeyUp(KeyEventArgs e)
	{
		Key key = e.Key == Key.System ? e.SystemKey : e.Key;
		bool modifierReleased = pendingModifier != Key.None && key == pendingModifier;
		if (editing != null && (key == Key.PrintScreen || modifierReleased))
		{
			e.Handled = true;
			ChangeKey(editing, new Shortcut(Keyboard.Modifiers, key));
			return;
		}
		base.OnPreviewKeyUp(e);
	}

	protected override void OnDeactivated(EventArgs e)
	{
		if (editing != null)
			FinishEditing();
		base.OnDeactivated(e);
	}
}
