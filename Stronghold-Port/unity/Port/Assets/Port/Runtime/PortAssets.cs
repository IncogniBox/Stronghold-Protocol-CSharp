// unity/Port/Assets/Port/Runtime/PortAssets.cs
//
// 资源树：StreamingAssets/stronghold-assets（由 tools/import-assets.ps1 从 Forge 发行包的 asset-pack 解压）。
// 原 web 端的 `/assets/...` 路径在这里就是 <root>/assets/...，所以按 data/assets.json / local-assets.json
// 里的 path 直接读文件即可；不依赖 AssetDatabase（StreamingAssets 里的文件不参与打包导入）。
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Stronghold.Port
{
    public static class PortAssets
    {
        public static string Root => Path.Combine(Application.streamingAssetsPath, "stronghold-assets");

        /// <summary>`/assets/ui/battle/icon_sell.png` → 磁盘绝对路径。</summary>
        public static string FileOf(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;
            return Path.Combine(Root, url.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        }

        public static bool Exists(string url)
        {
            var file = FileOf(url);
            return file != null && File.Exists(file);
        }

        /// <summary>
        /// 读一张 png/jpg。Unity 内置解码不含 webp，而 `local-assets` 的部分贴图指向 `.webp`——
        /// 这时改读同目录同名的 `.png`（发行包里两者都在）。文件不存在或解码失败返回 null。
        /// `repeat` 对应 JS `makeTexture(..., { repeat: true })`（水面 / 焦散 / 云噪声在**世界坐标**里无限平铺）。
        /// </summary>
        public static Texture2D LoadTexture(string url, bool repeat = false)
        {
            var file = FileOf(url);
            // `.webp` 就算文件在也不读（Unity 内置解码不含 webp）；同目录同名的 `.png` 顶上。
            if (url != null && url.EndsWith(".webp", StringComparison.OrdinalIgnoreCase))
            {
                var png = FileOf(url.Substring(0, url.Length - 5) + ".png");
                if (png != null && File.Exists(png)) file = png;
            }
            if (file == null || !File.Exists(file)) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(File.ReadAllBytes(file)))
            {
                UnityEngine.Object.Destroy(tex);
                return null;
            }
            tex.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            return tex;
        }

        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        /// <summary>缓存版 `LoadTexture`（HUD 每帧取同一张图）；失败也缓存 null，避免反复读盘。</summary>
        public static Texture2D Texture(string url, bool repeat = false)
        {
            if (string.IsNullOrEmpty(url)) return null;
            string key = repeat ? url + "|r" : url;
            if (Cache.TryGetValue(key, out var hit))
            {
                // 真的没有（缓存 null）或还活着：直接用；「假 null」是换场景时被销毁的运行时贴图，要重读
                if (hit != null || (object)hit == null) return hit;
            }
            var tex = LoadTexture(url, repeat);
            Cache[key] = tex;
            return tex;
        }

        public static int CachedCount => Cache.Count;

        static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>(StringComparer.Ordinal);

        /// <summary>缓存版的 Sprite（战场上的单位图标）：与贴图一样按 URL 缓存。</summary>
        public static Sprite SpriteOf(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;
            if (Sprites.TryGetValue(url, out var hit))
            {
                if (hit != null || (object)hit == null) return hit;
            }
            var tex = Texture(url);
            var sprite = tex != null
                ? Sprite.Create(tex, new UnityEngine.Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f)
                : null;
            Sprites[url] = sprite;
            return sprite;
        }

        /// <summary>`local-assets.json` 的 `groups[group][key].path`（本地素材清单）。</summary>
        public static string LocalAsset(Dictionary<string, object> tables, string group, string key)
        {
            if (tables == null || !tables.TryGetValue("local-assets", out var raw)
                || !(raw is Dictionary<string, object> local)
                || !local.TryGetValue("groups", out var g) || !(g is Dictionary<string, object> groups)
                || !groups.TryGetValue(group, out var gv) || !(gv is Dictionary<string, object> entries)
                || !entries.TryGetValue(key, out var ev) || !(ev is Dictionary<string, object> entry))
                return null;
            return entry.TryGetValue("path", out var p) ? p as string : null;
        }

        static readonly Dictionary<string, string[]> DirIndex = new Dictionary<string, string[]>(StringComparer.Ordinal);

        /// <summary>
        /// 按前缀在某个资源目录里找第一张 png（`local/fx/tex` 的贴图名带 hash 后缀，如 `smoke_01-5da4e725.png`）。
        /// 目录索引只建一次；返回 `/assets/...` 形式的 URL，找不到返回 null。
        /// </summary>
        public static string FindAsset(string dirUrl, string prefix)
        {
            if (!DirIndex.TryGetValue(dirUrl, out var files))
            {
                var dir = FileOf(dirUrl);
                files = dir != null && Directory.Exists(dir)
                    ? Directory.GetFiles(dir, "*.png", SearchOption.AllDirectories)
                    : Array.Empty<string>();
                DirIndex[dirUrl] = files;
            }
            foreach (var f in files)
            {
                var name = Path.GetFileNameWithoutExtension(f);
                if (name.StartsWith(prefix + "-", StringComparison.OrdinalIgnoreCase))
                    return "/" + Path.GetRelativePath(Root, f).Replace('\\', '/');
            }
            return null;
        }
    }
}
