// Stronghold.Sim / LobbyCodes.cs
//
// 逐行移植自 public/js/screens/lobby.js 的码助手：normalizeCode / codeArg / parseRoomParam / recentRooms /
// rememberRoom（0.4 已删 seatCap / hasRoomModPicker / LAYER_TEXT，座位固定 MAX_SEATS=4）。
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class LobbyCodes
    {
        /// <summary>房间码长度（shared/constants.js ROOM_CODE_LEN）。</summary>
        public const int ROOM_CODE_LEN = 4;
        /// <summary>官方座位上限（shared/constants.js MAX_SEATS）。</summary>
        public const double MAX_SEATS = 4;

        static readonly Regex CODE_RE = new Regex("^[A-Z0-9]{" + ROOM_CODE_LEN + "}$", RegexOptions.CultureInvariant);
        static readonly Regex INVITE_ROOM = new Regex("[?&]room=([A-Za-z0-9]+)", RegexOptions.CultureInvariant);
        static readonly Regex CODE_CHARS = new Regex("^[A-Z0-9]+$", RegexOptions.CultureInvariant);
        static readonly Regex NON_CODE = new Regex("[^A-Z0-9]", RegexOptions.CultureInvariant);

        /// <summary>一个 4 位大写字母数字的房间码。</summary>
        public static bool IsRoomCode(object v) => v is string s && CODE_RE.IsMatch(s);

        /// <summary>最近进过的同盟房间码（最近的在前，最多 4 个；只收 4 位大写字母数字）。</summary>
        public static List<object> RecentRooms(object stored)
        {
            var outp = new List<object>();
            if (!(stored is List<object> list)) return outp;
            foreach (var v in list)
            {
                if (!(v is string s) || !CODE_RE.IsMatch(s)) continue;
                outp.Add(s);
                if (outp.Count >= 4) break;
            }
            return outp;
        }

        /// <summary>把一个房间码记到最近列表（非法码不写，返回 null）；否则返回更新后的列表。</summary>
        public static List<object> RememberRoom(object stored, object code)
        {
            if (!IsRoomCode(code)) return null;
            string s = (string)code;
            var next = new List<object> { s };
            foreach (var v in RecentRooms(stored))
                if (!Equals(v, s)) next.Add(v);
            return next.Count > 4 ? next.GetRange(0, 4) : next;
        }

        /// <summary>
        /// 用户输入 → 房间码：接受粘贴的邀请链接（`…?room=ABCD`）、保留大写字母与数字、截到码长。
        /// </summary>
        public static string NormalizeCode(object v)
        {
            string s = v == null ? "" : (v is string vs ? vs : DataUtils.JsString(v));
            var m = INVITE_ROOM.Match(s);
            if (m.Success) s = m.Groups[1].Value;
            string up = s.ToUpperInvariant();
            string kept = NON_CODE.Replace(up, "");
            return kept.Length <= ROOM_CODE_LEN ? kept : kept.Substring(0, ROOM_CODE_LEN);
        }

        /// <summary>处理函数的第一个参数只有字符串才算码，否则退回输入框；两边都拼不出合法码时 null。</summary>
        public static string CodeArg(object arg, string field)
        {
            string k = NormalizeCode(arg is string ? arg : field);
            return CODE_RE.IsMatch(k) ? k : null;
        }

        /// <summary>深链里的房间码（`?room=CODE`）：缺省 / 非法 / 长度不在码长..码长+2 之间都返回 null。</summary>
        public static string ParseRoomParam(string search)
        {
            try
            {
                string raw = LobbyLinks.QueryGet(search, "room");
                if (string.IsNullOrEmpty(raw)) return null;
                string code = raw.Trim().ToUpperInvariant();
                if (!CODE_CHARS.IsMatch(code)) return null;
                return code.Length >= ROOM_CODE_LEN && code.Length <= ROOM_CODE_LEN + 2 ? code : null;
            }
            catch
            {
                return null;
            }
        }
    }
}
