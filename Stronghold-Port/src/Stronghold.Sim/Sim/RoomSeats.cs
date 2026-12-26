// Stronghold.Sim / RoomSeats.cs
//
// 逐行移植自 public/js/screens/room.js 的座位助手：normalizeSeats / aiLastOption（0.4 已删
// seatCapRoomRange / isAlignBlocked / hostStartAlignBlocked，座位固定 solo 1 / 其余 MAX_SEATS）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class RoomSeats
    {
        /// <summary>官方房间的上限（shared/constants.js MAX_SEATS）。</summary>
        public const double MAX_SEATS = 4;

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool IsInt(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        /// <summary>座位铺到房间容量（solo 1、否则官方 4），每格是座位记录或 null。</summary>
        public static List<object> NormalizeSeats(Dictionary<string, object> room)
        {
            double cap = Equals(Get(room, "mode"), "solo") ? 1 : MAX_SEATS;
            var src = Get(room, "seats") as List<object>;
            var outp = new List<object>();
            for (int i = 0; i < (int)cap; i++)
            {
                object s = src != null && i < src.Count ? src[i] : null;
                if (s is Dictionary<string, object> rec)
                {
                    var copy = new Dictionary<string, object>(rec, StringComparer.Ordinal);
                    copy["seat"] = IsInt(Get(rec, "seat")) ? Get(rec, "seat") : (double)i;
                    outp.Add(copy);
                }
                else if (s is List<object> arr)
                {
                    var copy = new Dictionary<string, object>(StringComparer.Ordinal);
                    for (int k = 0; k < arr.Count; k++) copy[k.ToString()] = arr[k];
                    copy["seat"] = (double)i;
                    outp.Add(copy);
                }
                else outp.Add(null);
            }
            return outp;
        }

        /// <summary>协作房间的「AI 队友最后选择」：solo 房间没有（null），否则给出状态与能不能改（只有房主）。</summary>
        public static Dictionary<string, object> AiLastOption(Dictionary<string, object> room, object myId)
        {
            if (room == null || Equals(Get(room, "mode"), "solo")) return null;
            object hostId = Get(room, "hostId");
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["on"] = Equals(Get(room, "aiPicksLast"), true),
                ["editable"] = hostId != null && JsStrictEquals(hostId, myId),
            };
        }

        static bool JsStrictEquals(object a, object b)
        {
            if (a is string sa && b is string sb) return string.Equals(sa, sb, StringComparison.Ordinal);
            if (a is double da && b is double db) return da == db;
            if (a is bool ba && b is bool bb) return ba == bb;
            return ReferenceEquals(a, b);
        }
    }
}
