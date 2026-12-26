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
    public sealed class MainForm : Form
    {
        sealed class Item { public ModelInfo Info; public List<string> Packs = new List<string>(); }

        static readonly string Settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "UsmModTool", "settings.txt");

        readonly TextBox folder = new TextBox { ReadOnly = true, Dock = DockStyle.Fill }, search = new TextBox { Dock = DockStyle.Fill };
        readonly Button browse = Btn(), export = Btn(), template = Btn(), textures = Btn(), import = Btn(), restore = Btn(), language = Btn(), theme = Btn();
        readonly ComboBox kind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        readonly ListView list = new ListView { View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false, VirtualMode = true, Dock = DockStyle.Fill };
        readonly ModelPane view = new ModelPane { Dock = DockStyle.Fill };
        readonly TexturePane pictures = new TexturePane { Dock = DockStyle.Fill, Visible = false };
        readonly RadioButton showModel = Tab(true), showTextures = Tab(false);
        readonly Label about = new Label { AutoSize = true, Margin = new Padding(12, 9, 6, 0) };
        readonly TextBox log = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = SystemColors.Window };
        readonly ProgressBar busy = new ProgressBar { Style = ProgressBarStyle.Marquee, Dock = DockStyle.Fill, Visible = false };

        Game game;
        List<Item> all = new List<Item>(), shown = new List<Item>();
        int working;

        static RadioButton Tab(bool on) => new RadioButton { Appearance = Appearance.Button, AutoSize = true, Checked = on, Padding = new Padding(10, 2, 10, 2), Margin = new Padding(3, 3, 0, 0) };
        /// <summary>Windows may ask for a row that has just gone away.</summary>
        internal static ListViewItem Blank(ListView l) => new ListViewItem(new string[Math.Max(1, l.Columns.Count)].Select(x => "").ToArray());
        internal static readonly Icon Logo = Icon.ExtractAssociatedIcon(typeof(MainForm).Assembly.Location);
        internal static Button Btn() => new Button { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6, 3, 6, 3), Margin = new Padding(3) };

        public MainForm(string open)
        {
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96, 96);
            ClientSize = new Size(1280, 800); MinimumSize = new Size(980, 620);
            StartPosition = FormStartPosition.CenterScreen; Icon = Logo;

            var top = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 4, Padding = new Padding(6, 6, 6, 0) };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            folder.Margin = new Padding(3, 7, 3, 3);
            top.Controls.Add(browse, 0, 0); top.Controls.Add(folder, 1, 0); top.Controls.Add(theme, 2, 0); top.Controls.Add(language, 3, 0);

            var left = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize)); left.RowStyles.Add(new RowStyle(SizeType.AutoSize)); left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.Controls.Add(kind, 0, 0); left.Controls.Add(search, 0, 1); left.Controls.Add(list, 0, 2);

            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
            actions.Controls.AddRange(new Control[] { export, import, template, textures, restore });
            var options = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            options.Controls.AddRange(new Control[] { showModel, showTextures, about });
            var middle = new Panel { Dock = DockStyle.Fill, Margin = new Padding(3) };
            middle.Controls.Add(view); middle.Controls.Add(pictures);
            var right = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 5, ColumnCount = 1 };
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize)); right.RowStyles.Add(new RowStyle(SizeType.AutoSize)); right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 90)); right.RowStyles.Add(new RowStyle(SizeType.Absolute, 14));
            right.Controls.Add(actions, 0, 0); right.Controls.Add(options, 0, 1); right.Controls.Add(middle, 0, 2); right.Controls.Add(log, 0, 3); right.Controls.Add(busy, 0, 4);

            var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1, Size = new Size(1280, 740), SplitterDistance = 385, Panel1MinSize = 240 };
            split.Panel1.Padding = new Padding(6); split.Panel2.Padding = new Padding(0, 3, 6, 6);
            split.Panel1.Controls.Add(left); split.Panel2.Controls.Add(right);
            Controls.Add(split); Controls.Add(top);

            foreach (int w in new[] { 175, 62, 72, 56 }) list.Columns.Add("", w);
            list.RetrieveVirtualItem += (s, e) =>
            {
                if (e.ItemIndex >= shown.Count) { e.Item = Blank(list); return; }
                var i = shown[e.ItemIndex].Info;
                e.Item = new ListViewItem(new[] { i.Name, i.Vertices.ToString(), shown[e.ItemIndex].Packs.Count == 1 ? i.Pack : shown[e.ItemIndex].Packs.Count + " packs", i.Bones > 0 ? i.Bones.ToString() : "" });
                if (!i.Importable) e.Item.ForeColor = Theme.Muted;
            };
            list.SelectedIndexChanged += (s, e) => Preview();
            search.TextChanged += (s, e) => Filter();
            kind.SelectedIndexChanged += (s, e) => { Filter(); };
            list.ColumnClick += (s, e) => { down = order == e.Column ? !down : e.Column == 1 || e.Column == 3; order = e.Column; Filter(); };
            showModel.CheckedChanged += (s, e) => { view.Visible = showModel.Checked; pictures.Visible = !showModel.Checked; };
            view.Told += Say;
            pictures.SaveAsked += SaveTexture; pictures.ReplaceAsked += ReplaceTexture;
            theme.Click += (s, e) => { Theme.Dark = !Theme.Dark; Theme.Apply(this); Translate(); Save(); };
            browse.Click += (s, e) => Browse();
            language.Click += (s, e) => { English = !English; Translate(); Save(); };
            export.Click += (s, e) => Export(false);
            template.Click += (s, e) => Export(true);
            textures.Click += (s, e) => Textures();
            import.Click += (s, e) => Import();
            restore.Click += (s, e) => Restore();
            AllowDrop = true;
            DragEnter += (s, e) => e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            DragDrop += (s, e) => { var f = ((string[])e.Data.GetData(DataFormats.FileDrop))[0]; BeginInvoke(new Action(() => { if (Path.GetExtension(f).ToLowerInvariant() is ".glb" or ".gltf") Import(f); else Open(f); })); };

            string last = null;
            try { if (File.Exists(Settings)) { var l = File.ReadAllLines(Settings); last = l.ElementAtOrDefault(0); if (l.Length > 1) English = l[1] == "en"; if (l.Length > 2) Theme.Dark = l[2] == "dark"; } } catch (IOException) { }
            kind.Items.AddRange(new object[] { "", "" });
            Translate();
            kind.SelectedIndex = 0;
            Theme.Apply(this);
            Enable();
            Shown += (s, e) => { var f = open ?? last; if (!string.IsNullOrEmpty(f) && (Directory.Exists(f) || File.Exists(f))) Open(f); else Say(T("Elegí la carpeta donde está instalado el juego (la que tiene USM.exe).", "Choose the folder where the game is installed (the one with USM.exe).")); };
        }

        void Translate()
        {
            Text = "USM Mod Tool " + Application.ProductVersion.Split('+')[0] + " - Ultimate Spider-Man (PC)";
            browse.Text = T("Carpeta del juego…", "Game folder…"); language.Text = English ? "Español" : "English";
            export.Text = T("Exportar modelo…", "Export model…"); import.Text = T("Importar modelo…", "Import model…");
            template.Text = T("Exportar solo huesos…", "Export bones only…"); textures.Text = T("Exportar texturas…", "Export textures…"); restore.Text = T("Restaurar originales", "Restore originals");
            showModel.Text = T("Modelo y animaciones", "Model and animations"); showTextures.Text = T("Texturas", "Textures"); theme.Text = Theme.Dark ? T("Modo claro", "Light mode") : T("Modo oscuro", "Dark mode");
            view.Translate(); pictures.Translate();
            string[] c = { T("Modelo", "Model"), T("Vértices", "Vertices"), "Pack", T("Huesos", "Bones") };
            for (int i = 0; i < c.Length; i++) list.Columns[i].Text = c[i];
            kind.Items[0] = T("Todos los modelos", "All models"); kind.Items[1] = T("Personajes (modelos con huesos)", "Characters (models with bones)");
            Cue(search, T("Buscar…", "Search…"));
            Describe();
        }
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr w, int m, IntPtr a, string b);
        internal static void Cue(TextBox t, string s) => SendMessage(t.Handle, 0x1501, (IntPtr)1, s);

        void Save()
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(Settings)); File.WriteAllLines(Settings, new[] { game?.Root ?? "", English ? "en" : "es", Theme.Dark ? "dark" : "light" }); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        void Say(string s)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string>(Say), s); return; }
            log.AppendText(Of(s) + Environment.NewLine);
        }

        /// <summary>Runs something slow without freezing the window; problems end up in the log and in a message.</summary>
        async Task<bool> Work(Action slow)
        {
            working++; Enable();
            try { await Task.Run(slow); return true; }
            catch (Exception e) when (!(e is OutOfMemoryException))
            {
                Say("✖ " + (e is ToolException ? e.Message : e.ToString()));
                MessageBox.Show(this, Of(e.Message), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            finally { working--; Enable(); }
        }

        Item Selected => list.SelectedIndices.Count == 1 && list.SelectedIndices[0] < shown.Count ? shown[list.SelectedIndices[0]] : null;

        void Enable()
        {
            bool free = working == 0; var i = Selected?.Info;
            busy.Visible = !free;
            browse.Enabled = kind.Enabled = free;
            export.Enabled = textures.Enabled = free && i != null;
            template.Enabled = free && i != null && i.Bones > 0;
            import.Enabled = free && i != null && i.Importable;
            restore.Enabled = free && game != null && game.HasBackup;
        }

        void Browse()
        {
            using (var d = new OpenFileDialog { Title = T("Elegí USM.exe", "Choose USM.exe"), Filter = "USM.exe|USM.exe|*.PCPACK|*.PCPACK|" + T("Todos", "All") + "|*.*", CheckFileExists = true })
            {
                if (game != null) d.InitialDirectory = game.Root;
                if (d.ShowDialog(this) == DialogResult.OK) Open(d.FileName);
            }
        }

        void Open(string path)
        {
            try { game = new Game(path); }
            catch (Exception e) when (e is ToolException || e is IOException || e is UnauthorizedAccessException) { Say("✖ " + e.Message); MessageBox.Show(this, Of(e.Message), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            folder.Text = game.Root;
            Save();
            Catalog();
        }

        int order; bool down;
        async void Catalog()
        {
            if (game == null) return;
            var g = game;
            var found = new List<Item>();
            Say(T("Leyendo los modelos…", "Reading the models…"));
            bool ok = await Work(() =>
            {
                var by = new Dictionary<string, Item>();
                // A few at a time: packs are big and this has to run on small computers too.
                var lists = g.PackNames.AsParallel().AsOrdered().WithDegreeOfParallelism(Math.Min(4, Environment.ProcessorCount)).Select(n => Game.Models(Pack.Load(g.PathOf(n))));
                foreach (var m in lists.SelectMany(l => l))
                {
                    string key = m.File + "/" + m.Name;
                    if (!by.TryGetValue(key, out var it)) { by[key] = it = new Item { Info = m }; found.Add(it); }
                    it.Packs.Add(m.Pack);
                }
            });
            if (!ok || g != game) return;
            all = found.OrderBy(i => i.Info.Name, StringComparer.OrdinalIgnoreCase).ToList();
            Say(all.Count + T(" modelos. Elegí uno de la lista.", " models. Choose one from the list."));
            Filter();
        }

        void Filter()
        {
            var keep = Selected;
            var words = search.Text.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            shown = all.Where(i => (kind.SelectedIndex != 1 || i.Info.Bones > 0) && words.All(w => i.Info.Name.ToLowerInvariant().Contains(w) || i.Packs.Any(p => p.ToLowerInvariant().Contains(w)))).ToList();
            if (order > 0 || down)
            {
                Func<Item, int> by = i => order == 1 ? i.Info.Vertices : order == 3 ? i.Info.Bones : 0;
                Func<Item, string> text = i => order == 2 ? (i.Packs.Count == 1 ? i.Info.Pack : "") : "";
                shown = order == 0 ? Enumerable.Reverse(shown).ToList()
                    : (down ? shown.OrderByDescending(by).ThenByDescending(text, StringComparer.OrdinalIgnoreCase) : shown.OrderBy(by).ThenBy(text, StringComparer.OrdinalIgnoreCase)).ToList();
            }
            Theme.Rows(list, shown.Count);
            int at = keep == null ? -1 : shown.IndexOf(keep);
            if (at >= 0) { list.SelectedIndices.Add(at); list.EnsureVisible(at); }
            Enable();
        }

        int ticket;
        async void Preview()
        {
            Enable(); Describe();
            var i = Selected; int mine = ++ticket;
            if (i == null) return;
            var g = game;
            try
            {
                var scene = await Task.Run(() =>
                {
                    var p = g.Open(i.Info.Pack);
                    Cli.Pick(p, i.Info.Name, out var f, out var mf, out var mesh);
                    return (S: Scene.From(g, p, f, mf, mesh), P: p, F: f.Hash, M: mf, X: mesh);
                });
                if (mine == ticket) { view.Show(scene.S, g, scene.P, scene.F, scene.M.Data, scene.X.Index); pictures.Show(g, scene.P, scene.M, scene.X); }
            }
            catch (Exception e) when (e is ToolException || e is IOException) { if (mine == ticket) { view.Show(null, g, null, 0, null, 0); Say("✖ " + e.Message); } }
        }

        void Describe()
        {
            var i = Selected;
            about.Text = i == null ? "" : i.Info.Name + "   " + i.Info.Vertices + T(" vértices, ", " vertices, ") + i.Info.Triangles + T(" triángulos, ", " triangles, ") + i.Info.Bones + T(" huesos, ", " bones, ") + i.Packs.Count + " packs"
                + (i.Info.Importable ? "" : T("   (solo exportar)", "   (export only)"));
        }

        async void Export(bool onlyBones)
        {
            var i = Selected; if (i == null) return;
            using (var d = new SaveFileDialog { Filter = "glTF (*.glb)|*.glb", FileName = i.Info.Name + (onlyBones ? T("_huesos", "_bones") : "") + ".glb" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                if (await Work(() =>
                {
                    var p = game.Open(i.Info.Pack);
                    Cli.Pick(p, i.Info.Name, out var f, out var mf, out var mesh);
                    File.WriteAllBytes(d.FileName, onlyBones ? Exporter.Template(Rig.Build(mesh, game.Skeleton(p, f.Hash)), mesh.Name) : Exporter.Glb(game, p, f, mf, mesh));
                })) Say("✔ " + d.FileName);
            }
        }

        async void Textures()
        {
            var i = Selected; if (i == null) return;
            using (var d = new FolderBrowserDialog { Description = T("Carpeta para las texturas del pack ", "Folder for the textures of the pack ") + i.Info.Pack })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                int n = 0;
                if (await Work(() => n = Exporter.Textures(game.Open(i.Info.Pack), d.SelectedPath, true))) Say("✔ " + n + T(" texturas en ", " textures in ") + d.SelectedPath);
            }
        }

        void SaveTexture(uint hash, string name)
        {
            var i = Selected; if (i == null) return;
            using (var d = new SaveFileDialog { Filter = "PNG (*.png)|*.png|DDS (*.dds)|*.dds", FileName = Names.Safe(name) + ".png" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var data = game.Texture(game.Open(i.Info.Pack), hash);
                    File.WriteAllBytes(d.FileName, d.FilterIndex == 2 ? data : Dds.Decode(data).ToPng());
                    Say("✔ " + d.FileName);
                }
                catch (Exception e) when (e is ToolException || e is IOException || e is UnauthorizedAccessException) { Say("✖ " + e.Message); }
            }
        }

        async void ReplaceTexture(uint hash, string name)
        {
            if (Selected == null || working > 0) return;
            string file;
            using (var d = new OpenFileDialog { Filter = T("Imágenes", "Images") + "|*.png;*.jpg;*.jpeg;*.bmp;*.dds", Title = T("Imagen que reemplaza a ", "Image that replaces ") + name })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                file = d.FileName;
            }
            var where = game.PacksWithTexture(hash).ToList();
            if (MessageBox.Show(this, T("Se instala en el juego, en ", "It will be installed in the game, in ") + where.Count + T(" packs que usan esta textura. Los originales se guardan.", " packs that use this texture. The originals are kept."), name, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            if (await Work(() => game.Install(Importer.Retexture(game, where, hash, Picture.FromBytes(File.ReadAllBytes(file)))))) { Say("✔ " + name + ": " + where.Count + " packs"); Preview(); }
        }

        async void Import(string file = null)
        {
            var i = Selected;
            if (i == null || !i.Info.Importable || working > 0) { Say(T("Primero elegí en la lista el modelo del juego que vas a reemplazar.", "First choose in the list the game model you want to replace.")); return; }
            if (file == null)
                using (var d = new OpenFileDialog { Filter = "glTF (*.glb;*.gltf)|*.glb;*.gltf", Title = T("Modelo que reemplaza a ", "Model that replaces ") + i.Info.Name })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    file = d.FileName;
                }
            GltfModel model = null; Rig rig = null;
            if (!await Work(() =>
            {
                model = GltfModel.Load(file);
                var p = game.Open(i.Info.Pack);
                Cli.Pick(p, i.Info.Name, out var f, out _, out var mesh);
                rig = Rig.Build(mesh, game.Skeleton(p, f.Hash));
            })) return;
            using (var d = new ImportForm(game, i.Info, i.Packs, model, rig, Path.GetFileName(file)))
            {
                var answer = d.ShowDialog(this);
                foreach (var l in d.Log) Say(l);
                if (answer == DialogResult.OK) { Say("✔ " + d.Done); Preview(); }
            }
            Enable();
        }

        async void Restore()
        {
            var names = game.Installed;
            if (MessageBox.Show(this, T("Vuelven los packs originales y se quitan los modelos importados:\n\n", "The original packs come back and the imported models are removed:\n\n") + string.Join(", ", names), Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            int n = 0;
            if (await Work(() => n = game.Restore())) { Say("✔ " + n + T(" packs originales restaurados", " original packs restored")); Preview(); }
        }
    }
}
