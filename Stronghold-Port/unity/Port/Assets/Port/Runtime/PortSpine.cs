// unity/Port/Assets/Port/Runtime/PortSpine.cs
//
// Spine 3.8 骨架的运行时加载：资源树里的 `.skel` 是**二进制 3.8**（没有 .json），目录布局：
//   `assets/spine/op/<char>/front|back/<char>.{atlas,skel,png}`
//   `assets/spine/enemy/<key>/<key>.{atlas,skel,png}`、`assets/spine/token/...`
//
// spine-unity 3.8 的 `SkeletonDataAsset.CreateRuntimeInstance` 只收 TextAsset（运行时无法用 byte[] 构造），
// 所以这里走底层：Spine.Atlas（自定义 TextureLoader）+ SkeletonBinary 读出 SkeletonData，
// 再用反射塞进 SkeletonDataAsset 的私有缓存（它先查缓存，命中就不再读文件），最后 FillStateData()。
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using Spine;
using Spine.Unity;
using UnityEngine;

namespace Stronghold.Port
{
    /// <summary>
    /// 骨骼跟随点的实时读数（JS `unit.view.boneOffset`）：取骨架里第一个存在的骨骼名，
    /// 用它的世界位移换到格（骨架单位 × `WORLD_SCALE`）、世界旋转（度）与绘制朝向。
    /// `strike`：在临时骨架上把攻击片段套到首个 hit 时刻再读（打击帧姿态），不动正在播的姿态。
    /// </summary>
    public sealed class PortSpineBoneView : Stronghold.Sim.IFxBoneView
    {
        readonly SkeletonAnimation _anim;
        readonly int _flip;
        readonly float _kx;
        readonly float _ky;
        Skeleton _tmp;
        string _strikeAnim;
        float _strikeTime = -1f;

        /// <param name="flip">画出来的水平符号（−1 / +1；敌人 / 干员的朝向与 `mirrorX` 已在调用方合进来）。</param>
        /// <param name="kx">模型水平尺寸系数（enemyModelScale；干员 / 召唤物 1）。</param>
        /// <param name="ky">模型纵向拉伸（enemyModelScaleY；1 表示没有）。</param>
        public PortSpineBoneView(SkeletonAnimation anim, int flip, float kx = 1f, float ky = 1f)
        {
            _anim = anim;
            _flip = flip < 0 ? -1 : 1;
            _kx = kx > 0f ? kx : 1f;
            _ky = ky > 0f ? ky : 1f;
        }

        public SkeletonAnimation Anim => _anim;
        public int Flip => _flip;
        /// <summary>水平尺寸系数（适配器缓存按它判断要不要重建）。</summary>
        public float ScaleX => _kx;
        /// <summary>纵向拉伸。</summary>
        public float ScaleY => _ky;

        /// <summary>这次攻击的打击帧（`hits[anim][0]`，没有时取片段一半）；`BoneOffset(strike:true)` 用它采样。</summary>
        public void SetStrike(string anim, float time)
        {
            _strikeAnim = anim;
            _strikeTime = time;
        }

        /// <summary>骨架里第一个存在的骨骼（按顺序试名字）。</summary>
        public static Bone FindBone(Skeleton sk, List<string> bones)
        {
            if (sk == null || bones == null) return null;
            foreach (var n in bones)
            {
                if (string.IsNullOrEmpty(n)) continue;
                var b = sk.FindBone(n);
                if (b != null) return b;
            }
            return null;
        }

