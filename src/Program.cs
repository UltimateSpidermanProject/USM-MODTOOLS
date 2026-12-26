using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using UsmModTool.Core;

namespace UsmModTool
{
    static class Program
    {
        [DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);

        [STAThread]
        static int Main(string[] args)
        {
            CultureInfoFix();
            if (args.Length == 0 || args.Length == 1 && (Directory.Exists(args[0]) || args[0].EndsWith(".pcpack", StringComparison.OrdinalIgnoreCase)))
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new Gui.MainForm(args.Length == 1 ? args[0] : null));
                return 0;
            }
            if (!Console.IsOutputRedirected) AttachConsole(-1);
            // A windowed program has no console of its own: setting Console.OutputEncoding fails when the output goes to a file.
            var utf8 = new System.Text.UTF8Encoding(false);
            if (Console.IsOutputRedirected) Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush = true });
            if (Console.IsErrorRedirected) Console.SetError(new StreamWriter(Console.OpenStandardError(), utf8) { AutoFlush = true });
            try { return Cli.Run(args); }
            catch (ToolException e) { Console.Error.WriteLine("Error: " + Gui.Text.Of(e.Message)); return 1; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Console.Error.WriteLine("Error: " + Gui.Text.Of(e.Message)); return 1; }
        }
        static void CultureInfoFix() { Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture; System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.InvariantCulture; }
    }

    static class Cli
    {
        static string Help => Gui.Text.T(@"USM Mod Tool - modelos de Ultimate Spider-Man (PC)

  UsmModTool                                                     abre la ventana
  UsmModTool list     --game CARPETA [--pack PACK] [--all]        modelos (sin --all: los que tienen huesos)
  UsmModTool export   --game CARPETA --pack PACK --mesh MALLA --out ARCHIVO.glb
  UsmModTool textures --game CARPETA --pack PACK --out CARPETA [--dds]
  UsmModTool template --game CARPETA --pack PACK --mesh MALLA --out ARCHIVO.glb
  UsmModTool import   --game CARPETA --pack PACK --mesh MALLA --model ARCHIVO.glb (--out PACK.PCPACK | --install)
                      [--everywhere] [--bones huesos.txt] [--max-texture 1024] [--copy-weights] [--fit | --no-fit] [--no-repose] [--keep-lods]
  UsmModTool retexture --game CARPETA --texture NOMBRE --image IMAGEN.png [--out CARPETA]   cambia una textura en todo el juego
  UsmModTool anims    --game CARPETA [--pack PACK --mesh MALLA]   animaciones de cada personaje
  UsmModTool restore  --game CARPETA [--pack PACK]                vuelve a los packs originales
  UsmModTool sync     --game CARPETA                              ajusta el índice del juego a los packs copiados a mano
  UsmModTool selftest --game CARPETA                              prueba la herramienta con todos los packs, sin escribir nada
                                                                 (--fast: solo los modelos con huesos)

  --lang es | en
", @"USM Mod Tool - models of Ultimate Spider-Man (PC)

  UsmModTool                                                     opens the window
  UsmModTool list     --game FOLDER [--pack PACK] [--all]         models (without --all: those with bones)
  UsmModTool export   --game FOLDER --pack PACK --mesh MESH --out FILE.glb
  UsmModTool textures --game FOLDER --pack PACK --out FOLDER [--dds]
  UsmModTool template --game FOLDER --pack PACK --mesh MESH --out FILE.glb
  UsmModTool import   --game FOLDER --pack PACK --mesh MESH --model FILE.glb (--out PACK.PCPACK | --install)
                      [--everywhere] [--bones bones.txt] [--max-texture 1024] [--copy-weights] [--fit | --no-fit] [--no-repose] [--keep-lods]
  UsmModTool retexture --game FOLDER --texture NAME --image IMAGE.png [--out FOLDER]   changes a texture in the whole game
  UsmModTool anims    --game FOLDER [--pack PACK --mesh MESH]     animations of each character
  UsmModTool restore  --game FOLDER [--pack PACK]                 goes back to the original packs
  UsmModTool sync     --game FOLDER                               fits the game's index to packs copied by hand
  UsmModTool selftest --game FOLDER                               checks the tool with every pack, writing nothing
                                                                 (--fast: only the models with bones)

  --lang es | en
");
        static void Say(string s) => Console.WriteLine(Gui.Text.Of(s));
        public static int Run(string[] a)
        {
            var o = new Dictionary<string, string>();
            string[] flags = { "all", "dds", "install", "everywhere", "copy-weights", "fit", "no-fit", "no-repose", "keep-lods", "fast" };
            for (int i = 1; i < a.Length; i++)
            {
                if (!a[i].StartsWith("--")) throw new ToolException("No entiendo \"" + a[i] + "\".\n" + Help);
                var k = a[i].Substring(2);
                if (flags.Contains(k)) o[k] = "1";
                else if (i + 1 < a.Length) o[k] = a[++i];
                else throw new ToolException("Falta el valor de --" + k);
            }
            if (o.TryGetValue("lang", out var lang)) Gui.Text.English = lang == "en";
            string Get(string k) => o.TryGetValue(k, out var v) ? v : throw new ToolException("Falta --" + k + "\n" + Help);
            bool Has(string k) => o.ContainsKey(k);
            if (a[0] == "help" || a[0] == "--help" || a[0] == "-h") { Console.WriteLine(Help); return 0; }
            if (!new[] { "list", "export", "textures", "template", "import", "restore", "sync", "anims", "retexture", "selftest" }.Contains(a[0])) throw new ToolException("Orden desconocida.\n" + Help);
            var game = new Game(Get("game"));
            switch (a[0])
            {
                case "list":
                    foreach (var n in Has("pack") ? new[] { Get("pack") } : (Has("all") ? game.PackNames : game.PacksWithBones))
                        foreach (var m in Game.Models(game.Open(n)))
                            if (Has("all") || Has("pack") || m.Bones > 0) Say(string.Format("{0}\t{1}\t{2} vértices\t{3} triángulos\t{4} huesos\t{5} LOD{6}", m.Pack, m.Name, m.Vertices, m.Triangles, m.Bones, m.Lods, m.Importable ? "" : "\t(solo exportar)"));
                    return 0;
                case "export": case "template":
                {
                    var p = game.Open(Get("pack"));
                    Pick(p, Get("mesh"), out var file, out var mf, out var mesh);
                    File.WriteAllBytes(Get("out"), a[0] == "export" ? Exporter.Glb(game, p, file, mf, mesh) : Exporter.Template(Rig.Build(mesh, game.Skeleton(p, file.Hash)), mesh.Name));
                    Say("Listo: " + Get("out"));
                    return 0;
                }
                case "textures":
                    Say(Exporter.Textures(game.Open(Get("pack")), Get("out"), !Has("dds")) + " texturas");
                    return 0;
                case "import":
                {
                    var opt = new ImportOptions
                    {
                        TransferWeights = Has("copy-weights"), Repose = !Has("no-repose"), DropLods = !Has("keep-lods"),
                        Fit = Has("fit") ? true : Has("no-fit") ? false : (bool?)null, MaxTexture = Has("max-texture") ? int.Parse(Get("max-texture")) : 1024
                    };
                    if (Has("bones")) opt.BoneMap = ReadBones(Get("bones"));
                    var p = game.Open(Get("pack"));
                    Pick(p, Get("mesh"), out var file, out _, out var mesh);
                    var model = GltfModel.Load(Get("model"));
                    if (!Has("install") && !Has("out")) throw new ToolException("Falta --out o --install.");
                    var made = ImportInto(game, Has("everywhere") ? game.PacksWithMesh(file.Hash) : new[] { Get("pack") }, file.Hash, mesh.Name, model, opt, Say);
                    if (Has("install")) { game.Install(made); Say("Instalado en " + game.Root); }
                    else if (made.Count == 1) File.WriteAllBytes(Get("out"), made.Values.First());
                    else { Directory.CreateDirectory(Get("out")); foreach (var m in made) File.WriteAllBytes(Path.Combine(Get("out"), m.Key + ".PCPACK"), m.Value); }
                    return 0;
                }
                case "restore":
                    Say(game.Restore(Has("pack") ? new[] { Get("pack").ToUpperInvariant() } : null) + " packs restaurados");
                    return 0;
                case "retexture":
                {
                    uint hash = Names.Hash(Get("texture"));
                    var made = Importer.Retexture(game, game.PacksWithTexture(hash), hash, Picture.FromBytes(File.ReadAllBytes(Get("image"))));
                    if (Has("out")) { Directory.CreateDirectory(Get("out")); foreach (var m in made) File.WriteAllBytes(Path.Combine(Get("out"), m.Key + ".PCPACK"), m.Value); }
                    else { game.Install(made); Say("Instalado en " + game.Root); }
                    return 0;
                }
                case "anims":
                {
                    var all = new Animations(game);
                    if (Has("pack"))
                    {
                        var p = game.Open(Get("pack"));
                        Pick(p, Get("mesh"), out var file, out var mf, out var mesh);
                        foreach (var c in all.For(file.Hash))
                            Console.WriteLine("{0}\t{1}\t{2}\t{3:0.00} s{4}{5}", c.Name, c.Pack, c.Frames, c.Seconds, c.Loops ? "\tloop" : "", Has("fast") ? "" : all.Open(c, p, file.Hash, mf.Data, mesh.Index) == null ? "\t--" : "\tok");
                        return 0;
                    }
                    var seen = new HashSet<string>();
                    foreach (var n in game.PacksWithBones)
                    {
                        var p = game.Open(n);
                        foreach (var m in Game.Models(p))
                        {
                            if (m.Bones == 0 || !seen.Add(m.Name)) continue;
                            var f = p.Find(Tl.MeshFile, m.File); var mf = MeshFile.Parse(p.Data(f)); var clips = all.For(m.File);
                            int step = Math.Max(1, clips.Count / 12), tried = 0, good = 0;
                            for (int i = 0; i < clips.Count; i += step) { tried++; if (all.Open(clips[i], p, m.File, mf.Data, m.Mesh) != null) good++; }
                            Console.WriteLine("{0}\t{1}\t{2}/{3}", m.Name, clips.Count, good, tried);
                        }
                    }
                    return 0;
                }
                case "sync": game.SyncIndex(); Say("Índice actualizado"); return 0;
                default: return SelfTest.Run(game, Has("fast"));
            }
        }

        public static void Pick(Pack p, string name, out Entry file, out MeshFile mf, out Mesh mesh)
        {
            foreach (var f in p.Table(Tl.MeshFile))
            {
                if (f.Size == 0) continue;
                var m = MeshFile.Parse(p.Data(f));
                var hit = m.Meshes.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
                if (hit != null) { file = f; mf = m; mesh = hit; return; }
            }
            throw new ToolException("El pack " + p.Name + " no tiene una malla llamada " + name + ". Usá \"list --pack " + p.Name + "\".");
        }

        /// <summary>"bone of the model = BONE_OF_THE_GAME", one per line; # starts a comment.</summary>
        public static Dictionary<string, string> ReadBones(string path)
        {
            var r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in File.ReadAllLines(path))
            {
                var l = raw.Split('#')[0];
                int e = l.IndexOf('=');
                if (e > 0) r[l.Substring(0, e).Trim()] = l.Substring(e + 1).Trim();
            }
            return r;
        }

        public static Dictionary<string, byte[]> ImportInto(Game game, IEnumerable<string> packs, uint file, string mesh, GltfModel model, ImportOptions opt, Action<string> log)
        {
            var made = new Dictionary<string, byte[]>();
            foreach (var n in packs)
            {
                var p = game.Open(n);
                var f = p.Find(Tl.MeshFile, file);
                if (f == null || !MeshFile.Parse(p.Data(f)).Meshes.Any(m => string.Equals(m.Name, mesh, StringComparison.OrdinalIgnoreCase))) continue;
                log("== " + n);
                var r = Importer.Run(game, p, file, mesh, model, opt);
                foreach (var l in r.Log) log("   " + l);
                made[n] = r.Pack;
            }
            return made;
        }
    }

    /// <summary>Runs over the user's own copy of the game: every format rule the tool relies on is checked on all of it.</summary>
    static class SelfTest
    {
        public static int Run(Game game, bool fast)
        {
            var clock = Stopwatch.StartNew();
            int bad = 0, packs = 0, meshes = 0, sections = 0, trips = 0, rigs = 0, named = 0, dummies = 0, bones = 0;
            var seen = new HashSet<string>();
            var unnamed = new SortedSet<string>();
            void Fail(string s) { lock (seen) { bad++; if (bad <= 25) Console.WriteLine("FALLA " + s); } }
            Parallel.ForEach(game.PackNames, new ParallelOptions { MaxDegreeOfParallelism = 6 }, n =>
            {
                try
                {
                    var raw = File.ReadAllBytes(game.PathOf(n));
                    var p = Pack.Parse(raw);
                    p.Path = game.PathOf(n);
                    if (!raw.SequenceEqual(p.Write())) Fail(n + ": el pack sin cambios no se escribe idéntico");
                    p.Validate();
                    Interlocked.Increment(ref packs);
                    foreach (var f in p.Table(Tl.MeshFile))
                    {
                        if (f.Size == 0) continue;
                        lock (seen) if (!seen.Add(f.Hash + "/" + f.Size)) continue;
                        var mf = MeshFile.Parse(p.Data(f));
                        foreach (var m in mf.Meshes)
                        {
                            if (fast && m.BoneCount == 0) continue;
                            Interlocked.Increment(ref meshes);
                            var parts = m.Sections.Select(mf.Decode).ToList();
                            Interlocked.Add(ref sections, parts.Count);
                            if (!m.Sections.All(MeshFile.CanImport) || m.Sections.Select(s => s.Stride).Distinct().Count() != 1 || m.Sections.Any(s => mf.MaterialOf(s) == null)) continue;
                            var live = parts.Where(x => x.Triangles.Length > 0).ToList();
                            if (live.Count == 0) continue;
                            // The model written over itself must read back the same.
                            var again = mf.Replace(new Dictionary<int, List<NewPart>> { { m.Index, live.Select(x => new NewPart { Material = x.Material, Vertices = x.Vertices, Triangles = x.Triangles }).ToList() } }, new List<NewMaterial>(), false);
                            var back = again.Meshes[m.Index].Sections.Select(again.Decode).ToList();
                            if (Sum(live) != Sum(back)) Fail(n + "/" + m.Name + ": la malla reescrita no coincide");
                            for (int i = 0; i < mf.Meshes.Count; i++) if (i != m.Index && Sum(mf.Meshes[i].Sections.Select(mf.Decode)) != Sum(again.Meshes[i].Sections.Select(again.Decode))) { Fail(n + "/" + m.Name + ": cambió otra malla del archivo"); break; }
                            Interlocked.Increment(ref trips);
                            if (m.BoneCount == 0) continue;
                            var rig = Rig.Build(m, game.Skeleton(p, f.Hash));
                            if (rig.Joints.Select(j => j.Name.ToUpperInvariant()).Distinct().Count() != rig.Joints.Length) Fail(n + "/" + m.Name + ": huesos con el mismo nombre");
                            Interlocked.Increment(ref rigs);
                            Interlocked.Add(ref bones, m.BoneCount);
                            if (rig.Named) Interlocked.Increment(ref named); else lock (unnamed) unnamed.Add(m.Name);
                            // Out to glTF and back: same places, same bones.
                            var tmp = Path.GetTempFileName();
                            try
                            {
                                File.WriteAllBytes(tmp, Exporter.Glb(game, p, f, mf, m, false));
                                var r = Importer.Run(game, p, f.Hash, m.Name, GltfModel.Load(tmp), new ImportOptions());
                                var q = Pack.Parse(r.Pack);
                                var qf = MeshFile.Parse(q.Data(q.Find(Tl.MeshFile, f.Hash)));
                                var b = qf.Meshes[m.Index].Sections.Select(qf.Decode).ToList();
                                var d = Distance(live, b);
                                if (d > m.Radius * 2e-4f + 1e-4f) Fail(n + "/" + m.Name + ": la ida y vuelta por glTF se aparta " + d);
                                if (live.Sum(x => x.Triangles.Length) != b.Sum(x => x.Triangles.Length)) Fail(n + "/" + m.Name + ": la ida y vuelta por glTF cambió los triángulos");
                                if (rig.Named && m.Sections.Any(MeshFile.CanImport))
                                {
                                    // Something else in its place, with new textures; twice, because the second time must not leave leftovers.
                                    File.WriteAllBytes(tmp, Exporter.Template(rig, m.Name));
                                    var dummy = GltfModel.Load(tmp);
                                    var once = Importer.Run(game, p, f.Hash, m.Name, dummy, new ImportOptions());
                                    var second = Pack.Parse(once.Pack); second.Path = p.Path;
                                    var twice = Importer.Run(game, second, f.Hash, m.Name, dummy, new ImportOptions());
                                    var other = Pack.Parse(twice.Pack); other.Path = p.Path;
                                    var third = Importer.Run(game, other, f.Hash, m.Name, dummy, new ImportOptions());
                                    if (third.Pack.Length > once.Pack.Length + 4096) Fail(n + "/" + m.Name + ": importar tres veces agranda el pack, " + once.Pack.Length + " y " + third.Pack.Length);
                                    if (twice.Pack.Length > once.Pack.Length + 4096) Fail(n + "/" + m.Name + ": importar dos veces agranda el pack, " + once.Pack.Length + " y " + twice.Pack.Length);
                                    if (once.NewTextures == 0 || once.Triangles < 1000) Fail(n + "/" + m.Name + ": el maniquí quedó incompleto");
                                    Interlocked.Increment(ref dummies);
                                }
                            }
                            finally { File.Delete(tmp); }
                        }
                    }
                }
                catch (ToolException e) { Fail(n + ": " + e.Message); }
            });
            var ix = File.ReadAllBytes(game.HasBackup ? Path.Combine(game.Backup, "amalga_PC.PAK") : game.Index);
            if (!new PackIndex(ix).Resize(new Dictionary<string, uint>()).SequenceEqual(ix)) Fail("el índice sin cambios no queda idéntico");
            Console.WriteLine("{0} packs idénticos al reescribirlos; {1} mallas y {2} secciones leídas; {3} mallas reescritas sobre sí mismas; {4} esqueletos ({5} con nombres, {6} huesos) de ida y vuelta por glTF; {8} maniquíes importados tres veces. {7:0} s", packs, meshes, sections, trips, rigs, named, bones, clock.Elapsed.TotalSeconds, dummies);
            if (unnamed.Count > 0) Console.WriteLine("Con huesos numerados: " + string.Join(", ", unnamed));
            if (packs == 0 || trips == 0 || rigs == 0) { Console.WriteLine("La prueba no probó nada."); return 2; }
            Console.WriteLine(bad == 0 ? "TODO BIEN" : bad + " FALLAS");
            return bad == 0 ? 0 : 1;
        }

        /// <summary>Order-independent sum of the triangles, corner by corner.</summary>
        static long Sum(IEnumerable<Part> parts)
        {
            long total = 0;
            foreach (var p in parts)
                for (int i = 0; i < p.Triangles.Length; i += 3)
                {
                    long h = 17;
                    for (int c = 0; c < 3; c++)
                    {
                        var v = p.Vertices[p.Triangles[i + c]];
                        unchecked
                        {
                            foreach (float x in new[] { v.Pos.X, v.Pos.Y, v.Pos.Z, v.U, v.V, v.Normal.X, v.Normal.Y, v.Normal.Z, v.W0, v.W1, v.W2, v.W3 }) h = h * 1000003 + BitConverter.ToInt32(BitConverter.GetBytes(x), 0);
                            h = h * 31 + v.Color; h = h * 31 + (v.W0 > 0 ? v.B0 : 0); h = h * 31 + (v.W1 > 0 ? v.B1 : 0); h = h * 31 + (v.W2 > 0 ? v.B2 : 0); h = h * 31 + (v.W3 > 0 ? v.B3 : 0);
                        }
                    }
                    unchecked { total += h; }
                }
            return total;
        }
        static float Distance(List<Part> a, List<Part> b)
        {
            // Materials can be grouped in another order, but the triangles of each one stay in sequence: compare sorted corners.
            V3[] C(List<Part> l) => l.SelectMany(p => p.Triangles.Select(i => p.Vertices[i].Pos)).OrderBy(v => Math.Round(v.X, 2)).ThenBy(v => Math.Round(v.Y, 2)).ThenBy(v => Math.Round(v.Z, 2)).ToArray();
            V3 S(V3[] v) { double x = 0, y = 0, z = 0; foreach (var q in v) { x += q.X; y += q.Y; z += q.Z; } return new V3((float)(x / v.Length), (float)(y / v.Length), (float)(z / v.Length)); }
            var ca = C(a); var cb = C(b);
            if (ca.Length != cb.Length) return float.MaxValue;
            float worst = (S(ca) - S(cb)).Len;
            float M(V3[] v, Func<V3, float> f, bool max) => max ? v.Max(f) : v.Min(f);
            foreach (var f in new Func<V3, float>[] { v => v.X, v => v.Y, v => v.Z }) worst = Math.Max(worst, Math.Max(Math.Abs(M(ca, f, true) - M(cb, f, true)), Math.Abs(M(ca, f, false) - M(cb, f, false))));
            return worst;
        }
    }
}
