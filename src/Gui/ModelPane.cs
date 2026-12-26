using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using UsmModTool.Core;
using static UsmModTool.Gui.Text;

namespace UsmModTool.Gui
{
    /// <summary>The 3D view with its switches and the animations the model can play. The main window and the import window use the same one.</summary>
    public sealed class ModelPane : UserControl
    {
        public readonly Viewport View = new Viewport { Dock = DockStyle.Fill };
        readonly CheckBox bones = Check(), solid = Check(), shaders = Check(), outline = Check(), loop = Check();
        readonly TextBox search = new TextBox { Dock = DockStyle.Fill };
        readonly ListView list = new ListView { View = System.Windows.Forms.View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false, VirtualMode = true, Dock = DockStyle.Fill };
        readonly Button play = MainForm.Btn(), rest = MainForm.Btn();
        readonly TrackBar time = new TrackBar { Dock = DockStyle.Fill, TickStyle = TickStyle.None, AutoSize = false, Height = 28, Maximum = 0 };
        readonly ComboBox speed = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 62, Margin = new Padding(3, 5, 3, 3) };
        readonly Label at = new Label { AutoSize = true, Margin = new Padding(3, 9, 3, 0) }, title = new Label { AutoSize = true, Margin = new Padding(3, 4, 3, 4) };
        readonly Timer clock = new Timer { Interval = 15 };
        readonly Stopwatch watch = new Stopwatch();

        Scene scene; Game game; Pack pack; uint file; byte[] mesh; int meshIndex;
        List<Clip> all = new List<Clip>(), shown = new List<Clip>();
        Clip clip; Pose pose; float seconds; bool moving, setting;

        /// <summary>Problems worth telling the user.</summary>
        public event Action<string> Told;

        // The whole game is read once and both windows share it.
        static Task<Animations> library; static Game owner;
        static Task<Animations> Library(Game g) { if (owner != g || library == null || library.IsFaulted) { owner = g; library = Task.Run(() => new Animations(g)); } return library; }

        static CheckBox Check() => new CheckBox { AutoSize = true, Margin = new Padding(6, 8, 6, 0) };

