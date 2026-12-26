// Stronghold.Sim / LobbyLinks.cs
//
// `new URLSearchParams(search)` 的最小移植（0.4 已删 screens/lobbyLinks.js 与 `?playtest` 深链；
// `LobbyCodes.ParseRoomParam` 仍用它读 `?room=`）。
using System;
using System.Collections.Generic;
using System.Text;

namespace Stronghold.Sim
{
    public static class LobbyLinks
    {
        /// <summary>`new URLSearchParams(search).get(name)`：第一个同名参数的值，没有则 null。</summary>
        public static string QueryGet(string search, string name)
        {
            foreach (var kv in ParseQuery(search))
                if (kv.Key == name) return kv.Value;
            return null;
        }

        /// <summary>
        /// `new URLSearchParams(search)` 的解析：去掉一个前导 `?`、按 `&` 切段（空段跳过）、每段在第一个 `=` 处
        /// 分成名 / 值（没有 `=` 时值是空串），`+` → 空格，`%XX` 按 UTF-8 解码（非法序列按替换字符处理）。
        /// </summary>
        static List<KeyValuePair<string, string>> ParseQuery(string search)
        {
            var outp = new List<KeyValuePair<string, string>>();
            string s = search ?? "";
            if (s.StartsWith("?")) s = s.Substring(1);
            if (s.Length == 0) return outp;
            foreach (var seq in s.Split('&'))
            {
                if (seq.Length == 0) continue;
                int eq = seq.IndexOf('=');
                string name = eq < 0 ? seq : seq.Substring(0, eq);
                string val = eq < 0 ? "" : seq.Substring(eq + 1);
                outp.Add(new KeyValuePair<string, string>(DecodeForm(name), DecodeForm(val)));
            }
            return outp;
        }

        /// <summary>application/x-www-form-urlencoded 的字节解码：`+` 先变空格，再逐字节解 `%XX`，最后 UTF-8。</summary>
        static string DecodeForm(string s)
        {
            var bytes = new List<byte>(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (ch == '+')
                {
                    bytes.Add(0x20);
                    continue;
                }
                if (ch == '%' && i + 2 < s.Length && IsHex(s[i + 1]) && IsHex(s[i + 2]))
                {
                    bytes.Add((byte)(HexVal(s[i + 1]) * 16 + HexVal(s[i + 2])));
                    i += 2;
                    continue;
                }
                if (ch <= 0x7f)
                {
                    bytes.Add((byte)ch);
                    continue;
                }
                if (char.IsHighSurrogate(ch) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                {
                    bytes.AddRange(Encoding.UTF8.GetBytes(s.Substring(i, 2)));
                    i++;
                    continue;
                }
                bytes.AddRange(Encoding.UTF8.GetBytes(ch.ToString()));
            }
            return Encoding.UTF8.GetString(bytes.ToArray());
        }

        static bool IsHex(char c) => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');

        static int HexVal(char c)
            => c >= '0' && c <= '9' ? c - '0' : (c >= 'a' && c <= 'f' ? c - 'a' + 10 : c - 'A' + 10);
    }
}
