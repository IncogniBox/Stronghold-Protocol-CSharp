// Stronghold.Sim / ErrText.cs
//
// 逐行移植自 shared/constants.js 的 ERR_TEXT：错误码 → 中文 msgid（原文用 N_() 标记，显示时经 t() 插值）。
// 这里保留常量原文，`Text` 只查表；渲染由 I18n.T 完成。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class ErrText
    {
        public static readonly Dictionary<string, string> ALL = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["SESSION_IN_USE"] = "此对局仍在其他窗口中，或当前浏览器无法安全恢复。请关闭原窗口后重试。",
            ["BAD_MSG"] = "无效的请求",
            ["RATE"] = "操作过于频繁",
            ["NOT_IN_ROOM"] = "你不在房间中",
            ["ROOM_NOT_FOUND"] = "未找到该同盟密钥对应的房间",
            ["ROOM_FULL"] = "房间已满",
            ["ROOM_STARTED"] = "模拟已开始",
            ["NOT_HOST"] = "只有房主可以操作",
            ["NOT_READY"] = "仍有玩家未就绪",
            ["WRONG_PHASE"] = "当前阶段无法进行该操作",
            ["NO_FUNDS"] = "资金不足",
            ["HAND_FULL"] = "整备区已满",
            ["BOARD_FULL"] = "已达到部署上限",
            ["BAD_TILE"] = "无法部署在该位置",
            ["BAD_TARGET"] = "无效的目标",
            ["SOLD_OUT"] = "已售出",
            ["MAX_LEVEL"] = "调度中心已达最高等级",
            ["NOT_YOUR_TURN"] = "尚未轮到你",
            ["ALREADY"] = "已完成该操作",
            ["TEMP_NOT_EMPTY"] = "临时整备区不为空",
            ["ELIMINATED"] = "你已被淘汰",
            ["SPECTATOR"] = "观战中无法进行该操作",
            ["MOD_UNKNOWN"] = "房间指定了本服务器没有的模组包",
            ["INTERNAL"] = "服务器内部错误",
            ["MOD_SET_LOCKED"] = "本房间的模组集合已锁定（模拟已开始，或已有博士准备就绪），要改请重开房间",
            ["MOD_CONSENT_REQUIRED"] = "本房间声明了模组：请先确认同意加载这些模组，再进入/开始",
            ["AUTH_REQUIRED"] = "本服务器需要账号：请登录或注册",
            ["BAD_CREDENTIALS"] = "账号名或口令不正确",
            ["NAME_TAKEN"] = "该代号已被占用",
            ["WEAK_PASSWORD"] = "口令至少 8 位，且不能含控制字符",
            ["PLUGIN_UNKNOWN"] = "本服务器没有安装该插件",
            ["PLUGIN_BLOCKED"] = "该插件不能在房间中启用",
            ["PLUGIN_DEPENDENCY"] = "缺少该插件需要的其他插件",
            ["PLUGIN_CONFLICT"] = "所选插件互相冲突",
            ["PLUGIN_LIMIT"] = "所选插件的素材总量超出本服务器的上限",
            ["PLUGIN_INCOMPATIBLE"] = "该插件不适配本服务器的游戏版本",
            ["PLUGIN_BUSY"] = "本服务器同时运行的插件组合已达上限，请稍后再试",
            ["PLUGIN_CONSENT"] = "还有玩家未同意运行受信任插件",
            ["PLUGIN_SCRIPTS_DISABLED"] = "服主没有启用脚本插件",
            ["PLUGIN_TRUST_PIN"] = "插件的锁文件或文件内容与服主钉住的哈希不符",
            ["PLUGIN_TRUST_PUBLIC"] = "公网监听默认禁止受信任插件",
            ["PLUGIN_SCRIPT_CONFLICT"] = "两个插件注册了同一个效果",
            ["PLUGIN_SCRIPT_OVERRIDE"] = "插件未声明要替换的官方技能",
            ["PLUGIN_SCRIPT_CHECK"] = "脚本未通过兼容性检查",
            ["CONTENT_NOT_READY"] = "仍有博士未载入房间的插件内容",
            ["PLUGIN_RULE_CONFLICT"] = "两个插件把同一个规则开关设成了不同的选项",
            ["TEST_CONFIRM"] = "这是测试房间，不计入任何记录。确认加入？",
            ["TEST_DISABLED"] = "测试模式未开启",
            ["TEST_FORBIDDEN"] = "这不是测试房间",
            // 0.4 shared/constants.js 新增的错误码
            ["SERVER_FULL"] = "服务器已满",
            ["ROOM_CODE_TAKEN"] = "固定同盟密钥已被另一个房间占用，请先关闭那个房间",
            ["VERSION_UNKNOWN"] = "本服务器没有启用该版本",
            ["VERSION_UNSUPPORTED"] = "该版本不能用于当前房间，请检查模拟方式与插件支持的版本",
            ["VERSION_VOTE"] = "切换版本投票进行中，请等投票结束",
        };

        /// <summary>JS 的 `Object.hasOwn(ERR_TEXT, code)`。</summary>
        public static bool Has(string code) => code != null && ALL.ContainsKey(code);

        /// <summary>错误码的中文 msgid；未知码 → null。</summary>
        public static string Text(string code)
            => code != null && ALL.TryGetValue(code, out var s) ? s : null;
    }
}