        public Stronghold.Sim.FxBoneOut BoneOffset(List<string> bones, Stronghold.Sim.FxBoneOut outp, bool strike)
        {
            var sk = _anim != null ? _anim.Skeleton : null;
            if (sk == null || bones == null) return null;
            Bone bone = FindBone(sk, bones);
            if (bone == null) return null;
            // 打击帧：在临时骨架上套一次攻击片段到首个 hit 时刻再读（不动在播的姿态）
            if (strike && !string.IsNullOrEmpty(_strikeAnim))
            {
                var anim = sk.Data.FindAnimation(_strikeAnim);
                if (anim != null)
                {
                    if (_tmp == null) _tmp = new Skeleton(sk.Data);
                    _tmp.SetToSetupPose();
                    float t = Math.Max(0f, Math.Min(_strikeTime, anim.Duration));
                    anim.Apply(_tmp, 0f, t, false, null, 1f, MixBlend.Setup, MixDirection.In);
                    _tmp.UpdateWorldTransform();
                    var sb = _tmp.FindBone(bone.Data.Name);
                    if (sb != null) bone = sb;
                }
            }
            float wx = bone.WorldX, wy = bone.WorldY;
            if (float.IsNaN(wx) || float.IsNaN(wy) || float.IsInfinity(wx) || float.IsInfinity(wy)) return null;
            // 画出来的骨骼位置：×1/320、×敌方 prefab 的尺寸系数（横向）/ 纵向拉伸（`up`），再乘朝向（units.js `boneOffset`）
            float k = PortSpine.WORLD_SCALE;
            outp.x = wx * k * _kx * _flip;
            outp.up = wy * k * _kx * _ky;      // spine 的 y 向上；JS 端因为画布 y 向下取负
            outp.angle = bone.WorldRotationX;  // 度（y 向上为正）
            outp.flip = _flip;
            return outp;
        }
    }

    public static class PortSpine
    {
        /// <summary>骨架缩放：资源单位是厘米，0.01 = 一格高（与 board3d 的 obj 缩放一致）。</summary>
        public const float SCALE = 0.01f;

        /// <summary>
        /// 官方摆放比例：骨架像素 → 世界格（`style.js` 的 `UNIT.modelScale = 1/320`）。
        /// binary 已经按 `SCALE` 缩过一次，所以挂到场景时的 localScale 是 `1/(320*SCALE)`；
        /// 这个比例**保留各模型之间的相对大小**（吉娃娃小的敌人要明显小于干员），不要按身高归一化。
        /// </summary>
        public const float WORLD_SCALE = 1f / (320f * SCALE);

        /// <summary>长前摇压缩的上限（× 节奏速度；render/spine.js `MAX_WIND_SPEEDUP`）。</summary>
        public const float MAX_WIND_SPEEDUP = 2.5f;

        /// <summary>攻击前摇的时间规划（render/spine.js `windUpPlan` 的逐行移植）。</summary>
        public struct WindUpPlan
        {
            /// <summary>片段按节奏播时的速度（一次攻击一遍）。</summary>
            public float ts;
            /// <summary>前摇压缩后的起播速度（前瞻不够长时比分片速度更快）。</summary>
            public float tsWind;
            /// <summary>起播位置（片段秒）：正好在攻击时刻走到打击帧。</summary>
            public float start;
        }

        /// <summary>
        /// `loopDur` / `hit` 是片段秒（打击帧在 `hit`），`interval` / `lead` 是游戏秒。片段按 `ts = loopDur / interval`
        /// 播；在攻击前 `lead` 秒起播时它能正好在攻击时刻走到打击帧 —— 前摇丢得不多就从 `hit − lead·ts` 起播，
        /// 否则从（接近）开头以最多 `MAX_WIND_SPEEDUP × ts` 起播。
        /// </summary>
        public static WindUpPlan PlanWindUp(float loopDur, float hit, float interval, float lead)
        {
            float ts = Mathf.Clamp(loopDur / Mathf.Max(0.08f, interval), 0.35f, 4f);
            float L = Mathf.Max(0f, lead);
            float start = Mathf.Max(0f, hit - L * ts), tsWind = ts;
            if (start > hit * 0.15f && L > 0f)
            {
                tsWind = Mathf.Min(ts * MAX_WIND_SPEEDUP, hit / L);
                start = Mathf.Max(0f, hit - L * tsWind);
            }
            return new WindUpPlan { ts = ts, tsWind = tsWind, start = start };
        }

