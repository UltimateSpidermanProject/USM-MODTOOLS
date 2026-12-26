using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace UsmModTool.Core
{
    using Obj = Dictionary<string, object>;

    /// <summary>Small glTF 2.0 writer: one buffer, one .glb file.</summary>
    public sealed class GlbWriter
    {
        readonly MemoryStream bin = new MemoryStream();
        readonly List<object> views = new List<object>(), accessors = new List<object>();
        public readonly List<object> Nodes = new List<object>(), Meshes = new List<object>(), Materials = new List<object>(), Skins = new List<object>(), Textures = new List<object>(), Images = new List<object>();
        public readonly List<int> Roots = new List<int>();
        public Obj Extras = new Obj();

        int View(byte[] data, int target)
        {
            while (bin.Length % 4 != 0) bin.WriteByte(0);
            var v = new Obj { { "buffer", 0 }, { "byteOffset", (int)bin.Length }, { "byteLength", data.Length } };
            if (target != 0) v["target"] = target;
            bin.Write(data, 0, data.Length);
            views.Add(v);
            return views.Count - 1;
        }
        public int Floats(float[] v, string type, int width, bool bounds = false, int target = 34962)
        {
            var b = new byte[v.Length * 4];
            Buffer.BlockCopy(v, 0, b, 0, b.Length);
            var a = new Obj { { "bufferView", View(b, target) }, { "componentType", 5126 }, { "count", v.Length / width }, { "type", type } };
            if (bounds)
            {
                var lo = new float[width]; var hi = new float[width];
                for (int k = 0; k < width; k++) { lo[k] = float.MaxValue; hi[k] = float.MinValue; }
                for (int i = 0; i < v.Length; i++) { lo[i % width] = Math.Min(lo[i % width], v[i]); hi[i % width] = Math.Max(hi[i % width], v[i]); }
                a["min"] = lo; a["max"] = hi;
            }
            accessors.Add(a);
            return accessors.Count - 1;
        }
        public int Shorts(ushort[] v, string type, int width)
        {
            var b = new byte[v.Length * 2];
            Buffer.BlockCopy(v, 0, b, 0, b.Length);
            accessors.Add(new Obj { { "bufferView", View(b, 34962) }, { "componentType", 5123 }, { "count", v.Length / width }, { "type", type } });
            return accessors.Count - 1;
        }
        public int Bytes(byte[] v, string type, int width, bool normalized)
        {
            accessors.Add(new Obj { { "bufferView", View(v, 34962) }, { "componentType", 5121 }, { "normalized", normalized }, { "count", v.Length / width }, { "type", type } });
            return accessors.Count - 1;
        }
        public int Indices(int[] v)
        {
            var b = new byte[v.Length * 4];
            Buffer.BlockCopy(v, 0, b, 0, b.Length);
            accessors.Add(new Obj { { "bufferView", View(b, 34963) }, { "componentType", 5125 }, { "count", v.Length }, { "type", "SCALAR" } });
            return accessors.Count - 1;
        }
        public int Texture(string name, byte[] png)
        {
            Images.Add(new Obj { { "name", name }, { "mimeType", "image/png" }, { "bufferView", View(png, 0) } });
            Textures.Add(new Obj { { "source", Images.Count - 1 }, { "name", name } });
            return Textures.Count - 1;
        }
        public byte[] Finish()
        {
            while (bin.Length % 4 != 0) bin.WriteByte(0);
            var doc = new Obj
            {
                { "asset", new Obj { { "version", "2.0" }, { "generator", "USM Mod Tool" }, { "extras", Extras } } },
                { "scene", 0 }, { "scenes", new object[] { new Obj { { "nodes", Roots } } } }, { "nodes", Nodes }
            };
            void Add(string k, List<object> l) { if (l.Count > 0) doc[k] = l; }
            Add("meshes", Meshes); Add("materials", Materials); Add("skins", Skins); Add("textures", Textures); Add("images", Images); Add("accessors", accessors); Add("bufferViews", views);
            if (bin.Length > 0) doc["buffers"] = new object[] { new Obj { { "byteLength", (int)bin.Length } } };
            var json = Encoding.UTF8.GetBytes(new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 200 }.Serialize(doc));
            int jl = Bin.Align(json.Length, 4);
            var o = new byte[12 + 8 + jl + (bin.Length > 0 ? 8 + (int)bin.Length : 0)];
            Bin.Put(o, 0, 0x46546C67u); Bin.Put(o, 4, 2u); Bin.Put(o, 8, (uint)o.Length);
            Bin.Put(o, 12, (uint)jl); Bin.Put(o, 16, 0x4E4F534Au);
            for (int i = 0; i < jl; i++) o[20 + i] = i < json.Length ? json[i] : (byte)' ';
            if (bin.Length > 0)
            {
                Bin.Put(o, 20 + jl, (uint)bin.Length); Bin.Put(o, 24 + jl, 0x004E4942u);
                Buffer.BlockCopy(bin.GetBuffer(), 0, o, 28 + jl, (int)bin.Length);
            }
            return o;
        }
    }

    public sealed class GNode
    {
        public string Name;
        public int Parent = -1, Mesh = -1, Skin = -1;
        public Mat Local, World;
        public Obj Extras;
    }
    public sealed class GPrimitive
    {
        public V3[] Pos, Normal;
        public float[] Uv;
        public uint[] Color;
        /// <summary>Per vertex, up to eight pairs (joint of the skin, weight).</summary>
        public List<KeyValuePair<int, float>>[] Skin;
        public int[] Triangles;
        public int Material = -1;
    }
    public sealed class GMaterial { public string Name; public byte[] Image; public string ImageName; public float[] Factor = { 1, 1, 1, 1 }; public bool Transparent; }
    public sealed class GSkin { public int[] Joints; public Mat[] InverseBind; }

    /// <summary>Reads .glb and .gltf models: what Blender, Maya and 3ds Max exporters write.</summary>
    public sealed class GltfModel
    {
        public readonly List<GNode> Nodes = new List<GNode>();
        public readonly List<List<GPrimitive>> Meshes = new List<List<GPrimitive>>();
        public readonly List<string> MeshNames = new List<string>();
        public readonly List<GMaterial> Materials = new List<GMaterial>();
        public readonly List<GSkin> Skins = new List<GSkin>();

        Obj doc;
        byte[][] buffers;
        string folder;

        static Obj O(object v) => v as Obj;
        static IList<object> L(object v) => v is object[] a ? a : v is System.Collections.ArrayList al ? al.ToArray() : new object[0];
        static object G(Obj o, string k) => o != null && o.TryGetValue(k, out var v) ? v : null;
        static int I(Obj o, string k, int d) { var v = G(o, k); return v == null ? d : Convert.ToInt32(v); }
        static string S(Obj o, string k) => G(o, k) as string;
        static float[] F(object v) => L(v).Select(x => Convert.ToSingle(x)).ToArray();

        public static GltfModel Load(string path)
        {
            var g = new GltfModel { folder = Path.GetDirectoryName(Path.GetFullPath(path)) };
            var d = File.ReadAllBytes(path);
            string json; byte[] chunk = null;
            if (d.Length > 20 && Bin.U32(d, 0) == 0x46546C67)
            {
                if (Bin.U32(d, 4) != 2) throw new ToolException("Solo se admite glTF 2.0.");
                int n = Bin.I32(d, 12);
                json = Encoding.UTF8.GetString(Bin.Slice(d, 20, n));
                if (28 + n <= d.Length) chunk = Bin.Slice(d, 28 + n, Bin.I32(d, 20 + n));
            }
            else json = Encoding.UTF8.GetString(d).TrimStart('\uFEFF');
            try { g.doc = O(new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 200 }.DeserializeObject(json)); }
            catch (ArgumentException) { throw new ToolException("El archivo no es un glTF válido. Exportalo como glTF Binary (.glb)."); }
            if (g.doc == null) throw new ToolException("El archivo no es un glTF válido.");
            foreach (var x in L(G(g.doc, "extensionsRequired")))
                if ((string)x != "KHR_texture_transform" && (string)x != "KHR_materials_unlit")
                    throw new ToolException("El modelo usa la extensión " + x + ". Exportalo sin compresión (sin Draco, sin meshopt).");
            g.buffers = L(G(g.doc, "buffers")).Select(b => S(O(b), "uri") == null ? chunk ?? throw new ToolException("Falta el bloque de datos del GLB.") : g.Uri(S(O(b), "uri"))).ToArray();
            g.Read();
            return g;
        }

        byte[] Uri(string uri)
        {
            if (uri.StartsWith("data:")) return Convert.FromBase64String(uri.Substring(uri.IndexOf(',') + 1));
            var p = Path.GetFullPath(Path.Combine(folder, System.Uri.UnescapeDataString(uri)));
            if (!p.StartsWith(folder, StringComparison.OrdinalIgnoreCase)) throw new ToolException("El modelo apunta a un archivo fuera de su carpeta: " + uri);
            if (!File.Exists(p)) throw new ToolException("Falta un archivo del modelo: " + uri);
            return File.ReadAllBytes(p);
        }

        void Read()
        {
            var nodes = L(G(doc, "nodes")).Select(O).ToList();
            foreach (var n in nodes)
            {
                Mat m;
                if (G(n, "matrix") != null) m = new Mat(F(G(n, "matrix")));
                else m = Mat.Trs(G(n, "translation") == null ? new float[3] : F(G(n, "translation")), G(n, "rotation") == null ? new float[] { 0, 0, 0, 1 } : F(G(n, "rotation")), G(n, "scale") == null ? new float[] { 1, 1, 1 } : F(G(n, "scale")));
                Nodes.Add(new GNode { Name = S(n, "name") ?? "", Local = m, Mesh = I(n, "mesh", -1), Skin = I(n, "skin", -1), Extras = O(G(n, "extras")) });
            }
            for (int i = 0; i < nodes.Count; i++) foreach (var c in L(G(nodes[i], "children"))) Nodes[Convert.ToInt32(c)].Parent = i;
            Mat World(int i, int depth)
            {
                if (depth > Nodes.Count) throw new ToolException("La jerarquía del modelo tiene un ciclo.");
                var n = Nodes[i];
                return n.World ?? (n.World = n.Parent < 0 ? n.Local : n.Local * World(n.Parent, depth + 1));
            }
            for (int i = 0; i < Nodes.Count; i++) World(i, 0);

            foreach (var s in L(G(doc, "skins")).Select(O))
            {
                var j = L(G(s, "joints")).Select(Convert.ToInt32).ToArray();
                var ibm = new Mat[j.Length];
                if (G(s, "inverseBindMatrices") != null)
                {
                    var v = Accessor(I(s, "inverseBindMatrices", 0), 16);
                    for (int k = 0; k < j.Length; k++) ibm[k] = new Mat(v.Skip(k * 16).Take(16).ToArray());
                }
                else for (int k = 0; k < j.Length; k++) ibm[k] = new Mat();
                Skins.Add(new GSkin { Joints = j, InverseBind = ibm });
            }

            var textures = L(G(doc, "textures")).Select(O).ToList();
            var images = L(G(doc, "images")).Select(O).ToList();
            var loaded = new byte[images.Count][];
            foreach (var m in L(G(doc, "materials")).Select(O))
            {
                var r = new GMaterial { Name = S(m, "name") ?? "material_" + Materials.Count };
                var pbr = O(G(m, "pbrMetallicRoughness"));
                if (G(pbr, "baseColorFactor") != null) r.Factor = F(G(pbr, "baseColorFactor"));
                r.Transparent = S(m, "alphaMode") == "BLEND" || S(m, "alphaMode") == "MASK";
                int t = I(O(G(pbr, "baseColorTexture")), "index", -1);
                int src = t >= 0 && t < textures.Count ? I(textures[t], "source", -1) : -1;
                if (src >= 0 && src < images.Count)
                {
                    var im = images[src];
                    if (loaded[src] == null) loaded[src] = S(im, "uri") != null ? Uri(S(im, "uri")) : ViewBytes(I(im, "bufferView", 0));
                    r.Image = loaded[src];
                    r.ImageName = S(im, "name") ?? (S(im, "uri") != null && !S(im, "uri").StartsWith("data:") ? Path.GetFileNameWithoutExtension(S(im, "uri")) : r.Name);
                }
                Materials.Add(r);
            }
            foreach (var m in L(G(doc, "meshes")).Select(O))
            {
                MeshNames.Add(S(m, "name") ?? "");
                Meshes.Add(L(G(m, "primitives")).Select(p => ReadPrimitive(O(p))).Where(p => p != null).ToList());
            }
        }

        byte[] ViewBytes(int i)
        {
            var v = O(L(G(doc, "bufferViews"))[i]);
            return Bin.Slice(buffers[I(v, "buffer", 0)], I(v, "byteOffset", 0), I(v, "byteLength", 0));
        }

        float[] Accessor(int index, int width)
        {
            var a = O(L(G(doc, "accessors"))[index]);
            int[] widths = { 1, 2, 3, 4, 16 };
            int real = widths[Array.IndexOf(new[] { "SCALAR", "VEC2", "VEC3", "VEC4", "MAT4" }, S(a, "type"))];
            if (real != width && !(width == 4 && real == 3)) throw new ToolException("El glTF tiene un dato con un tipo inesperado.");
            int count = I(a, "count", 0), type = I(a, "componentType", 5126);
            bool norm = G(a, "normalized") is bool b && b;
            var o = new float[count * width];
            if (width == 4 && real == 3) for (int i = 0; i < count; i++) o[i * 4 + 3] = 1;
            if (G(a, "bufferView") != null) Fill(I(a, "bufferView", 0), I(a, "byteOffset", 0), count, null);
            var sp = O(G(a, "sparse"));
            if (sp != null)
            {
                int n = I(sp, "count", 0);
                var ix = O(G(sp, "indices"));
                var raw = ViewBytes(I(ix, "bufferView", 0));
                int io = I(ix, "byteOffset", 0), it = I(ix, "componentType", 5123);
                var at = Enumerable.Range(0, n).Select(k => it == 5121 ? raw[io + k] : it == 5123 ? Bin.U16(raw, io + k * 2) : Bin.I32(raw, io + k * 4)).ToArray();
                Fill(I(O(G(sp, "values")), "bufferView", 0), I(O(G(sp, "values")), "byteOffset", 0), n, at);
            }
            return o;

            void Fill(int view, int offset, int n, int[] at)
            {
                var v = O(L(G(doc, "bufferViews"))[view]);
                int size = type == 5120 || type == 5121 ? 1 : type == 5122 || type == 5123 ? 2 : 4;
                int stride = at == null ? I(v, "byteStride", size * real) : size * real;
                var data = buffers[I(v, "buffer", 0)];
                int start = I(v, "byteOffset", 0) + offset;
                for (int i = 0; i < n; i++) for (int k = 0; k < real; k++)
                {
                    int p = start + i * stride + k * size;
                    if (p < 0 || p + size > data.Length) throw new ToolException("El glTF está cortado.");
                    float x = type == 5126 ? BitConverter.ToSingle(data, p) : type == 5125 ? Bin.U32(data, p) : type == 5123 ? BitConverter.ToUInt16(data, p) : type == 5122 ? BitConverter.ToInt16(data, p) : type == 5121 ? data[p] : (sbyte)data[p];
                    if (norm) x = type == 5123 ? x / 65535 : type == 5121 ? x / 255 : type == 5122 ? Math.Max(-1, x / 32767) : Math.Max(-1, x / 127);
                    if (float.IsNaN(x) || float.IsInfinity(x)) throw new ToolException("El modelo tiene coordenadas inválidas (NaN).");
                    o[(at == null ? i : at[i]) * width + k] = x;
                }
            }
        }

        GPrimitive ReadPrimitive(Obj p)
        {
            int mode = I(p, "mode", 4);
            if (mode < 4) return null; // points and lines
            var at = O(G(p, "attributes"));
            if (G(at, "POSITION") == null) return null;
            V3[] Vec(string k) { var v = Accessor(I(at, k, 0), 3); return Enumerable.Range(0, v.Length / 3).Select(i => new V3(v[i * 3], v[i * 3 + 1], v[i * 3 + 2])).ToArray(); }
            var r = new GPrimitive { Pos = Vec("POSITION"), Material = I(p, "material", -1) };
            if (G(at, "NORMAL") != null) r.Normal = Vec("NORMAL");
            if (G(at, "TEXCOORD_0") != null) r.Uv = Accessor(I(at, "TEXCOORD_0", 0), 2);
            if (G(at, "COLOR_0") != null)
            {
                var c = Accessor(I(at, "COLOR_0", 0), 4);
                uint B(float v) => (uint)Math.Max(0, Math.Min(255, v * 255 + 0.5f));
                r.Color = Enumerable.Range(0, c.Length / 4).Select(i => B(c[i * 4 + 3]) << 24 | B(c[i * 4]) << 16 | B(c[i * 4 + 1]) << 8 | B(c[i * 4 + 2])).ToArray();
            }
            for (int set = 0; G(at, "JOINTS_" + set) != null && G(at, "WEIGHTS_" + set) != null; set++)
            {
                var j = Accessor(I(at, "JOINTS_" + set, 0), 4); var w = Accessor(I(at, "WEIGHTS_" + set, 0), 4);
                if (r.Skin == null) r.Skin = Enumerable.Range(0, r.Pos.Length).Select(_ => new List<KeyValuePair<int, float>>(4)).ToArray();
                for (int i = 0; i < j.Length; i++) if (w[i] > 0) r.Skin[i / 4].Add(new KeyValuePair<int, float>((int)j[i], w[i]));
            }
            var idx = G(p, "indices") != null ? Accessor(I(p, "indices", 0), 1).Select(x => (int)x).ToArray() : Enumerable.Range(0, r.Pos.Length).ToArray();
            var t = new List<int>(idx.Length);
            void Face(int a, int b, int c) { if (a != b && b != c && a != c) { t.Add(a); t.Add(b); t.Add(c); } }
            if (mode == 4) for (int i = 0; i + 2 < idx.Length; i += 3) Face(idx[i], idx[i + 1], idx[i + 2]);
            else if (mode == 5) for (int i = 0; i + 2 < idx.Length; i++) { if ((i & 1) == 0) Face(idx[i], idx[i + 1], idx[i + 2]); else Face(idx[i + 1], idx[i], idx[i + 2]); }
            else for (int i = 1; i + 1 < idx.Length; i++) Face(idx[0], idx[i], idx[i + 1]);
            if (t.Any(i => i < 0 || i >= r.Pos.Length)) throw new ToolException("El modelo tiene caras que apuntan a vértices inexistentes.");
            r.Triangles = t.ToArray();
            return r;
        }
    }
}
