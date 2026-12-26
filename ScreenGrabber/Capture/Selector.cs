using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using ScreenGrabber.Windows;

namespace ScreenGrabber.Capture;

internal sealed class Selector : Form
{
	readonly Bitmap screen;
	readonly Rectangle desktop;
	readonly List<Target> windows;
	readonly bool windowMode;
	readonly SolidBrush shade = new(Color.FromArgb(112, 14, 15, 17));
	readonly SolidBrush fill = new(Color.FromArgb(27, 28, 31));
	readonly Pen line = new(Color.FromArgb(135, Color.White));
	readonly Pen outline = new(Color.FromArgb(242, 205, 137)) { Alignment = PenAlignment.Inset };
	readonly Region dirty = new();
	Font? hintFont;
	string hint = "";
	Rectangle box;
	Point? anchor;
	Point pointer;
	bool ready;

	Rectangle selection;
	public Target? SelectedWindow { get; private set; }

	public Selector(Bitmap screen, Rectangle desktop, List<Target> windows, bool windowMode)
	{
		this.screen = screen;
		this.desktop = desktop;
		this.windows = windows;
		this.windowMode = windowMode;
		FormBorderStyle = FormBorderStyle.None;
		StartPosition = FormStartPosition.Manual;
		AutoScaleMode = AutoScaleMode.None;
		ShowInTaskbar = false;
		TopMost = true;
		SetStyle(ControlStyles.Opaque, true);
		Bounds = desktop;
		Cursor = windowMode ? Cursors.Hand : Cursors.Cross;
		Text = "ScreenGrabber capture";
	}

	protected override void OnShown(EventArgs e)
	{
		base.OnShown(e);
		Desktop.SetWindowPos(Handle, -1, desktop.X, desktop.Y, desktop.Width, desktop.Height, 0);
		Activate();
		SizeTools();
		ready = true;
		UpdateSelection(PointToClient(Cursor.Position));
	}

	void SizeTools()
	{
		float scale = DeviceDpi / 96f;
		outline.Width = 2 * scale;
		hint = "";
		hintFont?.Dispose();
		hintFont = new Font("Segoe UI", 14 * scale, FontStyle.Bold, GraphicsUnit.Pixel);
	}

