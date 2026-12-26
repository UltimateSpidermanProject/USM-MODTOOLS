using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace UsmModTool.Core
{
    /// <summary>One model of the game: a mesh inside a mesh file inside a pack.</summary>
    public sealed class ModelInfo
    {
        public string Pack;
        public uint File;
        public int Mesh, Vertices, Triangles, Bones, Lods;
        public string Name;
        public bool Importable;
    }

    /// <summary>An installed copy of the PC game: Data\packs\amalga_PC.PAK and Data\packs\pc\*.PCPACK.</summary>
    public sealed class Game
    {
        public readonly string Root, Packs, Index, Backup;
        readonly Dictionary<string, string[]> parents = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<uint, List<string>> skeletons = new Dictionary<uint, List<string>>(), textures = new Dictionary<uint, List<string>>(), meshes = new Dictionary<uint, List<string>>();
        readonly Dictionary<string, Pack> cache = new Dictionary<string, Pack>(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> PackNames = new List<string>();

        public static string Locate(string any)
        {
            if (string.IsNullOrEmpty(any)) return null;
            var d = File.Exists(any) ? Path.GetDirectoryName(Path.GetFullPath(any)) : any;
            for (int i = 0; i < 6 && d != null; i++, d = Path.GetDirectoryName(d))
                if (File.Exists(Path.Combine(d, @"Data\packs\amalga_PC.PAK"))) return d;
            return null;
        }

        public Game(string root)
        {
            Root = Locate(root) ?? throw new ToolException("Ahí no está el juego. Elegí la carpeta que tiene USM.exe y la carpeta Data.");
            Packs = Path.Combine(Root, @"Data\packs\pc");
            Index = Path.Combine(Root, @"Data\packs\amalga_PC.PAK");
            Backup = Path.Combine(Root, @"Data\packs\_respaldo_UsmModTool");
            Names.LoadDictionary(Path.Combine(Packs, "string_hash_dictionary.txt"));
            var ix = new PackIndex(File.ReadAllBytes(Index));
            foreach (var l in ix.Rows) parents[l.Name] = l.Parents;
            var files = Directory.GetFiles(Packs, "*.PCPACK").OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray();
            var dirs = new Pack[files.Length];
            Parallel.For(0, files.Length, i => { try { dirs[i] = Pack.LoadDirectory(files[i]); } catch (ToolException) { } });
            foreach (var d in dirs.Where(x => x != null))
            {
                PackNames.Add(d.Name);
                Note(skeletons, d, Tl.Skeleton); Note(textures, d, Tl.Texture); Note(meshes, d, Tl.MeshFile);
            }
        }
        static void Note(Dictionary<uint, List<string>> map, Pack p, Tl t)
        {
            foreach (var e in p.Table(t))
            {
                if (e.Size == 0) continue;
                if (!map.TryGetValue(e.Hash, out var l)) map[e.Hash] = l = new List<string>();
                l.Add(p.Name);
            }
        }

        /// <summary>A pack of the game by its name, or any .PCPACK file by its path.</summary>
        public string PathOf(string pack) => pack.EndsWith(".PCPACK", StringComparison.OrdinalIgnoreCase) ? pack : Path.Combine(Packs, pack + ".PCPACK");
        public Pack Open(string pack)
        {
            lock (cache)
            {
                if (cache.TryGetValue(pack, out var p)) return p;
                if (cache.Count > 12) cache.Clear();
                return cache[pack] = Pack.Load(PathOf(pack));
            }
        }
        public void Forget() { lock (cache) cache.Clear(); }

        public IEnumerable<string> PacksWithMesh(uint file) => meshes.TryGetValue(file, out var l) ? l : new List<string>();
        public IEnumerable<string> PacksWithBones => skeletons.Keys.SelectMany(PacksWithMesh).Distinct().OrderBy(x => x, StringComparer.OrdinalIgnoreCase);

        /// <summary>The order the game looks in: the pack, then the packs it depends on. Anything else is a last resort.</summary>
        byte[] Look(Dictionary<uint, List<string>> map, Tl type, Pack from, uint hash)
        {
            var own = from.Find(type, hash);
            if (own != null) return from.Data(own);
            if (!map.TryGetValue(hash, out var where)) return null;
            var order = new List<string>();
            var next = new Queue<string>(parents.TryGetValue(from.Name, out var ps) ? ps : new string[0]);
            while (next.Count > 0) { var n = next.Dequeue(); if (order.Contains(n)) continue; order.Add(n); if (parents.TryGetValue(n, out var q)) foreach (var x in q) next.Enqueue(x); }
            var pick = order.FirstOrDefault(o => where.Contains(o, StringComparer.OrdinalIgnoreCase)) ?? where[0];
            var p = Open(pick);
            var e = p.Find(type, hash);
            return e == null ? null : p.Data(e);
        }
        public byte[] Skeleton(Pack from, uint hash) => Look(skeletons, Tl.Skeleton, from, hash);
        public bool HasSkeleton(uint hash) => skeletons.ContainsKey(hash);
        public IEnumerable<string> PacksWithTexture(uint hash) => textures.TryGetValue(hash, out var l) ? l : new List<string>();
        public byte[] Texture(Pack from, uint hash) => hash == 0 ? null : Look(textures, Tl.Texture, from, hash);

        public static List<ModelInfo> Models(Pack p)
        {
            var r = new List<ModelInfo>();
            foreach (var f in p.Table(Tl.MeshFile))
            {
                if (f.Size == 0) continue;
                var m = MeshFile.Parse(p.Data(f));
                foreach (var x in m.Meshes)
                    r.Add(new ModelInfo
                    {
                        Pack = p.Name, File = f.Hash, Mesh = x.Index, Name = x.Name, Bones = x.BoneCount, Lods = x.LodCount, Vertices = x.Sections.Sum(s => s.VertexCount),
                        Triangles = x.Sections.Sum(s => s.Primitive == 4 ? s.IndexCount / 3 : Math.Max(0, s.IndexCount - 2)), Importable = x.Sections.Any(MeshFile.CanImport)
                    });
            }
            return r;
        }

        // ---- installing --------------------------------------------------------------------------------------

        /// <summary>
        /// Copies packs into the game. The first time, the originals go to Data\packs\_respaldo_UsmModTool.
        /// Afterwards the index is rebuilt from the original one and the sizes of the files that are really there.
        /// </summary>
        public void Install(IDictionary<string, byte[]> packs)
        {
            Directory.CreateDirectory(Backup);
            foreach (var p in packs)
            {
                var target = PathOf(p.Key);
                if (!File.Exists(target)) throw new ToolException("El juego no tiene un pack llamado " + p.Key + ".");
                var keep = Path.Combine(Backup, p.Key + ".PCPACK");
                if (!File.Exists(keep)) Copy(target, keep);
            }
            foreach (var p in packs) WriteAll(PathOf(p.Key), p.Value);
            SyncIndex();
            Forget();
        }
        string BackupIndex => Path.Combine(Backup, "amalga_PC.PAK");
        public bool HasBackup => File.Exists(BackupIndex);
        public List<string> Installed => Directory.Exists(Backup) ? Directory.GetFiles(Backup, "*.PCPACK").Select(Path.GetFileNameWithoutExtension).ToList() : new List<string>();

        static void Copy(string from, string to) { var t = to + ".tmp"; File.Copy(from, t, true); if (File.Exists(to)) File.Delete(to); File.Move(t, to); }
        static void WriteAll(string path, byte[] data)
        {
            var t = path + ".tmp";
            try
            {
                File.WriteAllBytes(t, data);
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
                File.Move(t, path);
            }
            catch (UnauthorizedAccessException) { throw new ToolException("Windows no deja escribir en la carpeta del juego. Cerrá el juego, o abrí la herramienta como administrador."); }
            catch (IOException e) { throw new ToolException("No se pudo escribir " + Path.GetFileName(path) + ". ¿Está abierto el juego? (" + e.Message + ")"); }
        }

        public void SyncIndex()
        {
            if (!HasBackup) { Directory.CreateDirectory(Backup); Copy(Index, BackupIndex); }
            var ix = new PackIndex(File.ReadAllBytes(BackupIndex));
            var sizes = ix.Rows.Where(r => File.Exists(PathOf(r.Name))).ToDictionary(r => r.Name, r => (uint)new FileInfo(PathOf(r.Name)).Length);
            WriteAll(Index, ix.Resize(sizes));
        }

        /// <summary>Puts the original packs back (all of them, or only some).</summary>
        public int Restore(ICollection<string> only = null)
        {
            int n = 0;
            foreach (var name in Installed.Where(x => only == null || only.Contains(x)))
            {
                WriteAll(PathOf(name), File.ReadAllBytes(Path.Combine(Backup, name + ".PCPACK")));
                File.Delete(Path.Combine(Backup, name + ".PCPACK"));
                n++;
            }
            if (HasBackup) SyncIndex();
            Forget();
            return n;
        }
    }

    /// <summary>
    /// amalga_PC.PAK: the size of every pack, which pack needs which, and how much memory each kind of pack gets.
    /// A pack that grew past its slot would overwrite its neighbour, so the slots grow with it.
    /// </summary>
    public sealed class PackIndex
    {
        public sealed class Row { public string Name; public int At; public uint Size; public string[] Parents; }
        public readonly List<Row> Rows = new List<Row>();
        readonly byte[] data;
        readonly int maps, mapBytes;
        enum Slot { Start = 0, Hero = 1, Language = 2, Mission = 3, Common = 4, Strip = 5, District = 6 }

        public PackIndex(byte[] d)
        {
            data = d;
            uint[] v = { 14, 589, 301, 585, 277 };
            for (int i = 0; i < 5; i++) if (Bin.U32(d, i * 4) != v[i]) throw new ToolException("amalga_PC.PAK no es el de la versión de PC conocida.");
            int at = Bin.I32(d, 0x1C), bytes = Bin.I32(d, 0x20), pre = Bin.I32(d, 0x2C);
            maps = Bin.I32(d, 0x24); mapBytes = Bin.I32(d, 0x28);
            if (mapBytes % 0x90 != 0 || maps + mapBytes > d.Length) throw new ToolException("amalga_PC.PAK dañado.");
            var byHash = new Dictionary<uint, string>();
            for (int r = at; r < at + bytes; r += 0x50)
            {
                int n = 0;
                while (n < 32 && d[r + 0x30 + n] != 0) n++;
                var row = new Row { At = r, Name = System.Text.Encoding.ASCII.GetString(d, r + 0x30, n), Size = Bin.U32(d, r + 12) };
                Rows.Add(row);
                byHash[Bin.U32(d, r)] = row.Name;
            }
            foreach (var r in Rows)
                r.Parents = Enumerable.Range(Bin.I32(d, r.At + 0x20), Bin.I32(d, r.At + 0x24)).Select(k => byHash.TryGetValue(Bin.U32(d, pre + k * 8), out var s) ? s : "").Where(s => s != "").ToArray();
        }

        public byte[] Resize(Dictionary<string, uint> sizes)
        {
            var o = (byte[])data.Clone();
            uint hero = 0, start = 0, district = 0;
            var grown = new List<long>();
            foreach (var r in Rows)
            {
                if (!sizes.TryGetValue(r.Name, out uint now) || now == r.Size) continue;
                Bin.Put(o, r.At + 12, now);
                if (now < r.Size) continue;
                long g = Page(now) - Page(r.Size);
                if (r.Parents.Length == 0) start = Math.Max(start, now);
                else
                {
                    grown.Add(g);
                    if (r.Parents.Contains("GAME")) hero = Math.Max(hero, now);
                    if (r.Name.Length <= 3) district = Math.Max(district, now);
                }
            }
            // A mission keeps several packs stacked at once: room for the eight that grew the most.
            long stacked = grown.OrderByDescending(x => x).Take(8).Sum();
            long pool = Bin.U32(o, 0x34);
            for (int m = maps; m < maps + mapBytes; m += 0x90)
            {
                long total = 0;
                for (int s = 0; s < 8; s++)
                {
                    int e = m + 0x10 + s * 0x10;
                    var kind = (Slot)Bin.U32(o, e);
                    long cap = Bin.U32(o, e + 8), count = Bin.U32(o, e + 12);
                    if (count == 0) continue;
                    if (kind == Slot.Start) cap = Math.Max(cap, Page(start));
                    else if (kind == Slot.Hero && Page(hero) > cap) cap = hero <= 64 << 20 ? Page(hero) : cap;
                    else if (kind == Slot.Mission || kind == Slot.Common) cap += stacked;
                    else if (kind == Slot.District) cap = count == 1 ? cap + (district > 0 ? stacked : 0) : Math.Max(cap, Page(district));
                    Bin.Put(o, e + 8, (uint)cap);
                    total += cap * count;
                }
                pool = Math.Max(pool, total);
            }
            if (pool > 512L << 20) throw new ToolException("Los modelos instalados necesitan demasiada memoria para el juego (más de 512 MB). Usá texturas o mallas más chicas.");
            Bin.Put(o, 0x34, (uint)pool);
            return o;
        }
        static long Page(long v) => (v + 4095) / 4096 * 4096;
    }
}
