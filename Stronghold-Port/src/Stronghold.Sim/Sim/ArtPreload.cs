// Stronghold.Sim / ArtPreload.cs
//
// 各「官方美术到齐才算就绪」的门共用同一套三态：未取过（null）/ 取过但不齐（false）/ 全部到齐（true）。
// 宿主负责真正加载图片：Preload 之后每张成功调 Loaded、失败调 Failed。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public class ArtPreloadGate
    {
        /// <summary>0 = 还没取过；1 = 不是就绪；2 = 就绪。</summary>
        protected int state;

        /// <summary>还有几张没回来（-1 = 已经失败，永远不会就绪）。</summary>
        protected int left = -1;

        /// <summary>美术是否全部到齐。</summary>
        public bool Ready => state == 2;

        /// <summary>
        /// 开始预载：每页只取一次；没有 Image（宿主没有图片加载器）或前置条件不满足时连状态都不写。
        /// URL 不齐时不加载，但状态已定为「未就绪」。返回是否真的开始加载。
        /// </summary>
        public bool Preload(IList<string> urls, bool hasImage = true, bool enabled = true)
        {
            if (state != 0 || !hasImage || !enabled) return false;
            state = 1;
            if (urls == null || urls.Count == 0 || urls.Any(string.IsNullOrEmpty)) return false;
            left = urls.Count;
            return true;
        }

        /// <summary>一张图加载成功：最后一张回来才就绪。</summary>
        public void Loaded()
        {
            if (state != 1 || left <= 0) return;
            left--;
            if (left == 0) state = 2;
        }

        /// <summary>一张图加载失败：这批美术永远不会就绪。</summary>
        public void Failed()
        {
            if (state != 1) return;
            left = -1;
        }
    }
}
