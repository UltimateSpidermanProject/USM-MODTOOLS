using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using UsmModTool.Core;
using static UsmModTool.Gui.Text;

namespace UsmModTool.Gui
{
    /// <summary>The textures of a model or of its whole pack: look, save as PNG, replace.</summary>
    public sealed class TexturePane : UserControl
    {
        sealed class Row { public uint Hash; public string Name, Info; public byte[] Data; }

        readonly ListView list = new ListView { View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false, VirtualMode = true, Dock = DockStyle.Fill };
        readonly Canvas canvas = new Canvas { Dock = DockStyle.Fill };
        readonly ComboBox scope = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        readonly CheckBox alpha = new CheckBox { AutoSize = true, Margin = new Padding(6, 8, 6, 0), Checked = true };
        readonly Label about = new Label { AutoSize = true, Margin = new Padding(12, 9, 6, 0) };
        public readonly Button Save = MainForm.Btn(), Replace = MainForm.Btn();
        List<Row> rows = new List<Row>();
        Game game; Pack pack; List<Material> used = new List<Material>();

        public event Action<uint, string> SaveAsked, ReplaceAsked;

        public TexturePane()
        {
            foreach (int w in new[] { 200, 130 }) list.Columns.Add("", w);
            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            bar.Controls.AddRange(new Control[] { Save, Replace, alpha, about });
            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0) };
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize)); left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.Controls.Add(scope, 0, 0); left.Controls.Add(list, 0, 1);
            var all = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = new Padding(0) };
            all.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 350)); all.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            all.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); all.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            all.Controls.Add(left, 0, 0); all.Controls.Add(canvas, 1, 0); all.Controls.Add(bar, 0, 1); all.SetColumnSpan(bar, 2);
            Controls.Add(all);
            scope.Items.AddRange(new object[] { "", "" }); scope.SelectedIndex = 0;
            list.RetrieveVirtualItem += (s, e) => e.Item = e.ItemIndex >= rows.Count ? MainForm.Blank(list) : new ListViewItem(new[] { rows[e.ItemIndex].Name, rows[e.ItemIndex].Info });
            list.SelectedIndexChanged += (s, e) => Pick();
            scope.SelectedIndexChanged += (s, e) => Fill();
            alpha.CheckedChanged += (s, e) => { canvas.Alpha = alpha.Checked; canvas.Invalidate(); };
            Save.Click += (s, e) => { if (Now != null) SaveAsked?.Invoke(Now.Hash, Now.Name); };
            Replace.Click += (s, e) => { if (Now != null) ReplaceAsked?.Invoke(Now.Hash, Now.Name); };
            // A hidden list does not keep what is chosen in it.
            VisibleChanged += (s, e) => { if (Visible && Now == null) Fill(); };
            Translate();
        }

        Row Now => list.SelectedIndices.Count == 1 && list.SelectedIndices[0] < rows.Count ? rows[list.SelectedIndices[0]] : null;

        public void Translate()
        {
            Save.Text = T("Guardar como PNG…", "Save as PNG…"); Replace.Text = T("Reemplazar…", "Replace…"); alpha.Text = T("Ver transparencia", "Show transparency");
            scope.Items[0] = T("Las de este modelo", "The ones of this model"); scope.Items[1] = T("Todas las del pack", "All in the pack");
            list.Columns[0].Text = T("Textura", "Texture"); list.Columns[1].Text = T("Tamaño", "Size");
        }

        public void Show(Game g, Pack p, MeshFile mf, Mesh mesh)
        {
            game = g; pack = p;
            used = mesh == null ? new List<Material>() : mesh.Sections.Select(mf.MaterialOf).Where(m => m != null).Distinct().ToList();
            Fill();
        }

        void Fill()
        {
            var keep = Now?.Hash;
            rows = new List<Row>();
            if (pack != null)
            {
                var hashes = scope.SelectedIndex == 1 ? pack.Table(Tl.Texture).Where(e => e.Size > 0).Select(e => e.Hash)
                    : used.SelectMany(m => new[] { m.TextureHash, m.SphereHash }).Where(h => h != 0).Distinct();
                foreach (var h in hashes)
                {
                    var d = game.Texture(pack, h);
                    if (d == null || !Dds.Is(d)) continue;
                    rows.Add(new Row { Hash = h, Name = Names.Of(h), Info = Dds.Width(d) + "×" + Dds.Height(d) + "  " + Dds.Format(d), Data = d });
                }
                if (scope.SelectedIndex == 1) rows = rows.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
            }
            Theme.Rows(list, rows.Count);
            int at = Math.Max(0, rows.FindIndex(r => r.Hash == keep));
            if (rows.Count > 0) list.SelectedIndices.Add(at);
            Pick();
        }

        void Pick()
        {
            var r = Now;
            Save.Enabled = Replace.Enabled = r != null;
            Bitmap b = null; about.Text = "";
            if (r != null) try { b = Dds.Decode(r.Data).ToBitmap(false); about.Text = r.Name + "   " + r.Info + "   " + Dds.Mips(r.Data) + " mipmaps"; } catch (ToolException e) { about.Text = Of(e.Message); }
            canvas.Show(b);
        }

        sealed class Canvas : Control
        {
            Bitmap picture; public bool Alpha = true; float zoom = 1; PointF move; Point last;
            public Canvas() { SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
            public void Show(Bitmap b) { picture?.Dispose(); picture = b; zoom = 1; move = PointF.Empty; Invalidate(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; g.Clear(Theme.ViewBack);
                if (picture == null) return;
                float k = Math.Min((Width - 20f) / picture.Width, (Height - 20f) / picture.Height) * zoom;
                var at = new RectangleF(Width / 2f - picture.Width * k / 2 + move.X, Height / 2f - picture.Height * k / 2 + move.Y, picture.Width * k, picture.Height * k);
                g.InterpolationMode = k > 1.5f ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half;
                if (Alpha)
                {
                    using (var c = new HatchBrush(HatchStyle.LargeCheckerBoard, Color.FromArgb(120, 120, 124), Color.FromArgb(90, 90, 94))) g.FillRectangle(c, at);
                    g.DrawImage(picture, at);
                }
                else using (var ia = new System.Drawing.Imaging.ImageAttributes())
                {
                    var m = new System.Drawing.Imaging.ColorMatrix { Matrix33 = 0, Matrix43 = 1 };
                    ia.SetColorMatrix(m);
                    g.DrawImage(picture, new[] { at.Location, new PointF(at.Right, at.Top), new PointF(at.Left, at.Bottom) }, new RectangleF(0, 0, picture.Width, picture.Height), GraphicsUnit.Pixel, ia);
                }
            }
            protected override void OnMouseDown(MouseEventArgs e) { Focus(); last = e.Location; base.OnMouseDown(e); }
            protected override void OnMouseMove(MouseEventArgs e) { if (e.Button != MouseButtons.None) { move.X += e.X - last.X; move.Y += e.Y - last.Y; Invalidate(); } last = e.Location; base.OnMouseMove(e); }
            protected override void OnMouseWheel(MouseEventArgs e) { zoom = Math.Max(.25f, Math.Min(40, zoom * (float)Math.Pow(1.2, e.Delta / 120.0))); Invalidate(); base.OnMouseWheel(e); }
            protected override void OnDoubleClick(EventArgs e) { zoom = 1; move = PointF.Empty; Invalidate(); base.OnDoubleClick(e); }
        }
    }
}