        /// <summary>一次攻击的片段规划（render/spine.js `attack()` 的节奏部分）。</summary>
        public struct AttackPlan
        {
            /// <summary>片段速度（一次攻击一遍）。</summary>
            public float ts;
            /// <summary>起播位置（片段秒）：整遍播是 0，否则是打击帧。</summary>
            public float start;
            /// <summary>站台窗口（秒）：这期间不切基础动作。</summary>
            public float window;
            /// <summary>一次攻击整遍播（敌人 / 声明 `clipPerAttack` 的干员）。</summary>
            public bool whole;
        }

        /// <summary>
        /// 攻击片段怎么播：没有前瞻时（本工程的事件按模拟时刻消费，`lead ≡ 0`）spine.js 的 `windUp` 根本不成立，
        /// 走的是 `attack()` 的这一支 —— 没被前摇准备好的攻击**从打击帧起播**（模拟已经结算了这一击），
        /// 片段按节奏压/拉（`ts = loopDur / interval`，夹在 0.35…4），窗口是片段剩余部分走完的时间。
        /// 「一次攻击整遍播」的单位（敌人；包侧声明 `anims.clipPerAttack` 的干员）从第 0 帧播完整条，
        /// 节奏比片段短时才加速（夹在 1…4），窗口是整条片段。
        /// </summary>
        public static AttackPlan PlanAttack(float loopDur, float hit, float interval, bool clipPerAttack, bool wholeAlways)
        {
            float dur = Mathf.Max(loopDur, 1e-4f);
            float iv = Mathf.Clamp(interval > 0f ? interval : 0.1f, 0.08f, 8f);
            bool whole = clipPerAttack && (wholeAlways || iv >= dur);
            float ts = clipPerAttack
                ? Mathf.Clamp(dur / Mathf.Min(iv, dur), 1f, 4f)
                : Mathf.Clamp(dur / iv, 0.35f, 4f);
            return new AttackPlan
            {
                ts = ts,
                start = whole ? 0f : Mathf.Clamp(hit, 0f, dur),
                window = (whole ? dur : Mathf.Max(0f, dur - Mathf.Clamp(hit, 0f, dur))) / ts,
                whole = whole,
            };
        }

        static readonly Dictionary<string, SkeletonDataAsset> Cache =
            new Dictionary<string, SkeletonDataAsset>(StringComparer.Ordinal);

        /// <summary>技能片段名的前缀（spine.js `_skillPrefix`：去掉 `_Begin` / `_Start` / `_Loop` / `_End` / `_Idle`）。</summary>
        public static string SkillPrefix(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            return Regex.Replace(Regex.Replace(name, "_(?:Begin|Start|Loop|End|Idle)$", "", RegexOptions.IgnoreCase),
                "(?:Begin|Start|Loop|End|Idle)$", "", RegexOptions.IgnoreCase);
        }