        public ModelPane()
        {
            solid.Checked = shaders.Checked = outline.Checked = loop.Checked = true;
            foreach (int w in new[] { 150, 46 }) list.Columns.Add("", w);
            speed.Items.AddRange(new object[] { "0.25×", "0.5×", "1×", "2×" }); speed.SelectedIndex = 2;

            var switches = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0) };
            switches.Controls.AddRange(new Control[] { solid, bones, shaders, outline });
            var bar = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 6, Margin = new Padding(0) };
            foreach (var c in new[] { SizeType.AutoSize, SizeType.AutoSize, SizeType.Percent, SizeType.AutoSize, SizeType.AutoSize, SizeType.AutoSize }) bar.ColumnStyles.Add(new ColumnStyle(c, 100));
            int n = 0; foreach (var c in new Control[] { play, rest, time, at, loop, speed }) bar.Controls.Add(c, n++, 0);
            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = new Padding(0) };
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); left.RowStyles.Add(new RowStyle(SizeType.AutoSize)); left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.Controls.Add(View, 0, 0); left.Controls.Add(bar, 0, 1); left.Controls.Add(switches, 0, 2);
            var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = new Padding(0) };
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize)); right.RowStyles.Add(new RowStyle(SizeType.AutoSize)); right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            right.Controls.Add(title, 0, 0); right.Controls.Add(search, 0, 1); right.Controls.Add(list, 0, 2);
            var both = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
            both.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); both.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 226));
            both.Controls.Add(left, 0, 0); both.Controls.Add(right, 1, 0);
            Controls.Add(both);

            solid.CheckedChanged += (s, e) => View.ShowModel = solid.Checked;
            bones.CheckedChanged += (s, e) => View.ShowBones = bones.Checked;
            shaders.CheckedChanged += (s, e) => { View.GameShaders = shaders.Checked; outline.Enabled = shaders.Checked; };
            outline.CheckedChanged += (s, e) => View.Outline = outline.Checked;
            search.TextChanged += (s, e) => Filter();
            list.RetrieveVirtualItem += (s, e) => { if (e.ItemIndex >= shown.Count) { e.Item = MainForm.Blank(list); return; } var c = shown[e.ItemIndex]; e.Item = new ListViewItem(new[] { c.Name, c.Seconds.ToString("0.0") + " s" }) { ToolTipText = c.Pack }; };
            list.SelectedIndexChanged += (s, e) => { if (!setting && list.SelectedIndices.Count == 1 && list.SelectedIndices[0] < shown.Count) Start(shown[list.SelectedIndices[0]]); };
            play.Click += (s, e) => { if (pose == null) return; if (!moving && !loop.Checked && seconds >= pose.Seconds) seconds = 0; Run(!moving); };
            rest.Click += (s, e) => Stop();
            time.ValueChanged += (s, e) => { if (setting || pose == null) return; Run(false); seconds = time.Value / 1000f; Draw(); };
            clock.Tick += (s, e) => Step();
            Translate(); Update(null);
        }
        protected override void Dispose(bool disposing) { if (disposing) clock.Dispose(); base.Dispose(disposing); }

        public bool Bones { get => bones.Checked; set => bones.Checked = value; }

        public void Translate()
        {
            solid.Text = T("Modelo", "Model"); bones.Text = T("Huesos", "Bones"); shaders.Text = T("Shaders del juego", "Game shaders"); outline.Text = T("Contorno", "Outline"); loop.Text = T("Repetir", "Loop");
            rest.Text = T("Pose base", "Rest pose"); play.Text = moving ? "❚❚" : "►";
            list.Columns[0].Text = T("Animación", "Animation"); list.Columns[1].Text = T("Dura", "Time");
            MainForm.Cue(search, T("Buscar animación…", "Search animation…"));
            Count();
        }
        void Count() => title.Text = all.Count == 0 ? T("Sin animaciones", "No animations") : shown.Count + (shown.Count == 1 ? T(" animación", " animation") : T(" animaciones", " animations"));

        public async void Show(Scene s, Game g, Pack p, uint fileHash, byte[] meshFile, int index, bool keepView = false)
        {
            bool same = s != null && file == fileHash && g == game;
            scene = s; game = g; pack = p; file = fileHash; mesh = meshFile; meshIndex = index;
            if (!same) { pose = null; clip = null; Run(false); all = new List<Clip>(); Filter(); }
            View.Show(s, keepView);
            if (!same) Draw();
            if (s == null) return;
            if (same) { if (clip != null) Start(clip, true); return; }
            try
            {
                if (!game.HasSkeleton(fileHash)) return;
                var l = await Library(g);
                if (file != fileHash || game != g || IsDisposed) return;
                all = l.For(fileHash); Filter();
            }
            catch (Exception e) when (e is DllNotFoundException || e is BadImageFormatException) { library = null; Told?.Invoke(T("Falta usm_anim.dll al lado del programa: no se pueden ver animaciones.", "usm_anim.dll is missing next to the program: animations cannot be shown.")); }
            catch (Exception e) when (e is ToolException || e is System.IO.IOException) { Told?.Invoke("✖ " + e.Message); }
        }

        void Filter()
        {
            var words = search.Text.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            setting = true;
            shown = all.Where(c => words.All(w => c.Name.ToLowerInvariant().Contains(w))).ToList();
            Theme.Rows(list, shown.Count);
            int i = clip == null ? -1 : shown.IndexOf(clip);
            if (i >= 0) list.SelectedIndices.Add(i);
            setting = false; Count(); Update(null);
        }

        int ticket;
        async void Start(Clip c, bool keep = false)
        {
            int mine = ++ticket; var p = pack; var m = mesh; uint f = file; int k = meshIndex; var l = await Library(game);
            Pose made = null;
            try { made = await Task.Run(() => l.Open(c, p, f, m, k)); }
            catch (Exception e) when (e is ToolException || e is System.IO.IOException) { Told?.Invoke("✖ " + e.Message); }
            if (mine != ticket || IsDisposed || scene == null) return;
            clip = c; pose = made;
            if (made == null) { Told?.Invoke(c.Name + T(": este modelo no puede reproducir esa animación.", ": this model cannot play that animation.")); Stop(); return; }
            if (!keep) seconds = 0; else seconds = Math.Min(seconds, made.Seconds);
            setting = true; time.Maximum = Math.Max(1, (int)(made.Seconds * 1000)); time.LargeChange = Math.Max(1, time.Maximum / 10); setting = false;
            Run(keep ? moving : true); Draw();
        }
        void Stop() { ticket++; pose = null; clip = null; seconds = 0; Run(false); setting = true; list.SelectedIndices.Clear(); setting = false; Draw(); }
        void Run(bool on) { moving = on && pose != null; watch.Restart(); clock.Enabled = moving; play.Text = moving ? "❚❚" : "►"; Update(null); }
        void Update(object _) { play.Enabled = rest.Enabled = time.Enabled = pose != null; }

        void Step()
        {
            float passed = (float)watch.Elapsed.TotalSeconds * new[] { .25f, .5f, 1, 2 }[speed.SelectedIndex];
            watch.Restart();
            if (pose == null || !Visible) return;
            seconds += passed;
            if (seconds > pose.Seconds) { if (loop.Checked && pose.Seconds > 0) seconds %= pose.Seconds; else { seconds = pose.Seconds; Run(false); } }
            Draw();
        }
        void Draw()
        {
            if (scene == null) { at.Text = ""; return; }
            float frame = pose == null || pose.Seconds <= 0 ? 0 : seconds / pose.Seconds * (pose.Frames - 1);
            scene.Move(pose, frame);
            setting = true; time.Value = pose == null ? 0 : Math.Max(0, Math.Min(time.Maximum, (int)(seconds * 1000))); setting = false;
            at.Text = pose == null ? "" : ((int)frame + 1) + " / " + pose.Frames;
            View.Invalidate();
        }
    }
}
