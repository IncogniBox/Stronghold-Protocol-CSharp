// Stronghold.Sim / Match/PlayerCommon.cs
//
// 逐行移植自原工程 server/match/player/common.js —— PlayerState 各方法模块共用的小常量与 helper。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class PlayerCommon
    {
        public const int HAND_SIZE = Geo.HAND_SIZE;     // 10
        public const int TEMP_SIZE = Geo.TEMP_SIZE;     // 5
        /// <summary>`g.reward` 接受 idx 0..5。</summary>
        public const int MAX_OFFER_SLOTS = 6;

        /// <summary>`OK`（冻结的 `{ ok: true }`）。</summary>
        public static Dictionary<string, object> Ok() => new Dictionary<string, object>(StringComparer.Ordinal) { ["ok"] = true };

        /// <summary>`fail(error, detail)`：没有 detail 时不带该键。</summary>
        public static Dictionary<string, object> Fail(string error, string detail = null)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal) { ["error"] = error };
            if (!string.IsNullOrEmpty(detail)) d["detail"] = detail;
            return d;
        }
    }
}