	protected override void OnDpiChanged(DpiChangedEventArgs e)
	{
		base.OnDpiChanged(e);
		if (!ready)
			return;

		SizeTools();
		UpdateSelection(PointToClient(Cursor.Position));
		Invalidate();
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			shade.Dispose();
			fill.Dispose();
			line.Dispose();
			outline.Dispose();
			hintFont?.Dispose();
			dirty.Dispose();
		}
		base.Dispose(disposing);
	}

	protected override void OnDeactivate(EventArgs e)
	{
		base.OnDeactivate(e);
		if (ready && DialogResult == DialogResult.None)
			DialogResult = DialogResult.Cancel;
	}

	protected override bool ProcessCmdKey(ref Message msg, Keys key)
	{
		if ((key & Keys.KeyCode) != Keys.Escape)
			return base.ProcessCmdKey(ref msg, key);
		DialogResult = DialogResult.Cancel;
		return true;
	}

	public Shot CropArea()
	{
		var bounds = selection;
		bounds.Offset(desktop.Location);
		Point center = Desktop.Center(bounds);
		string app = Desktop.At(windows, center)?.Application ?? "Desktop";

		return new Shot(screen.Clone(selection, screen.PixelFormat), bounds, app);
	}

	internal static Rectangle Drag(Point start, Point end)
	{
		int left = Math.Min(start.X, end.X);
		int top = Math.Min(start.Y, end.Y);
		int right = Math.Max(start.X, end.X);
		int bottom = Math.Max(start.Y, end.Y);
		return Rectangle.FromLTRB(left, top, right, bottom);
	}

	void UpdateSelection(Point position)
	{
		var previous = selection;
		var oldPointer = pointer;
		var oldBox = box;
		pointer = new Point(Math.Clamp(position.X, 0, desktop.Width), Math.Clamp(position.Y, 0, desktop.Height));
		if (windowMode)
		{
			SelectedWindow = Desktop.At(windows, new Point(pointer.X + desktop.X, pointer.Y + desktop.Y));
			var rect = SelectedWindow?.Bounds ?? Rectangle.Empty;
			rect.Offset(-desktop.X, -desktop.Y);
			selection = rect;
		}
		else if (anchor.HasValue)
			selection = Drag(anchor.Value, pointer);

		PlaceHint();
		dirty.MakeEmpty();
		if (previous != selection)
		{
			// baj@ The overlap stays clear. Only the edges and changed shade need paint.
			int pad = (int)Math.Ceiling(outline.Width) + 1;
			dirty.Union(Rectangle.Inflate(previous, 1, 1));
			dirty.Union(Rectangle.Inflate(selection, 1, 1));
			var overlap = Rectangle.Intersect(previous, selection);
			if (overlap.Width > 2 * pad && overlap.Height > 2 * pad)
				dirty.Exclude(Rectangle.Inflate(overlap, -pad, -pad));
		}

		MarkCrosshair(previous, oldPointer);
		MarkCrosshair(selection, pointer);
		dirty.Union(oldBox);
		dirty.Union(box);
		Invalidate(dirty);
	}

	void MarkCrosshair(Rectangle rect, Point at)
	{
		if (windowMode || (rect.Width > 0 && rect.Height > 0))
			return;

		dirty.Union(new Rectangle(at.X - 1, 0, 3, Height));
		dirty.Union(new Rectangle(0, at.Y - 1, Width, 3));
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		if (e.Button == MouseButtons.Right)
			DialogResult = DialogResult.Cancel;
		if (e.Button != MouseButtons.Left)
			return;
		Capture = true;
		anchor = e.Location;
		UpdateSelection(e.Location);
	}

	protected override void OnMouseMove(MouseEventArgs e) => UpdateSelection(e.Location);

	protected override void OnMouseUp(MouseEventArgs e)
	{
		if (e.Button != MouseButtons.Left || !anchor.HasValue)
			return;
		UpdateSelection(e.Location);
		Capture = false;
		anchor = null;
		if (selection.Width > 0 && selection.Height > 0)
		{
			DialogResult = DialogResult.OK;
			if (SelectedWindow is Target target)
				Desktop.SetForegroundWindow(target.Handle);
		}
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		var g = e.Graphics;
		var clip = e.ClipRectangle;
		g.DrawImage(screen, clip, clip, GraphicsUnit.Pixel);
		var r = selection;
		var state = g.Save();
		g.ExcludeClip(r);
		g.FillRectangle(shade, clip);
		g.Restore(state);
		if (r.Width > 0 && r.Height > 0)
			g.DrawRectangle(outline, r);
		else if (!windowMode)
		{
			g.DrawLine(line, pointer.X, 0, pointer.X, Height);
			g.DrawLine(line, 0, pointer.Y, Width, pointer.Y);
		}

		if (hintFont != null && clip.IntersectsWith(box))
		{
			g.FillRectangle(fill, box);
			TextRenderer.DrawText(g, hint, hintFont, box, Color.White, TextFormatFlags.HorizontalCenter |
				TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
		}
	}

	string SelectionLabel()
	{
		if (selection.Width == 0 || selection.Height == 0)
			return windowMode ? "Click a window" : "Drag to capture";

		string size = $"{selection.Width} × {selection.Height} px";
		if (SelectedWindow is Target window)
			return $"{window.Application}    {size}";

		return size;
	}

	void PlaceHint()
	{
		string label = SelectionLabel() + "     Esc to cancel";
		if (label != hint)
		{
			hint = label;
			var size = TextRenderer.MeasureText(hint, hintFont);
			box.Size = new Size(size.Width + 22, size.Height + 16);
		}
		box.Location = new Point(pointer.X + 18, pointer.Y + 22);
		var monitor = Screen.FromPoint(PointToScreen(pointer)).Bounds;
		monitor.Offset(-desktop.X, -desktop.Y);
		if (box.Right > monitor.Right)
			box.X = Math.Max(monitor.Left, pointer.X - box.Width - 14);
		if (box.Bottom > monitor.Bottom)
			box.Y = pointer.Y - box.Height - 16;
	}
}
