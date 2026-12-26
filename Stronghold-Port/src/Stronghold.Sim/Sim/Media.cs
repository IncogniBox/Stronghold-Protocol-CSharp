// Stronghold.Sim / Media.cs
//
// 逐行移植自 shared/media.js：无扩展名音频路由的常量。
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class Media
    {
        /// <summary>server/http/media.js 提供的无扩展名音频路由前缀。</summary>
        public const string MEDIA_PREFIX = "/media/";

        /// <summary>/media/… 可以解析到的扩展名（服务器按此顺序尝试）。</summary>
        public static readonly string[] AUDIO_EXTS = { ".mp3", ".m4a", ".aac", ".ogg", ".oga", ".opus", ".wav" };
    }
}
