using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using UsmModTool.Core;
using static UsmModTool.Gui.Text;

namespace UsmModTool.Gui
{
    /// <summary>Which bone goes where, the options, and how it will look, before touching the game.</summary>
    public sealed class ImportForm : Form
    {
        public readonly List<string> Log = new List<string>();
        public string Done = "";

        readonly Game game; readonly ModelInfo info; readonly List<string> packs; readonly GltfModel model; readonly Rig rig;
        readonly DataGridView grid = new DataGridView
        {
            Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, EditMode = DataGridViewEditMode.EditOnEnter, BackgroundColor = SystemColors.Window
        };
        readonly ModelPane view = new ModelPane { Dock = DockStyle.Fill, Bones = true };
        readonly CheckBox copy = Check(), everywhere = Check(), repose = Check(), lods = Check();
        readonly ComboBox fit = Combo(), size = Combo();
        readonly TextBox notes = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill };
        readonly Button preview = Btn(), install = Btn(), save = Btn(), cancel = Btn(), load = Btn(), store = Btn();
        readonly string asParent = T("(el de su padre)", "(its parent's)");
        bool working;

        static CheckBox Check() => new CheckBox { AutoSize = true };
        static ComboBox Combo() => new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230 };
        static Button Btn() => new Button { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6, 3, 6, 3) };
        static Label Label(string s) => new Label { Text = s, AutoSize = true, Margin = new Padding(3, 6, 3, 0) };

        public ImportForm(Game game, ModelInfo info, List<string> packs, GltfModel model, Rig rig, string file)
        {
            this.game = game; this.info = info; this.packs = packs; this.model = model; this.rig = rig;
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96, 96);
            Text = file + "  →  " + info.Name;
            ClientSize = new Size(1200, 740); MinimumSize = new Size(980, 600);
            StartPosition = FormStartPosition.CenterParent; Icon = MainForm.Logo; MinimizeBox = false; ShowInTaskbar = false;

            bool bones = rig != null && model.Skins.Count > 0;
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = T("Hueso de tu modelo", "Bone of your model"), ReadOnly = true });
            var target = new DataGridViewComboBoxColumn { HeaderText = T("Se mueve con", "Moves with"), FlatStyle = FlatStyle.Flat };
            target.Items.Add(asParent);
            if (rig != null) target.Items.AddRange(rig.Joints.Select(j => j.Name).OrderBy(x => x).Cast<object>().ToArray());
            grid.Columns.Add(target);
            if (bones) foreach (var b in Importer.PreviewBones(model, rig, new ImportOptions())) grid.Rows.Add(b.Key, b.Value == "" ? asParent : b.Value);
            grid.DataError += (s, e) => e.ThrowException = false;

            copy.Text = T("Copiar los pesos del modelo original (si el tuyo no tiene huesos)", "Copy the weights of the original model (if yours has no bones)");
            copy.Checked = rig != null && model.Skins.Count == 0; copy.Enabled = rig != null && model.Skins.Count > 0;
            repose.Text = T("Llevarlo a la pose de los huesos del juego", "Move it to the pose of the game's bones"); repose.Checked = true; repose.Enabled = bones;
            lods.Text = T("Quitar los modelos simples de lejos (LOD)", "Remove the simple far-away models (LOD)"); lods.Checked = true; lods.Enabled = info.Lods > 0;
            everywhere.Text = T("Cambiarlo en todos los packs donde aparece", "Change it in every pack that has it") + " (" + packs.Count + ")"; everywhere.Checked = true; everywhere.Enabled = packs.Count > 1;
            fit.Items.AddRange(new object[] { T("Tamaño: ajustar si hace falta", "Size: adjust if needed"), T("Tamaño: ajustar siempre al original", "Size: always match the original"), T("Tamaño: dejarlo como está", "Size: leave it alone") }); fit.SelectedIndex = 0;
            size.Items.AddRange(new object[] { "512", "1024", "2048" }); size.SelectedIndex = 1; size.Width = 80;
            preview.Text = T("Ver cómo queda", "See the result"); install.Text = T("Instalar en el juego", "Install in the game"); save.Text = T("Guardar el pack…", "Save the pack…"); cancel.Text = T("Cancelar", "Cancel");
            load.Text = T("Abrir tabla…", "Open table…"); store.Text = T("Guardar tabla…", "Save table…");

            var opts = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            var tex = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
            tex.Controls.Add(Label(T("Textura más grande:", "Largest texture:"))); tex.Controls.Add(size);
            opts.Controls.AddRange(new Control[] { everywhere, copy, repose, lods, fit, tex });
            var table = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true }; table.Controls.AddRange(new Control[] { load, store }); table.Enabled = bones;

            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); left.RowStyles.Add(new RowStyle(SizeType.AutoSize)); left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.Controls.Add(bones ? (Control)grid : Label(rig == null ? T("Este modelo del juego no tiene huesos.", "This game model has no bones.") : T("Tu modelo no tiene huesos: va a copiar los pesos del original.", "Your model has no bones: it will copy the original's weights.")), 0, 0);
            left.Controls.Add(table, 0, 1); left.Controls.Add(opts, 0, 2);

            var end = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
            end.Controls.AddRange(new Control[] { cancel, install, save, preview });
            var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); right.RowStyles.Add(new RowStyle(SizeType.Absolute, 96)); right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.Controls.Add(view, 0, 0); right.Controls.Add(notes, 0, 1); right.Controls.Add(end, 0, 2);

            var split = new SplitContainer { Dock = DockStyle.Fill, Size = new Size(1200, 740), SplitterDistance = 430, FixedPanel = FixedPanel.Panel1 };
            split.Panel1.Padding = split.Panel2.Padding = new Padding(6);
            split.Panel1.Controls.Add(left); split.Panel2.Controls.Add(right);
            Controls.Add(split);
            Theme.Apply(this);

            preview.Click += (s, e) => See(false);
            install.Click += (s, e) => Finish(true);
            save.Click += (s, e) => Finish(false);
            cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; };
            load.Click += (s, e) => LoadTable();
            store.Click += (s, e) => StoreTable();
            Shown += (s, e) => See(false);
            FormClosing += (s, e) => e.Cancel = working;
        }

        ImportOptions Options()
        {
            grid.EndEdit();
            var o = new ImportOptions
            {
                TransferWeights = copy.Checked, Repose = repose.Checked, DropLods = lods.Checked, MaxTexture = int.Parse((string)size.SelectedItem),
                Fit = fit.SelectedIndex == 0 ? (bool?)null : fit.SelectedIndex == 1
            };
            foreach (DataGridViewRow r in grid.Rows) { var v = r.Cells[1].Value as string; o.BoneMap[(string)r.Cells[0].Value] = v == null || v == asParent ? "" : v; }
            return o;
        }

        async Task<bool> Work(Action slow)
        {
            working = true; Enabled = false; UseWaitCursor = true;
            try { await Task.Run(slow); return true; }
            catch (Exception e) when (!(e is OutOfMemoryException)) { notes.Text = "✖ " + (e is ToolException ? Of(e.Message) : e.ToString()); return false; }
            finally { working = false; Enabled = true; UseWaitCursor = false; }
        }

        bool seen;
        async void See(bool keep)
        {
            var o = Options(); Scene scene = null; List<string> said = null; Pack made = null; MeshFile file = null; int index = 0;
            if (!await Work(() =>
            {
                var r = Importer.Run(game, game.Open(info.Pack), info.File, info.Name, model, o);
                said = r.Log;
                var p = Pack.Parse(r.Pack);
                Cli.Pick(p, info.Name, out var f, out var mf, out var mesh);
                scene = Scene.From(game, p, f, mf, mesh); made = p; file = mf; index = mesh.Index;
            })) return;
            notes.Lines = said.Select(Of).ToArray();
            view.Show(scene, game, made, info.File, file.Data, index, seen); seen = true;
        }

        async void Finish(bool toGame)
        {
            var o = Options();
            var where = everywhere.Checked ? packs : new List<string> { info.Pack };
            string folder = null;
            if (!toGame)
                using (var d = new FolderBrowserDialog { Description = T("Carpeta para los packs nuevos", "Folder for the new packs") })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    folder = d.SelectedPath;
                    if (string.Equals(Path.GetFullPath(folder).TrimEnd('\\'), Path.GetFullPath(game.Packs).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    { MessageBox.Show(this, T("Esa es la carpeta del juego: usá \"Instalar en el juego\", que guarda los originales.", "That is the game's folder: use \"Install in the game\", which keeps the originals."), Text); return; }
                }
            var said = new List<string>(); int count = 0;
            if (!await Work(() =>
            {
                var made = Cli.ImportInto(game, where, info.File, info.Name, model, o, said.Add);
                count = made.Count;
                if (toGame) game.Install(made);
                else foreach (var m in made) File.WriteAllBytes(Path.Combine(folder, m.Key + ".PCPACK"), m.Value);
            })) return;
            Log.AddRange(said);
            Done = info.Name + ": " + count + (toGame ? T(" packs instalados en el juego", " packs installed in the game") : T(" packs guardados en ", " packs saved in ") + folder);
            DialogResult = DialogResult.OK;
        }

        void LoadTable()
        {
            using (var d = new OpenFileDialog { Filter = "*.txt|*.txt" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                var map = Cli.ReadBones(d.FileName);
                foreach (DataGridViewRow r in grid.Rows)
                    if (map.TryGetValue((string)r.Cells[0].Value, out var t))
                        r.Cells[1].Value = rig.Joints.Select(j => j.Name).FirstOrDefault(n => string.Equals(n, t, StringComparison.OrdinalIgnoreCase)) ?? asParent;
                See(true);
            }
        }
        void StoreTable()
        {
            using (var d = new SaveFileDialog { Filter = "*.txt|*.txt", FileName = T("huesos.txt", "bones.txt") })
                if (d.ShowDialog(this) == DialogResult.OK) File.WriteAllLines(d.FileName, Options().BoneMap.Select(b => b.Key + " = " + b.Value));
        }
    }
}
