using System.Buffers.Binary;
using System.Text;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// Spine 3.8 二进制骨架（`.skel`）的读取面：`tools/assets/skel.mjs parseSkel` —— 客户端那份
    /// `@pixi-spine/runtime-3.8` 的 SkeletonBinary 逐字节同序（大端读，与那份 BinaryInput 一致）。
    /// 只留下锁要的元数据：版本、动画名与时长、事件名、每个动画里 OnAttack 的时间、包围盒，以及
    /// 「图集里没有的挂点名」（缺页告警）。身体 / 皮肤 / 时间线只按格式跳过，不建对象。
    /// </summary>
    internal static class SpineSkel
    {
        internal sealed class Info
        {
            public string Version;
            public List<string> Animations = new();
            public Dictionary<string, double> Durations = new(StringComparer.Ordinal);
            public List<object> Events = new();
            public Dictionary<string, List<double>> Hits = new(StringComparer.Ordinal);
            /// <summary>`{x,y,width,height}` 或 null。</summary>
            public Dictionary<string, object> Bounds;
            public List<string> MissingRegions = new();
        }

        sealed class Input
        {
            readonly byte[] _bytes;
            int _index;
            public readonly List<string> Strings = new();

            public Input(byte[] bytes) { _bytes = bytes; }

            void Need(int n)
            {
                if (n < 0 || _index + n > _bytes.Length) throw new FormatException("truncated skeleton");
            }

            public sbyte Byte() { Need(1); return (sbyte)_bytes[_index++]; }
            public byte UByte() { Need(1); return _bytes[_index++]; }
            public bool Bool() => Byte() != 0;
            public short Short() { Need(2); short v = BinaryPrimitives.ReadInt16BigEndian(_bytes.AsSpan(_index)); _index += 2; return v; }
            public int Int32() { Need(4); int v = BinaryPrimitives.ReadInt32BigEndian(_bytes.AsSpan(_index)); _index += 4; return v; }
            public float Float() { Need(4); float v = BinaryPrimitives.ReadSingleBigEndian(_bytes.AsSpan(_index)); _index += 4; return v; }

            /// <summary>`readInt(optimizePositive)`：先按无符号 int，再按位折回有符号。</summary>
            public int Int(bool positive)
            {
                int b = Byte();
                int result = b & 127;
                if ((b & 128) != 0)
                {
                    b = Byte();
                    result |= (b & 127) << 7;
                    if ((b & 128) != 0)
                    {
                        b = Byte();
                        result |= (b & 127) << 14;
                        if ((b & 128) != 0)
                        {
                            b = Byte();
                            result |= (b & 127) << 21;
                            if ((b & 128) != 0)
                            {
                                b = Byte();
                                result |= (b & 127) << 28;
                            }
                        }
                    }
                }
                return positive ? result : (int)((uint)result >> 1) ^ -(result & 1);
            }

            public string StringRef()
            {
                int i = Int(true);
                return i == 0 ? null : Strings[i - 1];
            }

            public string String()
            {
                int byteCount = Int(true);
                if (byteCount == 0) return null;
                if (byteCount == 1) return "";
                byteCount--;
                var sb = new StringBuilder();
                for (int i = 0; i < byteCount;)
                {
                    int b = UByte();
                    switch (b >> 4)
                    {
                        case 12:
                        case 13:
                            sb.Append((char)(((b & 31) << 6) | (Byte() & 63)));
                            i += 2;
                            break;
                        case 14:
                            sb.Append((char)(((b & 15) << 12) | ((Byte() & 63) << 6) | (Byte() & 63)));
                            i += 3;
                            break;
                        default:
                            sb.Append((char)b);
                            i++;
                            break;
                    }
                }
                return sb.ToString();
            }

            public void SkipFloats(int n) { Need(n * 4); _index += n * 4; }
            public void SkipInts(int n) { Need(n * 4); _index += n * 4; }
        }

        const int CapBones = 4096, CapSlots = 4096, CapArray = 4096, CapVertices = 4096, CapFloats = 8192, CapShorts = 16384;
        static readonly object Undefined = null;

        static double Round3(double x) => Math.Floor(x * 1000.0 + 0.5) / 1000.0;

        /// <summary>`parseSkel(bytes, atlasRegions)`：读一份 3.8 骨架的元数据。</summary>
        public static Info Parse(byte[] bytes, HashSet<string> atlasRegions)
        {
            var input = new Input(bytes);
            var missing = new HashSet<string>(StringComparer.Ordinal);
            void Check(string path) { if (atlasRegions != null && path != null && !atlasRegions.Contains(path)) missing.Add(path); }

            input.String();                       // hash
            string version = input.String();
            double x = input.Float(), y = input.Float(), width = input.Float(), height = input.Float();
            bool nonessential = input.Bool();
            if (nonessential) { input.Float(); input.String(); input.String(); }

            int strings = input.Int(true);
            if (strings > 65536) throw new FormatException("too many strings");
            for (int i = 0; i < strings; i++) input.Strings.Add(input.String());

            int bones = input.Int(true);
            if (bones > CapBones) throw new FormatException("Spine bone count exceeds " + CapBones);
            for (int i = 0; i < bones; i++)
            {
                input.String();
                if (i != 0) input.Int(true);
                input.SkipFloats(7);   // rotation, x, y, scaleX, scaleY, shearX, shearY
                input.Float();          // length
                input.Int(true);        // transform mode
                input.Bool();           // skin required
                if (nonessential) input.Int32();
            }
            int slots = input.Int(true);
            if (slots > CapSlots) throw new FormatException("Spine slot count exceeds " + CapSlots);
            for (int i = 0; i < slots; i++)
            {
                input.String();
                input.Int(true);        // bone
                input.Int32();          // color
                input.Int32();          // dark color
                input.StringRef();      // attachment name
                input.Int(true);        // blend mode
            }
            int iks = input.Int(true);
            if (iks > CapArray) throw new FormatException("Spine ik count exceeds " + CapArray);
            for (int i = 0; i < iks; i++)
            {
                input.String();
                input.Int(true);
                input.Bool();
                int n = input.Int(true);
                for (int ii = 0; ii < n; ii++) input.Int(true);
                input.Int(true);        // target
                input.Float(); input.Float(); input.Byte(); input.Bool(); input.Bool(); input.Bool();
            }
            int transforms = input.Int(true);
            if (transforms > CapArray) throw new FormatException("Spine transform count exceeds " + CapArray);
            for (int i = 0; i < transforms; i++)
            {
                input.String();
                input.Int(true);
                input.Bool();
                int n = input.Int(true);
                for (int ii = 0; ii < n; ii++) input.Int(true);
                input.Int(true);        // target
                input.Bool(); input.Bool();
                input.SkipFloats(6);    // offset rotation / x / y / scale x / scale y / shear y
                input.SkipFloats(4);    // rotate / translate / scale / shear mix
            }
            int paths = input.Int(true);
            if (paths > CapArray) throw new FormatException("Spine path count exceeds " + CapArray);
            for (int i = 0; i < paths; i++)
            {
                input.String();
                input.Int(true);
                input.Bool();
                int n = input.Int(true);
                for (int ii = 0; ii < n; ii++) input.Int(true);
                input.Int(true);        // target slot
                input.Int(true);        // position mode
                input.Int(true);        // spacing mode
                input.Int(true);        // rotate mode
                input.SkipFloats(4);    // offset rotation, position, spacing, rotate mix? (5 below)
                input.Float();          // translate mix
            }

            // 默认皮肤（0 张就没皮肤）
            ReadSkin(input, null, true, nonessential, Check);
            int extraSkins = input.Int(true);
            if (extraSkins > CapArray) throw new FormatException("Spine skin count exceeds " + CapArray);
            for (int i = 0; i < extraSkins; i++) ReadSkin(input, null, false, nonessential, Check);

            int eventCount = input.Int(true);
            if (eventCount > CapArray) throw new FormatException("Spine event count exceeds " + CapArray);
            var events = new List<(string Name, bool Audio)>();
            for (int i = 0; i < eventCount; i++)
            {
                string name = input.StringRef();
                input.Int(false);
                input.Float();
                input.String();
                string audio = input.String();
                if (audio != null) { input.Float(); input.Float(); }
                events.Add((name, audio != null));
            }

            var info = new Info { Version = version ?? "" };
            int animations = input.Int(true);
            if (animations > CapArray) throw new FormatException("Spine animation count exceeds " + CapArray);
            for (int i = 0; i < animations; i++)
            {
                string name = input.String();
                double duration = ReadAnimation(input, events, out var hits);
                info.Animations.Add(name);
                info.Durations[name] = Round3(duration);
                if (hits != null)
                {
                    hits.Sort();
                    info.Hits[name] = hits.Select(Round3).ToList();
                }
            }
            foreach (var e in events) info.Events.Add(e.Name);
            double w = width, h = height;
            if (!double.IsNaN(w) && !double.IsNaN(h) && !double.IsInfinity(w) && !double.IsInfinity(h) && w > 0 && h > 0)
                info.Bounds = KitShared.M("x", Round3(x), "y", Round3(y), "width", Round3(w), "height", Round3(h));
            info.MissingRegions = missing.ToList();
            info.MissingRegions.Sort(StringComparer.Ordinal);
            return info;
        }

        /// <summary>`readSkin`：只按格式走，区域 / 网格的 path 记下来查图集。</summary>
        static void ReadSkin(Input input, object _unused, bool defaultSkin, bool nonessential, Action<string> check)
        {
            int slotCount;
            if (defaultSkin)
            {
                slotCount = input.Int(true);
                if (slotCount == 0) return;
            }
            else
            {
                input.StringRef();
                int bones = input.Int(true);
                for (int i = 0; i < bones; i++) input.Int(true);
                int iks = input.Int(true);
                for (int i = 0; i < iks; i++) input.Int(true);
                int transforms = input.Int(true);
                for (int i = 0; i < transforms; i++) input.Int(true);
                int paths = input.Int(true);
                for (int i = 0; i < paths; i++) input.Int(true);
                slotCount = input.Int(true);
            }
            if (slotCount > CapArray) throw new FormatException("Spine skin slot count exceeds " + CapArray);
            for (int i = 0; i < slotCount; i++)
            {
                input.Int(true);    // slot index
                int n = input.Int(true);
                if (n > CapArray) throw new FormatException("Spine attachment count exceeds " + CapArray);
                for (int ii = 0; ii < n; ii++)
                {
                    string attachmentName = input.StringRef();
                    ReadAttachment(input, attachmentName, nonessential, check);
                }
            }
        }

        /// <summary>`readAttachment`：按类型跳过，region / mesh / linkedmesh 的 path 交给图集检查。</summary>
        static void ReadAttachment(Input input, string attachmentName, bool nonessential, Action<string> check)
        {
            string name = input.StringRef() ?? attachmentName;
            int type = input.Byte();
            switch (type)
            {
                case 0: // region
                {
                    string path = input.StringRef();
                    input.SkipFloats(7);   // rotation, x, y, scaleX, scaleY, width, height
                    input.Int32();         // color
                    check(path ?? name);
                    break;
                }
                case 1: // bounding box
                {
                    int vertexCount = input.Int(true);
                    ReadVertices(input, vertexCount);
                    if (nonessential) input.Int32();
                    break;
                }
                case 2: // mesh
                {
                    string path = input.StringRef();
                    input.Int32();                                  // color
                    int vertexCount = input.Int(true);
                    ReadFloatArray(input, vertexCount * 2);
                    ReadShortArray(input);
                    ReadVertices(input, vertexCount);
                    input.Int(true);                                // hull length
                    if (nonessential) { ReadShortArray(input); input.SkipFloats(2); }
                    check(path ?? name);
                    break;
                }
                case 3: // linked mesh
                {
                    string path = input.StringRef();
                    input.Int32();          // color
                    input.StringRef();      // skin name
                    input.StringRef();      // parent
                    input.Bool();           // inherit deform
                    if (nonessential) input.SkipFloats(2);
                    check(path ?? name);
                    break;
                }
                case 4: // path
                {
                    input.Bool(); input.Bool();
                    int vertexCount = input.Int(true);
                    ReadVertices(input, vertexCount);
                    ReadFloatArray(input, vertexCount / 3);
                    if (nonessential) input.Int32();
                    break;
                }
                case 5: // point
                {
                    input.SkipFloats(3);   // rotation, x, y
                    if (nonessential) input.Int32();
                    break;
                }
                case 6: // clipping
                {
                    input.Int(true);
                    int vertexCount = input.Int(true);
                    ReadVertices(input, vertexCount);
                    if (nonessential) input.Int32();
                    break;
                }
                default:
                    throw new FormatException("unknown attachment type " + type);
            }
        }

        static void ReadVertices(Input input, int vertexCount)
        {
            int verticesLength = vertexCount << 1;
            if (verticesLength > CapVertices) throw new FormatException("Spine vertex count exceeds " + CapVertices);
            if (!input.Bool()) { ReadFloatArray(input, verticesLength); return; }
            for (int i = 0; i < vertexCount; i++)
            {
                int boneCount = input.Int(true);
                for (int ii = 0; ii < boneCount; ii++)
                {
                    input.Int(true);
                    input.SkipFloats(2);
                    input.Float();
                }
            }
        }

        static void ReadFloatArray(Input input, int n)
        {
            if (n > CapFloats) throw new FormatException("Spine float count exceeds " + CapFloats);
            input.SkipFloats(n);
        }

        static void ReadShortArray(Input input)
        {
            int n = input.Int(true);
            if (n > CapShorts) throw new FormatException("Spine short count exceeds " + CapShorts);
            for (int i = 0; i < n; i++) input.Short();
        }

        /// <summary>`readAnimation`：读完所有时间线，返回时长与 OnAttack 时间。</summary>
        static double ReadAnimation(Input input, List<(string Name, bool Audio)> events, out List<double> hits)
        {
            double duration = 0;
            hits = null;
            void Curve(int frameIndex, int frameCount) { if (frameIndex < frameCount - 1) ReadCurve(input); }

            int slots = input.Int(true);
            for (int i = 0; i < slots; i++)
            {
                input.Int(true);
                int n = input.Int(true);
                for (int ii = 0; ii < n; ii++)
                {
                    int type = input.Byte();
                    int frames = input.Int(true);
                    double last = 0;
                    for (int f = 0; f < frames; f++)
                    {
                        double time = input.Float();
                        last = time;
                        if (type == 0) input.StringRef();          // 附件时间线没有曲线
                        else if (type == 1) input.Int32();
                        else if (type == 2) { input.Int32(); input.Int32(); }
                        else throw new FormatException("unknown slot timeline " + type);
                        if (type != 0) Curve(f, frames);
                    }
                    duration = Math.Max(duration, last);
                }
            }
            int bones = input.Int(true);
            for (int i = 0; i < bones; i++)
            {
                input.Int(true);
                int n = input.Int(true);
                for (int ii = 0; ii < n; ii++)
                {
                    int type = input.Byte();
                    int frames = input.Int(true);
                    double last = 0;
                    for (int f = 0; f < frames; f++)
                    {
                        double time = input.Float();
                        last = time;
                        input.Float();
                        if (type != 0) input.Float();
                        Curve(f, frames);
                    }
                    duration = Math.Max(duration, last);
                }
            }
            int iks = input.Int(true);
            for (int i = 0; i < iks; i++)
            {
                input.Int(true);
                int frames = input.Int(true);
                double last = 0;
                for (int f = 0; f < frames; f++)
                {
                    last = input.Float();
                    input.Float(); input.Float();   // mix, softness
                    input.Byte(); input.Bool(); input.Bool();
                    Curve(f, frames);
                }
                duration = Math.Max(duration, last);
            }
            int transforms = input.Int(true);
            for (int i = 0; i < transforms; i++)
            {
                input.Int(true);
                int frames = input.Int(true);
                double last = 0;
                for (int f = 0; f < frames; f++)
                {
                    last = input.Float();
                    input.SkipFloats(4);
                    Curve(f, frames);
                }
                duration = Math.Max(duration, last);
            }
            int paths = input.Int(true);
            for (int i = 0; i < paths; i++)
            {
                input.Int(true);
                int n = input.Int(true);
                for (int ii = 0; ii < n; ii++)
                {
                    int type = input.Byte();
                    int frames = input.Int(true);
                    double last = 0;
                    for (int f = 0; f < frames; f++)
                    {
                        last = input.Float();
                        input.Float();
                        if (type == 2) input.Float();
                        else if (type != 0 && type != 1) throw new FormatException("unknown path timeline " + type);
                        Curve(f, frames);
                    }
                    duration = Math.Max(duration, last);
                }
            }
            int deform = input.Int(true);
            for (int i = 0; i < deform; i++)
            {
                input.Int(true);       // skin
                int n = input.Int(true);
                for (int ii = 0; ii < n; ii++)
                {
                    input.Int(true);   // slot
                    int nnn = input.Int(true);
                    for (int iii = 0; iii < nnn; iii++)
                    {
                        input.StringRef();
                        int frames = input.Int(true);
                        double last = 0;
                        for (int f = 0; f < frames; f++)
                        {
                            last = input.Float();
                            int end = input.Int(true);
                            if (end != 0)
                            {
                                input.Int(true);   // start
                                input.SkipFloats(end);
                            }
                            Curve(f, frames);
                        }
                        duration = Math.Max(duration, last);
                    }
                }
            }
            int drawOrder = input.Int(true);
            if (drawOrder > 0)
            {
                double last = 0;
                for (int i = 0; i < drawOrder; i++)
                {
                    last = input.Float();
                    int offsetCount = input.Int(true);
                    for (int ii = 0; ii < offsetCount * 2; ii++) input.Int(true);
                }
                duration = Math.Max(duration, last);
            }
            int eventCount = input.Int(true);
            if (eventCount > 0)
            {
                double last = 0;
                for (int i = 0; i < eventCount; i++)
                {
                    last = input.Float();
                    int eventData = input.Int(true);
                    input.Int(false);
                    input.Float();
                    if (input.Bool()) input.String();
                    string name = eventData >= 0 && eventData < events.Count ? events[eventData].Name : null;
                    bool audio = eventData >= 0 && eventData < events.Count && events[eventData].Audio;
                    if (audio) input.SkipFloats(2);
                    if (name != null && System.Text.RegularExpressions.Regex.IsMatch(name,
                        "^onattack$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                    {
                        hits ??= new List<double>();
                        hits.Add(last);
                    }
                }
                duration = Math.Max(duration, last);
            }
            return duration;
        }

        /// <summary>`readCurve`：0 线性、1 阶梯、2 贝塞尔（4 个控制点）。</summary>
        static void ReadCurve(Input input)
        {
            int type = input.Byte();
            if (type == 1) return;
            if (type == 2) { input.SkipFloats(4); return; }
            if (type != 0) throw new FormatException("unknown curve " + type);
        }
    }
}
