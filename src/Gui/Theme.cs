using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace UsmModTool.Gui
{
    /// <summary>Dark and light colors for every control of a window.</summary>
    static class Theme
    {
        public static bool Dark = SystemIsDark();
        static bool SystemIsDark()
        {
            try { return (int)(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) ?? 1) == 0; }
            catch (Exception) { return false; }
        }

        static readonly Color Back = Color.FromArgb(30, 31, 36), Box = Color.FromArgb(40, 42, 49), Raised = Color.FromArgb(55, 58, 67), Edge = Color.FromArgb(78, 82, 94), Ink = Color.FromArgb(230, 231, 235), Faint = Color.FromArgb(135, 138, 148);
        public static readonly Color Accent = Color.FromArgb(200, 40, 45);
        public static Color Muted => Dark ? Faint : SystemColors.GrayText;
        public static Color ViewBack => Dark ? Color.FromArgb(24, 25, 29) : Color.FromArgb(38, 41, 48);

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr w, int a, ref int v, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr w, string app, string ids);

        public static void Apply(Form f)
        {
            int on = Dark ? 1 : 0;
            if (DwmSetWindowAttribute(f.Handle, 20, ref on, 4) != 0) DwmSetWindowAttribute(f.Handle, 19, ref on, 4);
            f.SuspendLayout();
            Paint(f);
            f.ResumeLayout();
            f.Invalidate(true);
        }

        static void Paint(Control c)
        {
            switch (c)
            {
                case Viewport v: v.BackColor = ViewBack; return;
                case Button b:
                    b.FlatStyle = Dark ? FlatStyle.Flat : FlatStyle.Standard; b.UseVisualStyleBackColor = !Dark;
                    if (Dark) { b.BackColor = Raised; b.ForeColor = Ink; b.FlatAppearance.BorderColor = Edge; b.EnabledChanged -= Dim; b.EnabledChanged += Dim; b.Paint -= Off; b.Paint += Off; Dim(b, null); } else { b.ForeColor = SystemColors.ControlText; b.EnabledChanged -= Dim; }
                    break;
                case RadioButton r when r.Appearance == Appearance.Button:
                    r.FlatStyle = FlatStyle.Flat; r.BackColor = Dark ? Box : SystemColors.ControlLight; r.ForeColor = Dark ? Ink : SystemColors.ControlText;
                    r.FlatAppearance.CheckedBackColor = Dark ? Accent : SystemColors.Window; r.FlatAppearance.BorderColor = Dark ? Edge : SystemColors.ControlDark;
                    break;
                case TextBox t:
                    t.BackColor = Dark ? Box : SystemColors.Window; t.ForeColor = Dark ? Ink : SystemColors.WindowText; t.BorderStyle = BorderStyle.FixedSingle; Scroll(t);
                    break;
                case ComboBox m:
                    m.FlatStyle = FlatStyle.Standard; m.BackColor = Dark ? Box : SystemColors.Window; m.ForeColor = Dark ? Ink : SystemColors.WindowText; Scroll(m, "DarkMode_CFD");
                    break;
                case ListView l:
                    l.BackColor = Dark ? Box : SystemColors.Window; l.ForeColor = Dark ? Ink : SystemColors.WindowText; l.BorderStyle = BorderStyle.FixedSingle; Scroll(l);
                    l.OwnerDraw = Dark;
                    if (l.Tag as string != "themed")
                    {
                        // Windows paints the header and the chosen row by itself and always light.
                        l.Tag = "themed";
                        l.DrawSubItem += (s, e) =>
                        {
                            bool on = l.SelectedIndices.Contains(e.ItemIndex);
                            using (var b2 = new SolidBrush(on ? Accent : Box)) e.Graphics.FillRectangle(b2, e.Bounds);
                            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, l.Font, Rectangle.Inflate(e.Bounds, -3, 0), on ? Color.White : e.Item.ForeColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                        };
                        l.DrawColumnHeader += (s, e) =>
                        {
                            using (var b2 = new SolidBrush(Raised)) e.Graphics.FillRectangle(b2, e.Bounds);
                            using (var p = new Pen(Edge)) e.Graphics.DrawLine(p, e.Bounds.Right - 1, e.Bounds.Top + 3, e.Bounds.Right - 1, e.Bounds.Bottom - 4);
                            TextRenderer.DrawText(e.Graphics, e.Header.Text, l.Font, Rectangle.Inflate(e.Bounds, -4, 0), Ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                        };
                        // The last column takes the room that is left, or a white piece of header would show.
                        l.SizeChanged += (s, e) => Fit(l);
                    }
                    Fit(l);
                    break;
                case DataGridView g:
                    g.EnableHeadersVisualStyles = !Dark; g.BackgroundColor = Dark ? Box : SystemColors.Window; g.GridColor = Dark ? Edge : SystemColors.ControlDark; g.BorderStyle = BorderStyle.FixedSingle;
                    g.DefaultCellStyle.BackColor = Dark ? Box : SystemColors.Window; g.DefaultCellStyle.ForeColor = Dark ? Ink : SystemColors.WindowText;
                    g.DefaultCellStyle.SelectionBackColor = Dark ? Accent : SystemColors.Highlight; g.DefaultCellStyle.SelectionForeColor = Dark ? Color.White : SystemColors.HighlightText;
                    g.ColumnHeadersDefaultCellStyle.BackColor = Dark ? Raised : SystemColors.Control; g.ColumnHeadersDefaultCellStyle.ForeColor = Dark ? Ink : SystemColors.ControlText;
                    g.EditingControlShowing -= Editing; g.EditingControlShowing += Editing;
                    foreach (Control k in g.Controls) Scroll(k);
                    break;
                default:
                    if (Dark) { c.BackColor = Back; c.ForeColor = Ink; } else { c.BackColor = SystemColors.Control; c.ForeColor = SystemColors.ControlText; }
                    break;
            }
            if (!(c is DataGridView)) foreach (Control k in c.Controls) Paint(k);
        }
        /// <summary>Windows writes the text of a disabled button in black.</summary>
        static void Off(object s, PaintEventArgs e)
        {
            var b = (Button)s;
            if (!Dark || b.Enabled) return;
            using (var k = new SolidBrush(Back)) e.Graphics.FillRectangle(k, Rectangle.Inflate(b.ClientRectangle, -2, -2));
            TextRenderer.DrawText(e.Graphics, b.Text, b.Font, b.ClientRectangle, Faint);
        }
        static void Dim(object s, EventArgs e) { var b = (Button)s; b.ForeColor = b.Enabled ? Ink : Faint; b.BackColor = b.Enabled ? Raised : Back; }
        static void Editing(object s, DataGridViewEditingControlShowingEventArgs e) { e.Control.BackColor = Dark ? Box : SystemColors.Window; e.Control.ForeColor = Dark ? Ink : SystemColors.WindowText; }
        static void Scroll(Control c, string dark = "DarkMode_Explorer") { if (c.IsHandleCreated) SetWindowTheme(c.Handle, Dark ? dark : "Explorer", null); else c.HandleCreated += (s, e) => SetWindowTheme(c.Handle, Dark ? dark : "Explorer", null); }
        /// <summary>Changes how many rows a virtual list has. A list left scrolled past its new end shows nothing and takes no clicks, so it goes back to the top first.</summary>
        public static void Rows(ListView l, int count)
        {
            l.SelectedIndices.Clear();
            if (l.IsHandleCreated && l.VirtualListSize > 0) l.EnsureVisible(0);
            l.VirtualListSize = 0; l.VirtualListSize = count;
            if (l.IsHandleCreated && count > 0) l.EnsureVisible(0);
            Fit(l); l.Invalidate();
        }
        public static void Fit(ListView l)
        {
            if (l.Columns.Count == 0) return;
            int others = 0; for (int i = 1; i < l.Columns.Count; i++) others += l.Columns[i].Width;
            int w = l.ClientSize.Width - others;
            if (w > 60 && w != l.Columns[0].Width) l.Columns[0].Width = w;
        }
    }
}