        /// <summary>
        /// 技能持姿循环自己的打击片段（spine.js `_skillOwnAttack`）：同前缀的 `<prefix>_Attack`（不含 Down / Begin / End / Idle），
        /// 有同名精确的就用它，否则取排序后第一个带打击帧的。`used` 是技能自己的那几条片段，`hasHit` 判断某片段有没有打击帧。
        /// </summary>
        public static string SkillOwnAttackName(IEnumerable<string> names, string begin, string loop, string end,
            string idle, Func<string, bool> hasHit)
        {
            if (string.IsNullOrEmpty(loop) || loop.IndexOf("attack", StringComparison.OrdinalIgnoreCase) >= 0) return null;
            string prefix = SkillPrefix(string.IsNullOrEmpty(begin) ? loop : begin);
            if (prefix.Length == 0) return null;
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var n in new[] { begin, loop, end, idle }) if (!string.IsNullOrEmpty(n)) used.Add(n);
            string head = prefix + "_Attack";
            var re = new Regex("^" + Regex.Escape(prefix) + "_Attack(?:_|$)", RegexOptions.IgnoreCase);
            var cands = new List<string>();
            foreach (var n in names)
            {
                if (string.IsNullOrEmpty(n) || used.Contains(n)) continue;
                if (n.IndexOf("down", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (Regex.IsMatch(n, "_(?:begin|start|end|idle)(?:_|$)", RegexOptions.IgnoreCase)) continue;
                if (!re.IsMatch(n)) continue;
                cands.Add(n);
            }
            if (cands.Count == 0) return null;
            if (cands.Contains(head)) return head;
            cands.Sort(StringComparer.Ordinal);
            foreach (var n in cands) if (hasHit != null && hasHit(n)) return n;
            return cands[0];
        }

        static readonly MethodInfo InitWithData = typeof(SkeletonDataAsset)
            .GetMethod("InitializeWithData", BindingFlags.NonPublic | BindingFlags.Instance);

        /// <summary>atlas 页 → 资源树里的同名 png（材质用 `Spine/Skeleton`）。</summary>
        sealed class PageLoader : TextureLoader
        {
            readonly string _dir;
            public PageLoader(string dir) { _dir = dir.TrimEnd('/'); }

            public void Load(AtlasPage page, string path)
            {
                var file = Path.GetFileName(path);
                if (string.IsNullOrEmpty(Path.GetExtension(file))) file += ".png";
                var tex = PortAssets.Texture(_dir + "/" + file);
                // Spine 的 UV 以贴图左上角为原点（web 端 pixi 会把贴图翻过来）；Unity 运行时 LoadImage 得到的是
                // 左下原点，直接采样会把每个附件都取到镜像位置（人物会碎成一片片）。这里按导入器的做法上下翻一次。
                if (tex != null) tex = FlipY(tex);
                var mat = new Material(Shader.Find("Spine/Skeleton Tint") ?? Shader.Find("Spine/Skeleton")
                    ?? Shader.Find("Sprites/Default"));
                // 默认 _Color=(1,1,1,1) / _Black=(0,0,0,0) 与不透明度 1 的普通骨架完全等价；
                // 单位透明度（render/units.js 的 alpha 链）靠每个 MeshRenderer 的属性块改 `_Color.a`
                if (tex != null) mat.mainTexture = tex;
                page.rendererObject = mat;
            }

            public void Unload(object texture) { }
        }

        static readonly Dictionary<Texture2D, Texture2D> Flipped = new Dictionary<Texture2D, Texture2D>();

        static Texture2D FlipY(Texture2D src)
        {
            if (Flipped.TryGetValue(src, out var hit)) return hit;
            int w = src.width, h = src.height;
            var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = src.GetPixels32();
            var dst = new Color32[px.Length];
            for (int y = 0; y < h; y++)
                Array.Copy(px, y * w, dst, (h - 1 - y) * w, w);
            copy.SetPixels32(dst);
            copy.Apply();
            copy.wrapMode = src.wrapMode;
            copy.name = src.name + "-flip";
            Flipped[src] = copy;
            return copy;
        }

        /// <summary>加载一个骨架；缺文件或解析失败返回 null（调用方退回头像棋子）。</summary>
        public static SkeletonDataAsset Load(string dirUrl, string name)
        {
            if (string.IsNullOrEmpty(dirUrl) || string.IsNullOrEmpty(name)) return null;
            string key = dirUrl.TrimEnd('/') + "/" + name;
            if (Cache.TryGetValue(key, out var hit))
            {
                // 活着，或者确实没有这个资源（缓存里的真 null）：直接返回；
                // 「假 null」说明运行时创建的 SO 已随场景卸载被销毁（编辑器换场景），要重新加载
                if (hit != null || (object)hit == null) return hit;
            }
            SkeletonDataAsset asset = null;
            try
            {
                var atlasPath = PortAssets.FileOf(key + ".atlas");
                var skelPath = PortAssets.FileOf(key + ".skel");
                if (atlasPath != null && File.Exists(atlasPath) && skelPath != null && File.Exists(skelPath))
                {
                    // 官方 atlas 带 `pma: true`（预乘 alpha），spine-unity 3.8 的解析器不认这一行，喂进去前先剔掉；
                    // 预乘贴图正好对得上 `Spine/Skeleton` 的 `Blend One OneMinusSrcAlpha`，不用再改像素。
                    var atlasText = File.ReadAllText(atlasPath);
                    var kept = new List<string>();
                    foreach (var line in atlasText.Split('\n'))
                    {
                        if (line.TrimStart().StartsWith("pma:", StringComparison.Ordinal)) continue;
                        kept.Add(line);
                    }
                    Atlas atlas;
                    using (var reader = new StringReader(string.Join("\n", kept)))
                        atlas = new Atlas(reader, dirUrl, new PageLoader(dirUrl));
                    var binary = new SkeletonBinary(atlas) { Scale = SCALE };
                    SkeletonData data;
                    using (var stream = File.OpenRead(skelPath)) data = binary.ReadSkeletonData(stream);
                    if (data != null)
                    {
                        asset = ScriptableObject.CreateInstance<SkeletonDataAsset>();
                        asset.name = name;
                        asset.scale = SCALE;
                        // GetSkeletonData 先看 skeletonJSON 是否为空（空就 Clear），所以塞一个占位 TextAsset；
                        // 名字里不能带 .skel，否则它会尝试按二进制重读。
                        asset.skeletonJSON = new TextAsset("{}") { name = name + ".json" };
                        InitWithData.Invoke(asset, new object[] { data });   // 同时补上 skeletonData 与 stateData
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[spine] " + key + ": " + e.Message);
                asset = null;
            }
            Cache[key] = asset;
            return asset;
        }

        /// <summary>
        /// 在 `parent` 下建一个骨架实例（SkeletonAnimation）。`anim` 为空时自动挑 idle 系动画——
        /// **必须播一条动画**：setup pose 是绑定的 T/A-pose，直接摆上去四肢会摊开（看起来像部件错位）。
        /// </summary>
        public static GameObject Spawn(SkeletonDataAsset data, Transform parent, string anim = null, bool loop = true)
        {
            if (data == null) return null;
            if (string.IsNullOrEmpty(anim)) anim = FirstAnimation(data, "Idle", "Default", "idle");
            var go = new GameObject("spine_" + data.name);
            go.transform.SetParent(parent, false);
            var animation = go.AddComponent<SkeletonAnimation>();
            animation.skeletonDataAsset = data;
            animation.Initialize(true);
            if (!string.IsNullOrEmpty(anim) && animation.state != null
                && animation.Skeleton != null && animation.Skeleton.Data.FindAnimation(anim) != null)
                animation.state.SetAnimation(0, anim, loop);
            // 批处理里没有 MonoBehaviour 的 Update/LateUpdate：手动推进一次，否则骨骼还没算世界变换（部件会散开）
            animation.Update(0f);
            animation.LateUpdate();
            return go;
        }

        /// <summary>让骨架在场景里约 `tiles` 格高（骨架头部的 height 也要乘 SCALE）。</summary>
        public static float FitScale(SkeletonDataAsset data, float tiles = 1.2f)
        {
            var sd = data != null ? data.GetSkeletonData(true) : null;
            if (sd == null || sd.Height <= 0) return 1f;
            return tiles / (sd.Height * SCALE);
        }

        /// <summary>骨架里是否有某条动画（严格匹配，不做 fallback；Front/Back 规则用它判断 back 有没有倒地动作）。</summary>
        public static bool HasAnimation(SkeletonDataAsset data, string name)
        {
            var sd = data != null ? data.GetSkeletonData(true) : null;
            return sd != null && !string.IsNullOrEmpty(name) && sd.FindAnimation(name) != null;
        }

        /// <summary>骨架里第一个可用动画名（不同模型的 idle 键名不统一）。</summary>
        public static string FirstAnimation(SkeletonDataAsset data, params string[] prefer)
        {
            var sd = data != null ? data.GetSkeletonData(true) : null;
            if (sd == null) return null;
            foreach (var name in prefer)
                if (sd.FindAnimation(name) != null) return name;
            foreach (var a in sd.Animations)
                if (a != null) return a.Name;
            return null;
        }
    }
}
