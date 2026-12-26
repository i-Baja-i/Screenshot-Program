using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ScreenGrabber.Windows;

internal readonly record struct Target(nint Handle, Rectangle Bounds, string Application);

internal static class Desktop
{
	const int ExtendedStyle = -20;
	const int ToolWindow = 0x80;
	const int NoActivate = 0x08000000;
	const int FrameBounds = 9;
	const int Cloaked = 14;

	[StructLayout(LayoutKind.Sequential)]
	struct Rect
	{
		public int Left, Top, Right, Bottom;
	}

	delegate bool Visitor(nint hwnd, nint context);
	[DllImport("user32")] static extern bool EnumWindows(Visitor visit, nint context);
	[DllImport("user32")] static extern bool IsWindowVisible(nint hwnd);
	[DllImport("user32")] static extern bool IsIconic(nint hwnd);
	[DllImport("user32")] static extern int GetWindowLongW(nint hwnd, int index);
	[DllImport("user32")] static extern uint GetWindowThreadProcessId(nint hwnd, out int pid);
	[DllImport("user32")] static extern bool GetWindowRect(nint hwnd, out Rect rect);
	[DllImport("user32")] static extern nint GetShellWindow();
	[DllImport("user32")] static extern nint GetForegroundWindow();
	[DllImport("user32")] internal static extern bool SetForegroundWindow(nint hwnd);
	[DllImport("dwmapi")] static extern int DwmGetWindowAttribute(nint hwnd, int attribute, out Rect rect, int size);
	[DllImport("dwmapi")] static extern int DwmGetWindowAttribute(nint hwnd, int attribute, out int value, int size);
	[DllImport("dwmapi")] internal static extern int DwmFlush();
	[DllImport("user32")] internal static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);
	[DllImport("user32")] internal static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
	[DllImport("user32")] internal static extern bool UnregisterHotKey(nint hwnd, int id);

	public static Rectangle Bounds => SystemInformation.VirtualScreen;

	static string ProcessName(int pid)
	{
		try
		{
			using var process = Process.GetProcessById(pid);
			return process.ProcessName;
		}
		catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
		{
			return "Unknown";
		}
	}

	public static Target? Describe(nint hwnd, bool skipTools = false, Dictionary<int, string>? names = null)
	{
		if (hwnd == 0 || hwnd == GetShellWindow() || !IsWindowVisible(hwnd) || IsIconic(hwnd))
			return null;

		GetWindowThreadProcessId(hwnd, out int pid);
		if (pid == Environment.ProcessId || pid == 0)
			return null;
		if (skipTools && (GetWindowLongW(hwnd, ExtendedStyle) & (ToolWindow | NoActivate)) != 0)
			return null;
		if (DwmGetWindowAttribute(hwnd, Cloaked, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
			return null;

		// baj@ DWM excludes invisible resize borders.
		if (DwmGetWindowAttribute(hwnd, FrameBounds, out Rect r, Marshal.SizeOf<Rect>()) != 0 && !GetWindowRect(hwnd, out r))
			return null;
		var rect = Rectangle.Intersect(Bounds, Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom));
		if (rect.Width < 1 || rect.Height < 1)
			return null;
		if (names == null)
			return new Target(hwnd, rect, ProcessName(pid));

		if (!names.TryGetValue(pid, out string? name))
		{
			name = ProcessName(pid);
			names.Add(pid, name);
		}
		return new Target(hwnd, rect, name);
	}

	public static List<Target> Windows()
	{
		var windows = new List<Target>();
		var names = new Dictionary<int, string>();
		EnumWindows((handle, _) =>
		{
			if (Describe(handle, skipTools: true, names: names) is Target target)
				windows.Add(target);
			return true;
		}, 0);
		return windows;
	}

	public static Target? Active() => Describe(GetForegroundWindow());

	public static bool IsForeground(Target target)
	{
		return target.Handle == GetForegroundWindow();
	}

	public static bool IsExposed(Target target)
	{
		foreach (var window in Windows())
		{
			if (window.Handle == target.Handle)
				return true;
			if (window.Bounds.IntersectsWith(target.Bounds))
				return false;
		}
		return false;
	}

	public static Point Center(Rectangle rect) => new(rect.Left + rect.Width / 2, rect.Top + rect.Height / 2);

	public static Target? At(IEnumerable<Target> windows, Point point)
	{
		foreach (var window in windows)
			if (window.Bounds.Contains(point))
				return window;
		return null;
	}

	public static Bitmap Grab(Rectangle bounds, PixelFormat format = PixelFormat.Format32bppRgb)
	{
		var bitmap = new Bitmap(bounds.Width, bounds.Height, format);
		try
		{
			using var canvas = Graphics.FromImage(bitmap);
			canvas.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
			return bitmap;
		}
		catch
		{
			bitmap.Dispose();
			throw;
		}
	}
}
