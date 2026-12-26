// Stronghold.Sim / Namecards.cs
//
// 逐行移植自原工程 shared/namecards.js：官方「个人名片」34 个主题的目录（id 是协议稳定键）。
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class Namecards
    {
        public static readonly List<object> NAMECARDS = new List<object>
        {
            Card("nc00", "默认"), Card("nc01", "☆超新星☆"), Card("nc02", "冰纹玉釉"), Card("nc03", "布道人"),
            Card("nc04", "渡星客"), Card("nc05", "合照"), Card("nc06", "弧光"), Card("nc07", "回溯"),
            Card("nc08", "集锦"), Card("nc09", "健将"), Card("nc10", "剧幕"), Card("nc11", "决意"),
            Card("nc12", "梦人"), Card("nc13", "暖意"), Card("nc14", "飘游"), Card("nc15", "青漾"),
            Card("nc16", "山水"), Card("nc17", "圣境"), Card("nc18", "失语者"), Card("nc19", "时序花圃"),
            Card("nc20", "甜意"), Card("nc21", "雾色秘访"), Card("nc22", "戏中身"), Card("nc23", "险途"),
            Card("nc24", "行者"), Card("nc25", "演算"), Card("nc26", "邀月"), Card("nc27", "一起去狩猎喵！"),
            Card("nc28", "移星桂冠"), Card("nc29", "遗君"), Card("nc30", "熠曲丰碑"), Card("nc31", "永恒的演出"),
            Card("nc32", "月落镜水"), Card("nc33", "祝鼓祭"),
        };

        static Dictionary<string, object> Card(string id, string name) => KitShared.M("id", id, "name", name);

        /// <summary>全部合法 id，按显示顺序。</summary>
        public static readonly List<string> NAMECARD_IDS = BuildIds();

        static List<string> BuildIds()
        {
            var l = new List<string>();
            foreach (var c in NAMECARDS) l.Add((string)((Dictionary<string, object>)c)["id"]);
            return l;
        }

        /// <summary>一张名片美术的 URL（`ui/namecards.js namecardUrl`；模板字符串语义，null → "null"）。</summary>
        public static string NamecardUrl(object id)
            => "/assets/ui/namecard/" + (id == null ? "null" : DataUtils.JsString(id)) + ".png";

        /// <summary>id → 目录里的那一条（未知 id、非字符串 id 都返回 null）。</summary>
        public static Dictionary<string, object> NamecardOf(object id)
        {
            if (!(id is string s)) return null;
            foreach (var c in NAMECARDS)
            {
                var card = (Dictionary<string, object>)c;
                if (Equals(card["id"], s)) return card;
            }
            return null;
        }
    }
}
