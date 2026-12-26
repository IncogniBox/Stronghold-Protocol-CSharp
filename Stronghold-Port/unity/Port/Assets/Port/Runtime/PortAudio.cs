// unity/Port/Assets/Port/Runtime/PortAudio.cs
//
// 背景音乐 / 音效：曲目表在 `assets.json` 的 `audio.bgm`（prep / combat / boss / unite / lobby，每项 loop[+intro]）
// 与 `audio.sfx`（ui / battle / units / pools）。资源树里的 mp3 用 UnityWebRequestMultimedia 解码（UnityWebRequest 的
// file:// 形式），与贴图一样按 URL 缓存。批处理（-batchmode）下不建 AudioSource，只保留 URL 解析供冒烟断言。
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Stronghold.Port
{
    public sealed class PortAudio : MonoBehaviour
    {
        public static PortAudio Instance { get; private set; }

        AudioSource _music, _sfx;
        readonly Dictionary<string, AudioClip> _cache = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
        string _musicUrl;
        const float MusicVolume = 0.55f;
        Coroutine _fade;

        /// <summary>没有音频设备（批处理）时为 false。</summary>
        public bool Ready => _music != null;

        /// <summary>当前背景音乐的 URL（冒烟可断言）。</summary>
        public string MusicUrl => _musicUrl;

        void Awake()
        {
            Instance = this;
            if (Application.isBatchMode) return;
            _music = gameObject.AddComponent<AudioSource>();
            _music.loop = true;
            _music.playOnAwake = false;
            _music.volume = MusicVolume;
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfx.volume = 0.8f;
        }

        static Dictionary<string, object> Get(object o, string k)
            => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v as Dictionary<string, object> : null;

        static string Str(object o, string k)
        {
            var d = o as Dictionary<string, object>;
            return d != null && d.TryGetValue(k, out var v) ? v as string : null;
        }

        /// <summary>`assets.json` 的 `audio.bgm[key].loop`（lobby / prep / combat / boss / unite）。</summary>
        public static string BgmLoop(Dictionary<string, object> tables, string key)
        {
            var bgm = Get(Get(Get(tables, "assets"), "audio"), "bgm");
            return Str(Get(bgm, key), "loop");
        }

        /// <summary>`assets.json` 的 `audio.sfx[group][key]`（ui / battle / units）。</summary>
        public static string SfxUrl(Dictionary<string, object> tables, string group, string key)
            => Str(Get(Get(Get(Get(tables, "assets"), "audio"), "sfx"), group), key);

        /// <summary>`audio.sfx.units[charId][key]`（attack / skill / hit / die）。</summary>
        public static string SfxUnit(Dictionary<string, object> tables, string charId, string key)
            => charId == null ? null : Str(Get(Get(Get(Get(Get(tables, "assets"), "audio"), "sfx"), "units"), charId), key);

        /// <summary>`audio.sfx.battle[key]`（deploy / charDie / enemyHit / heal / leak / win / lose）。</summary>
        public static string SfxBattle(Dictionary<string, object> tables, string key)
            => SfxUrl(tables, "battle", key);

        /// <summary>累计请求过的音效数（批处理下不播，但只要接线在就会涨；冒烟断言用）。</summary>
        public static int SfxRequests { get; private set; }

        readonly Dictionary<string, float> _lastSfx = new Dictionary<string, float>(StringComparer.Ordinal);

        /// <summary>
        /// 切背景音乐（同一 URL 不重复加载）；`url` 为空则停止。`loop` 为 false 时只播一遍（Fever 的 20 秒片段），
        /// `fade` &gt; 0 时从头淡入（工坊参考实现 Fever 音乐 1 秒淡入 / 结束时场地 BGM 1 秒淡入）。
        /// </summary>
        public void PlayBgm(string url, bool loop = true, float fade = 0f)
        {
            if (!Ready) return;
            if (url == _musicUrl)
            {
                _music.loop = loop;
                return;
            }
            _musicUrl = url;
            if (_fade != null) { StopCoroutine(_fade); _fade = null; }
            if (string.IsNullOrEmpty(url))
            {
                _music.Stop();
                return;
            }
            StartCoroutine(LoadThen(url, clip =>
            {
                if (clip == null || _musicUrl != url) return;
                _music.clip = clip;
                _music.loop = loop;
                _music.volume = fade > 0f ? 0f : MusicVolume;
                _music.Play();
                if (fade > 0f) _fade = StartCoroutine(FadeIn(fade));
            }));
        }

        IEnumerator FadeIn(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                _music.volume = MusicVolume * Mathf.Clamp01(t / seconds);
                yield return null;
            }
            _music.volume = MusicVolume;
            _fade = null;
        }

        /// <summary>播一次音效（不循环，覆盖上一个）。同一个 URL 60 ms 内只响一次（密集伤害事件不叠成噪音）。</summary>
        public void PlaySfx(string url)
        {
            if (string.IsNullOrEmpty(url)) return;
            SfxRequests++;
            if (!Ready) return;
            float now = Time.unscaledTime;
            if (_lastSfx.TryGetValue(url, out var last) && now - last < 0.06f) return;
            _lastSfx[url] = now;
            StartCoroutine(LoadThen(url, clip =>
            {
                if (clip != null) _sfx.PlayOneShot(clip);
            }));
        }

        IEnumerator LoadThen(string url, Action<AudioClip> then)
        {
            if (_cache.TryGetValue(url, out var cached))
            {
                then(cached);
                yield break;
            }
            var file = PortAssets.FileOf(url);
            if (file == null || !File.Exists(file))
            {
                then(null);
                yield break;
            }
            using (var req = UnityWebRequestMultimedia.GetAudioClip(new Uri(file).AbsoluteUri, AudioType.MPEG))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning("[audio] " + url + ": " + req.error);
                    then(null);
                    yield break;
                }
                var clip = DownloadHandlerAudioClip.GetContent(req);
                _cache[url] = clip;
                then(clip);
            }
        }
    }
}
