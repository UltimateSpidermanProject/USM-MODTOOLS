using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace UsmModTool.Core
{
    public sealed class ImportOptions
    {
        public int MaxTexture = 1024;
        /// <summary>Bring the model to the original's size and position. Null: only when it needs it.</summary>
        public bool? Fit;
        /// <summary>Move the model into the game's rest pose when its bones are somewhere else.</summary>
        public bool Repose = true;
        /// <summary>Ignore the model's own weights and copy the ones of the original model by proximity.</summary>
        public bool TransferWeights;
        public bool DropLods = true;
        /// <summary>Bone of the model -> bone of the game. Empty target: use its parent.</summary>
        public Dictionary<string, string> BoneMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class ImportResult
    {
        public byte[] Pack;
        public readonly List<string> Log = new List<string>();
        public int Vertices, Triangles, Sections, NewTextures;
    }

    /// <summary>Which bone of the game each bone of the model moves with.</summary>
    public static class BoneMatcher
    {
        static readonly Dictionary<string, string> Parts = new Dictionary<string, string>
        {
            { "HIPS", "PELVIS" }, { "HIP", "PELVIS" }, { "PELVIS", "PELVIS" }, { "ROOT", "PELVIS" }, { "SPINE", "SPINE" }, { "SPINE0", "SPINE" }, { "SPINE01", "SPINE" }, { "SPINE1", "SPINE1" }, { "SPINE02", "SPINE1" },
            { "SPINE2", "SPINE2" }, { "SPINE03", "SPINE2" }, { "SPINE3", "SPINE2" }, { "SPINE4", "SPINE2" }, { "CHEST", "SPINE1" }, { "UPPERCHEST", "SPINE2" }, { "NECK", "NECK" }, { "NECK01", "NECK" }, { "NECK1", "NECK" }, { "HEAD", "HEAD" }, { "HEAD1", "HEAD" },
            { "SHOULDER", "CLAVICLE" }, { "CLAVICLE", "CLAVICLE" }, { "COLLAR", "CLAVICLE" }, { "ARM", "UPPERARM" }, { "UPPERARM", "UPPERARM" }, { "UPARM", "UPPERARM" }, { "FOREARM", "FOREARM" }, { "LOWERARM", "FOREARM" }, { "ELBOW", "FOREARM" },
            { "HAND", "HAND" }, { "WRIST", "HAND" }, { "UPLEG", "THIGH" }, { "THIGH", "THIGH" }, { "UPPERLEG", "THIGH" }, { "LEG", "CALF" }, { "CALF", "CALF" }, { "SHIN", "CALF" }, { "LOWERLEG", "CALF" }, { "KNEE", "CALF" },
            { "FOOT", "FOOT" }, { "ANKLE", "FOOT" }, { "TOEBASE", "TOE" }, { "TOE", "TOE" }, { "TOES", "TOE" }, { "TOE0", "TOE" }, { "BALL", "TOE" },
            { "THUMB", "FINGER_0" }, { "INDEX", "FINGER_1" }, { "MIDDLE", "FINGER_2" }, { "RING", "FINGER_3" }, { "PINKY", "FINGER_4" }, { "LITTLE", "FINGER_4" }
        };

        static string Plain(string s) => Regex.Replace(s.ToUpperInvariant(), "[^A-Z0-9]", "");

        /// <summary>Name of the game's bone for a bone of another rig (Mixamo, Unreal, Blender, Valve), or null.</summary>
        public static string Guess(string name, HashSet<string> targets)
        {
            // "Hips.001" is Blender's way of renaming a duplicate, but ".L" and ".01" mean something.
            string s = Regex.Replace(name, @"\.\d{3}$", "");
            string exact = targets.FirstOrDefault(t => string.Equals(t, s, StringComparison.OrdinalIgnoreCase));
            if (exact != null) return exact;
            s = s.Substring(s.LastIndexOf(':') + 1);
            s = Regex.Replace(s, @"^(ValveBiped[._])?Bip0?1[ _]?", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"^(DEF|ORG|CC_Base|mixamorig\d*)[-_:]?", "", RegexOptions.IgnoreCase);
            exact = targets.FirstOrDefault(t => Plain(t) == Plain(s));
            if (exact != null) return exact;
            string side = "";
            if (Regex.IsMatch(s, "left", RegexOptions.IgnoreCase)) { side = "L_"; s = Regex.Replace(s, "left", "", RegexOptions.IgnoreCase); }
            else if (Regex.IsMatch(s, "right", RegexOptions.IgnoreCase)) { side = "R_"; s = Regex.Replace(s, "right", "", RegexOptions.IgnoreCase); }
            else
            {
                var m = Regex.Match(s, @"(^|[._ -])([lr])($|[._ -])", RegexOptions.IgnoreCase);
                if (m.Success) { side = char.ToUpperInvariant(m.Groups[2].Value[0]) + "_"; s = s.Remove(m.Index, m.Length).Insert(m.Index, m.Groups[1].Length > 0 && m.Groups[3].Length > 0 ? "_" : ""); }
            }
            string p = Plain(s);
            if (Parts.TryGetValue(p, out var part)) { var t = side + part; return targets.FirstOrDefault(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase)); }
            // Fingers: hand/finger name, then the knuckle.
            var f = Regex.Match(p, "^(?:HAND|FINGER|F)?(THUMB|INDEX|MIDDLE|RING|PINKY|LITTLE)(?:FINGER|PROXIMAL|INTERMEDIATE|DISTAL)?0?([0-4])?");
            if (f.Success && side != "")
            {
                int k = f.Groups[2].Success ? int.Parse(f.Groups[2].Value) : p.Contains("INTERMEDIATE") ? 2 : p.Contains("DISTAL") ? 3 : 1;
                string t = side + Parts[f.Groups[1].Value];
                for (int j = Math.Max(0, k - 1); j >= 0; j--) { var c = t + (j == 0 ? "" : j.ToString()); var hit = targets.FirstOrDefault(x => string.Equals(x, c, StringComparison.OrdinalIgnoreCase)); if (hit != null) return hit; }
            }
            return null;
        }
    }

    public static class Importer
    {
        sealed class Flat
        {
            public int Material;
            public Vertex[] V;
            public List<KeyValuePair<int, float>>[] Joints; // glTF node, weight
            public int[] Tris;
            public bool Normals;
        }

        /// <summary>Bones of the model that carry weight, in order, and what they were matched to ("" = its parent).</summary>
        public static List<KeyValuePair<string, string>> PreviewBones(GltfModel m, Rig rig, ImportOptions o)
        {
            var r = new List<KeyValuePair<string, string>>();
            if (rig == null) return r;
            var targets = new HashSet<string>(rig.Joints.Select(j => j.Name));
            foreach (int n in m.Skins.SelectMany(s => s.Joints).Distinct())
                r.Add(new KeyValuePair<string, string>(m.Nodes[n].Name, Target(m.Nodes[n].Name, targets, o) ?? ""));
            return r;
        }
        static string Target(string name, HashSet<string> targets, ImportOptions o)
        {
            if (o.BoneMap.TryGetValue(name, out var t)) return targets.FirstOrDefault(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase));
            return BoneMatcher.Guess(name, targets);
        }

        public static ImportResult Run(Game game, Pack original, uint fileHash, string meshName, GltfModel model, ImportOptions o)
        {
            var res = new ImportResult();
            var pack = original.Clone();
            var file = pack.Find(Tl.MeshFile, fileHash) ?? throw new ToolException("El pack no tiene ese modelo.");
            var mf = MeshFile.Parse(pack.Data(file));
            var mesh = mf.Meshes.FirstOrDefault(m => string.Equals(m.Name, meshName, StringComparison.OrdinalIgnoreCase)) ?? throw new ToolException("El pack no tiene la malla " + meshName + ".");
            if (!mesh.Sections.Any(MeshFile.CanImport)) throw new ToolException("La malla " + mesh.Name + " usa un formato de vértice que solo se puede exportar.");
            bool skinned = mesh.Sections.Where(MeshFile.CanImport).OrderByDescending(s => s.VertexCount).First().Skinned;
            var rig = Rig.Build(mesh, game?.Skeleton(original, fileHash));
            var donor = mesh.Sections.Where(s => s.VertexCount > 0).Select(mf.Decode).ToList();

            var flats = Flatten(model);
            if (flats.Count == 0) throw new ToolException("El archivo no tiene ninguna malla con triángulos.");
            foreach (var f in flats) if (!f.Normals) MakeNormals(f);

            if (skinned) Skin(model, flats, rig, donor, o, res.Log);
            else if (o.Fit == true) Fit(flats, donor, res.Log);

            // Materials
            var news = new List<NewMaterial>();
            var parts = new List<NewPart>();
            var main = mesh.Sections.Where(MeshFile.CanImport).OrderByDescending(s => s.VertexCount).Select(mf.MaterialOf).FirstOrDefault(m => m != null);
            if (main == null) throw new ToolException("La malla " + mesh.Name + " toma sus materiales de otro archivo y no se puede reemplazar.");
            byte[] header = Header(game, original, mf);
            string stamp = (fileHash ^ Names.Hash(mesh.Name)).ToString("x8");
            string prefix = "mt_" + stamp + "_";
            var reused = new HashSet<string>();
            var groups = flats.GroupBy(f => f.Material).ToList();
            // Two rounds: materials that did not change keep their name, then the new ones take free names.
            for (int round = 0; round < 2; round++) foreach (var g in groups)
            {
                var gm = g.Key >= 0 && g.Key < model.Materials.Count ? model.Materials[g.Key] : new GMaterial { Name = "sin_material" };
                string clean = Regex.Replace(gm.Name, @"\.\d{3}$", "");
                var same = mesh.Sections.Select(mf.MaterialOf).FirstOrDefault(m => m != null && (string.Equals(m.Name, gm.Name, StringComparison.OrdinalIgnoreCase) || string.Equals(m.Name, clean, StringComparison.OrdinalIgnoreCase)));
                string use;
                Picture pic = gm.Image != null ? Picture.FromBytes(gm.Image) : null;
                bool white = gm.Factor[0] > .999f && gm.Factor[1] > .999f && gm.Factor[2] > .999f;
                if (same != null && white && (pic == null || pic.Same(DonorPicture(game, original, same)))) { if (round == 1) continue; use = same.Name; reused.Add(use); }
                else
                {
                    if (round == 0) continue;
                    if (pic == null) { pic = new Picture(16, 16); for (int i = 0; i < pic.Px.Length; i++) pic.Px[i] = 255; }
                    if (!white) pic.Tint(Linear(gm.Factor[0]), Linear(gm.Factor[1]), Linear(gm.Factor[2]));
                    if (!gm.Transparent || skinned) for (int i = 3; i < pic.Px.Length; i += 4) pic.Px[i] = 255;
                    int number = 0;
                    while (reused.Contains(prefix + number) || news.Any(x => x.Name == prefix + number)) number++;
                    string id = prefix + number;
                    var dds = Dds.Encode(pic, header, o.MaxTexture);
                    pack.SetTexture(Names.Hash(id), dds);
                    res.NewTextures++;
                    res.Log.Add("Textura de \"" + gm.Name + "\": " + pic.W + "x" + pic.H + " -> " + Dds.Width(dds) + "x" + Dds.Height(dds) + " " + Dds.Format(dds));
                    news.Add(new NewMaterial { Template = same ?? main, Name = id, Texture = id });
                    use = id;
                }
                foreach (var f in g) parts.Add(new NewPart { Material = use, Vertices = f.V, Triangles = f.Tris });
            }
            // One part per material, so the game makes as few draws as possible.
            parts = parts.GroupBy(p => p.Material).Select(g =>
            {
                var v = new List<Vertex>(); var t = new List<int>();
                foreach (var p in g) { int b = v.Count; v.AddRange(p.Vertices); t.AddRange(p.Triangles.Select(i => i + b)); }
                return new NewPart { Material = g.Key, Vertices = v.ToArray(), Triangles = t.ToArray() };
            }).Where(p => p.Triangles.Length > 0).ToList();

            // Leftovers of an earlier import of this same model.
            var retired = mf.Materials.Select(m => m.Name).Where(x => x.StartsWith(prefix) && !reused.Contains(x)).ToList();
            for (int i = 0; i < 256; i++) { var id = prefix + i; if (!reused.Contains(id) && !news.Any(x => x.Name == id)) pack.RemoveTexture(Names.Hash(id)); }

            var made = mf.Replace(new Dictionary<int, List<NewPart>> { { mesh.Index, parts } }, news, o.DropLods, retired);
            // SetTexture moved nothing in front of the mesh, but the row object is the same either way.
            pack.ReplaceMeshFile(file, made);
            var now = made.Meshes[mesh.Index];
            res.Vertices = now.Sections.Sum(s => s.VertexCount);
            res.Triangles = now.Sections.Sum(s => s.IndexCount / 3);
            res.Sections = now.Sections.Count;
            pack.Validate();
            res.Pack = pack.Write();
            Pack.Parse(res.Pack).Validate();
            res.Log.Add(string.Format("{0}: {1} vértices, {2} triángulos, {3} secciones. Pack: {4:N0} KB (original {5:N0} KB).", mesh.Name, res.Vertices, res.Triangles, res.Sections, res.Pack.Length / 1024, original.Write().Length / 1024));
            return res;
        }

        /// <summary>The same picture in every pack that has this texture. It keeps the header of the original, and its size unless the new one is bigger.</summary>
        public static Dictionary<string, byte[]> Retexture(Game game, IEnumerable<string> packs, uint hash, Picture picture)
        {
            var made = new Dictionary<string, byte[]>();
            byte[] old = null, dds = null;
            foreach (var n in packs)
            {
                var p = game.Open(n).Clone();
                var e = p.Find(Tl.Texture, hash);
                if (e == null) continue;
                var now = p.Data(e);
                if (old == null || !now.SequenceEqual(old)) { old = now; dds = Dds.Encode(picture, now, Math.Max(1024, Math.Max(Dds.Width(now), Dds.Height(now)))); }
                p.SetTexture(hash, dds);
                made[n] = p.Write();
            }
            if (made.Count == 0) throw new ToolException("Ningún pack tiene esa textura.");
            return made;
        }

        static float Linear(float v) => (float)Math.Pow(Math.Max(0, v), 1 / 2.2); // glTF factors are linear, textures are sRGB

        static byte[] Header(Game game, Pack p, MeshFile mf)
        {
            foreach (var m in mf.Materials)
            {
                var d = game != null ? game.Texture(p, m.TextureHash) : p.Find(Tl.Texture, m.TextureHash) is Entry e ? p.Data(e) : null;
                if (d != null && Dds.Is(d) && Dds.Format(d) == "DXT1") return d;
            }
            return null;
        }
        static Picture DonorPicture(Game game, Pack p, Material m)
        {
            var d = game != null ? game.Texture(p, m.TextureHash) : p.Find(Tl.Texture, m.TextureHash) is Entry e ? p.Data(e) : null;
            try { return d != null && Dds.Is(d) ? Dds.Decode(d) : null; } catch (ToolException) { return null; }
        }

        /// <summary>Every mesh of the scene in the game's space, posed as the file shows it.</summary>
        static List<Flat> Flatten(GltfModel g)
        {
            var r = new List<Flat>();
            var jointNodes = new HashSet<int>(g.Skins.SelectMany(s => s.Joints));
            foreach (var node in g.Nodes)
            {
                if (node.Mesh < 0) continue;
                var skin = node.Skin >= 0 ? g.Skins[node.Skin] : null;
                Mat[] jm = skin?.Joints.Select((j, i) => skin.InverseBind[i] * g.Nodes[j].World).ToArray();
                int rigid = -1;
                if (skin == null) for (int p = node.Parent; p >= 0; p = g.Nodes[p].Parent) if (jointNodes.Contains(p)) { rigid = p; break; }
                foreach (var q in g.Meshes[node.Mesh])
                {
                    var f = new Flat { Material = q.Material, V = new Vertex[q.Pos.Length], Tris = (int[])q.Triangles.Clone(), Normals = q.Normal != null, Joints = new List<KeyValuePair<int, float>>[q.Pos.Length] };
                    for (int i = 0; i < q.Pos.Length; i++)
                    {
                        V3 p, n = q.Normal != null ? q.Normal[i] : new V3();
                        var js = new List<KeyValuePair<int, float>>(4);
                        float sum = 0;
                        if (skin != null && q.Skin != null) foreach (var k in q.Skin[i]) sum += k.Value;
                        if (sum > 1e-6f)
                        {
                            V3 a = new V3(), b = new V3();
                            foreach (var k in q.Skin[i])
                            {
                                if (k.Key >= jm.Length) throw new ToolException("El modelo tiene pesos sobre un hueso inexistente.");
                                float w = k.Value / sum;
                                a += jm[k.Key].Point(q.Pos[i]) * w; b += jm[k.Key].Dir(n) * w;
                                js.Add(new KeyValuePair<int, float>(skin.Joints[k.Key], w));
                            }
                            p = a; n = b;
                        }
                        else { p = node.World.Point(q.Pos[i]); n = node.World.Dir(n); if (rigid >= 0) js.Add(new KeyValuePair<int, float>(rigid, 1)); }
                        if (q.Normal != null) n = n.Unit;
                        f.V[i] = new Vertex { Pos = new V3(-p.X, p.Y, p.Z), Normal = new V3(-n.X, n.Y, n.Z), U = q.Uv != null ? q.Uv[i * 2] : 0, V = q.Uv != null ? q.Uv[i * 2 + 1] : 0, Color = q.Color != null ? q.Color[i] : 0xFFFFFFFF };
                        f.Joints[i] = js;
                    }
                    if (skin == null && node.World.Det < 0) for (int i = 0; i < f.Tris.Length; i += 3) { int t = f.Tris[i + 1]; f.Tris[i + 1] = f.Tris[i + 2]; f.Tris[i + 2] = t; }
                    if (f.Tris.Length > 0) r.Add(f);
                }
            }
            return r;
        }

        static void MakeNormals(Flat f)
        {
            var sum = new Dictionary<V3, V3>();
            for (int i = 0; i < f.Tris.Length; i += 3)
            {
                V3 a = f.V[f.Tris[i]].Pos, b = f.V[f.Tris[i + 1]].Pos, c = f.V[f.Tris[i + 2]].Pos, n = V3.Cross(c - a, b - a); // clockwise faces
                for (int k = 0; k < 3; k++) { var p = f.V[f.Tris[i + k]].Pos; sum.TryGetValue(p, out var s); sum[p] = s + n; }
            }
            for (int i = 0; i < f.V.Length; i++) f.V[i].Normal = sum.TryGetValue(f.V[i].Pos, out var s) ? s.Unit : new V3(0, 1, 0);
            f.Normals = true;
        }

        static void Bounds(IEnumerable<V3> pts, out V3 lo, out V3 hi)
        {
            lo = new V3(1e9f, 1e9f, 1e9f); hi = new V3(-1e9f, -1e9f, -1e9f);
            foreach (var p in pts) { lo = new V3(Math.Min(lo.X, p.X), Math.Min(lo.Y, p.Y), Math.Min(lo.Z, p.Z)); hi = new V3(Math.Max(hi.X, p.X), Math.Max(hi.Y, p.Y), Math.Max(hi.Z, p.Z)); }
        }

        static void Fit(List<Flat> flats, List<Part> donor, List<string> log)
        {
            Bounds(flats.SelectMany(f => f.V).Select(v => v.Pos), out var a, out var b);
            Bounds(donor.SelectMany(p => p.Vertices).Select(v => v.Pos), out var c, out var d);
            float h = b.Y - a.Y, s = h > 1e-6f ? (d.Y - c.Y) / h : 1;
            V3 from = new V3((a.X + b.X) / 2, a.Y, (a.Z + b.Z) / 2), to = new V3((c.X + d.X) / 2, c.Y, (c.Z + d.Z) / 2);
            foreach (var f in flats) for (int i = 0; i < f.V.Length; i++) f.V[i].Pos = (f.V[i].Pos - from) * s + to;
            log.Add("Tamaño ajustado al modelo original: x" + s.ToString("0.###"));
        }

        static void Skin(GltfModel g, List<Flat> flats, Rig rig, List<Part> donor, ImportOptions o, List<string> log)
        {
            bool hasWeights = flats.Any(f => f.Joints.Any(j => j.Count > 0));
            if (o.TransferWeights || !hasWeights)
            {
                log.Add(hasWeights ? "Se ignoran los pesos del modelo y se copian los del original por cercanía." : "El modelo no trae huesos: se copian los pesos del original por cercanía.");
                if (o.Fit != false) Fit(flats, donor, log);
                Transfer(flats, donor);
                return;
            }
            var targets = new HashSet<string>(rig.Joints.Select(j => j.Name));
            var slot = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < rig.Joints.Length; i++) slot[rig.Joints[i].Name] = i;
            var used = new HashSet<int>(flats.SelectMany(f => f.Joints).SelectMany(j => j).Select(k => k.Key));
            var all = new HashSet<int>(used.Concat(g.Skins.SelectMany(s => s.Joints)));
            var direct = new Dictionary<int, int>();
            foreach (int n in all) { var t = Target(g.Nodes[n].Name, targets, o); if (t != null) direct[n] = slot[t]; }
            if (direct.Count == 0) throw new ToolException("Ningún hueso del modelo se pudo emparejar con los del juego. Usá los nombres de la plantilla de huesos, completá la tabla de huesos o activá \"Copiar pesos del original\".");
            var bone = new Dictionary<int, int>();
            var lost = new List<string>();
            foreach (int n in used)
            {
                int p = n;
                while (p >= 0 && !direct.ContainsKey(p)) p = g.Nodes[p].Parent;
                if (p >= 0) { bone[n] = direct[p]; if (p != n) lost.Add(g.Nodes[n].Name + " -> " + rig.Joints[direct[p]].Name); continue; }
                // No matched ancestor: the closest matched bone.
                var at = g.Nodes[n].World.Pos;
                int best = direct.Keys.OrderBy(k => (g.Nodes[k].World.Pos - at).Len).First();
                bone[n] = direct[best]; lost.Add(g.Nodes[n].Name + " -> " + rig.Joints[direct[best]].Name);
            }
            log.Add("Huesos: " + used.Count(n => direct.ContainsKey(n)) + "/" + used.Count + " emparejados por nombre" + (lost.Count > 0 ? "; los demás siguen a otro hueso: " + string.Join(", ", lost.Take(12)) + (lost.Count > 12 ? "…" : "") : "") + ".");

            Repose(g, flats, rig, direct, o, donor, log);

            int loose = 0;
            foreach (var f in flats)
                for (int i = 0; i < f.V.Length; i++)
                {
                    var w = new Dictionary<int, float>();
                    foreach (var k in f.Joints[i]) { w.TryGetValue(bone[k.Key], out float s); w[bone[k.Key]] = s + k.Value; }
                    if (w.Count == 0) { loose++; w[Root(rig)] = 1; }
                    SetWeights(ref f.V[i], w);
                }
            if (loose > 0) log.Add("Aviso: " + loose + " vértices sin peso quedaron pegados a la pelvis.");
        }
        static int Root(Rig r) => Math.Max(0, Array.FindIndex(r.Joints, j => j.Parent < 0));

        static void SetWeights(ref Vertex v, Dictionary<int, float> w)
        {
            var top = w.Where(k => k.Value > 0.002f).OrderByDescending(k => k.Value).Take(4).ToList();
            if (top.Count == 0) top = w.OrderByDescending(k => k.Value).Take(1).ToList();
            float sum = top.Sum(k => k.Value);
            for (int k = 0; k < 4; k++) v.SetSkin(k, k < top.Count ? top[k].Key : 0, k < top.Count ? top[k].Value / sum : 0);
        }

        /// <summary>
        /// The game animates its own skeleton, which cannot change. When the joints of the model are somewhere else (another pose, size or
        /// proportions) every piece is turned and moved with its bone until the joints match.
        /// </summary>
        static void Repose(GltfModel g, List<Flat> flats, Rig rig, Dictionary<int, int> direct, ImportOptions o, List<Part> donor, List<string> log)
        {
            int n = rig.Joints.Length;
            var user = new V3?[n];
            // The shallowest node wins when two bones go to the same one.
            foreach (var k in direct.OrderBy(k => Depth(g, k.Key))) if (user[k.Value] == null) { var p = g.Nodes[k.Key].World.Pos; user[k.Value] = new V3(-p.X, p.Y, p.Z); }
            var real = rig.Joints.Select(j => j.Bind.Pos).ToArray();
            Bounds(real, out var lo, out var hi);
            float size = Math.Max(1e-4f, (hi - lo).Len);
            var mapped = Enumerable.Range(0, n).Where(i => user[i] != null).ToList();
            float worst = mapped.Max(i => (user[i].Value - real[i]).Len);
            if (worst <= size * 0.01f) return;
            if (!o.Repose) { log.Add("Aviso: los huesos del modelo no están donde los pone el juego (diferencia de " + (worst / size * 100).ToString("0") + " %) y el ajuste de pose está apagado."); return; }

            int Up(int i) { for (int p = rig.Joints[i].Parent; p >= 0; p = rig.Joints[p].Parent) if (user[p] != null) return p; return -1; }
            // Bone lengths do not depend on the pose.
            float scale = 1;
            if (o.Fit != false)
            {
                var limbs = mapped.Where(i => Up(i) >= 0).ToList();
                float mine = limbs.Sum(i => (user[i].Value - user[Up(i)].Value).Len), game = limbs.Sum(i => (real[i] - real[Up(i)]).Len);
                if (mine > 1e-9f && game > 0 && (game / mine < .9f || game / mine > 1.1f)) scale = game / mine;
            }
            var turn = new Mat[n];
            Mat Turn(int i)
            {
                if (turn[i] != null) return turn[i];
                int up = Up(i);
                var r = up < 0 ? new Mat() : Turn(up);
                var kids = mapped.Where(k => Up(k) == i).ToList();
                string[] spine = { "SPINE", "SPINE1", "SPINE2", "NECK", "HEAD" };
                var chain = kids.Where(k => spine.Contains(rig.Joints[k].Name.ToUpperInvariant())).ToList();
                if (chain.Count > 0) kids = chain;
                else kids = kids.Where(k => rig.Joints[k].Name.IndexOf("TWIST", StringComparison.OrdinalIgnoreCase) < 0).ToList();
                if (kids.Count > 0)
                {
                    V3 du = new V3(), dr = new V3();
                    foreach (int k in kids) { du += user[k].Value - user[i].Value; dr += real[k] - real[i]; }
                    if (du.Len * scale > size * 1e-3f && dr.Len > size * 1e-3f) r = r * Mat.Arc(r.Dir(du), dr);
                }
                return turn[i] = r;
            }
            var move = new Dictionary<int, Mat>();
            foreach (var k in flats.SelectMany(f => f.Joints).SelectMany(j => j).Select(k => k.Key).Distinct())
            {
                int p = k;
                while (p >= 0 && !(direct.ContainsKey(p))) p = g.Nodes[p].Parent;
                if (p < 0) p = direct.Keys.OrderBy(x => (g.Nodes[x].World.Pos - g.Nodes[k].World.Pos).Len).First();
                int b = direct[p];
                var m = Turn(b);
                m = new Mat((float[])m.M.Clone());
                for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) m.M[i * 4 + j] *= scale;
                m.Pos = real[b] - m.Dir(user[b].Value);
                move[k] = m;
            }
            foreach (var f in flats)
                for (int i = 0; i < f.V.Length; i++)
                {
                    if (f.Joints[i].Count == 0) { f.V[i].Pos = f.V[i].Pos * scale; continue; }
                    V3 p = new V3(), q = new V3();
                    foreach (var k in f.Joints[i]) { p += move[k.Key].Point(f.V[i].Pos) * k.Value; q += move[k.Key].Dir(f.V[i].Normal) * k.Value; }
                    f.V[i].Pos = p; f.V[i].Normal = q.Unit;
                }
            log.Add("Los huesos del modelo estaban en otra posición: se llevó a la pose del juego" + (scale != 1 ? " y se escaló x" + scale.ToString("0.###") : "") + ".");
        }
        static int Depth(GltfModel g, int n) { int d = 0; for (int p = g.Nodes[n].Parent; p >= 0; p = g.Nodes[p].Parent) d++; return d; }

        /// <summary>Weights of the closest points of the original model.</summary>
        static void Transfer(List<Flat> flats, List<Part> donor)
        {
            var src = donor.Where(p => p.Skinned).SelectMany(p => p.Vertices).ToArray();
            if (src.Length == 0) throw new ToolException("El modelo original no tiene pesos para copiar.");
            foreach (var f in flats)
                Parallel.For(0, f.V.Length, i =>
                {
                    var p = f.V[i].Pos; var nrm = f.V[i].Normal;
                    var best = new float[4]; var at = new int[4];
                    for (int k = 0; k < 4; k++) { best[k] = float.MaxValue; at[k] = -1; }
                    for (int s = 0; s < src.Length; s++)
                    {
                        var d = src[s].Pos - p;
                        // A surface that looks the other way is probably the other side of the body.
                        float e = V3.Dot(d, d) * (V3.Dot(src[s].Normal, nrm) < 0 ? 2.5f : 1);
                        if (e >= best[3]) continue;
                        int k = 3;
                        while (k > 0 && best[k - 1] > e) { best[k] = best[k - 1]; at[k] = at[k - 1]; k--; }
                        best[k] = e; at[k] = s;
                    }
                    var w = new Dictionary<int, float>();
                    for (int k = 0; k < 4; k++)
                    {
                        if (at[k] < 0) continue;
                        float q = 1 / (best[k] + 1e-6f);
                        for (int j = 0; j < 4; j++) { float x = src[at[k]].Weight(j) * q; if (x > 0) { w.TryGetValue(src[at[k]].Bone(j), out float y); w[src[at[k]].Bone(j)] = x + y; } }
                    }
                    float sum = w.Values.Sum();
                    SetWeights(ref f.V[i], w.ToDictionary(k => k.Key, k => k.Value / sum));
                });
        }
    }
}
