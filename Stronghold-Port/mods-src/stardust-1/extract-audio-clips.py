"""从官方客户端音频 AB 提取缺失的干员语音与攻击/命中/技能音效（UnityPy + aklz4 + ffmpeg）。
用法：python mods-src/stardust-1/extract-audio-clips.py
读取 %TEMP%/sp-missing-audio/jobs.json（由 extract-missing-audio.mjs 输出）。
"""
import json, os, subprocess, sys, tempfile
from pathlib import Path
sys.path.insert(0, r'D:/Stronghold-Protocol/工作区/AUE/.cache/oracle-shallow/tools/local-extract')
import aklz4  # noqa: F401
import UnityPy

GAME = Path(r'D:/Hypergryph/Hypergryph Launcher/games/Arknights/Arknights_Data')
BASE_SND = GAME / 'StreamingAssets/AB/Windows/audio/sound_beta_2'
PERSIST_SND = GAME / 'PersistentData/Bundles/audio/sound_beta_2'
PUB = Path(r'D:/Stronghold-Protocol/上游/v0.4.2/public')
FFMPEG = r'D:/Stronghold-Protocol/资产区/塞壬音乐/ffmpeg.exe'
TMP = Path(tempfile.gettempdir()) / 'sp-audio-wav'
TMP.mkdir(parents=True, exist_ok=True)

def to_mp3(wav_bytes, out_path):
    out_path.parent.mkdir(parents=True, exist_ok=True)
    tmp = TMP / (out_path.stem + '.wav')
    tmp.write_bytes(wav_bytes)
    r = subprocess.run([FFMPEG, '-hide_banner', '-loglevel', 'error', '-y', '-i', str(tmp),
                        '-codec:a', 'libmp3lame', '-b:a', '96k', '-ac', '1', str(out_path)],
                       capture_output=True, text=True)
    try: tmp.unlink()
    except OSError: pass
    if r.returncode != 0:
        print('ffmpeg fail', out_path.name, r.stderr.strip()[:200])
        return False
    return True

def clip_samples(clip):
    try:
        s = clip.samples
        if s:
            for v in s.values():
                if isinstance(v, (bytes, bytearray)) and len(v) > 44:
                    return bytes(v)
    except Exception as e:
        print('  sample decode fail', getattr(clip, 'm_Name', '?'), str(e)[:120])
    return None

def extract_voice(jobs):
    ok = fail = skip = 0
    for job in jobs:
        todo = [c for c in job['clips'] if not Path(c['out']).is_file()]
        if not todo: skip += len(job['clips']); continue
        bundle = Path(job['bundle'])
        if not bundle.is_file():
            print('missing voice bundle', bundle); fail += len(todo); continue
        env = UnityPy.load(str(bundle))
        wanted = {c['clip'].lower(): c for c in todo}
        got = 0
        for o in env.objects:
            if o.type.name != 'AudioClip': continue
            try:
                d = o.read()
            except Exception:
                continue
            name = str(getattr(d, 'm_Name', '')).lower()
            c = wanted.get(name)
            if not c: continue
            wav = clip_samples(d)
            if wav and to_mp3(wav, Path(c['out'])):
                ok += 1; got += 1
            else:
                fail += 1
            wanted.pop(name, None)
            if not wanted: break
        for n, c in wanted.items():
            print('  voice clip not found', job['id'], job['lang'], n)
            fail += 1
        print(f"voice {job['lang']} {job['id']}: {got}/{len(todo)}")
    print('VOICE done ok', ok, 'fail', fail, 'skip', skip)

def bundle_index(bundle):
    env = UnityPy.load(str(bundle))
    out = []
    for k, v in env.container.items():
        low = k.lower()
        if low.endswith('.wav') or low.endswith('.ogg'):
            out.append((low.rsplit('/', 1)[-1].rsplit('.', 1)[0], k, v))
    return env, out

def extract_sfx(missing):
    # logical path without ext -> desired outputs
    need = {}
    for u in missing:
        rel = u[len('/assets/audio/sfx/'):]  # e.g. player/p_atk/x.mp3
        key = rel.rsplit('.', 1)[0].lower()
        out = PUB / 'assets/audio/sfx' / rel
        need.setdefault(key, []).append(out)
    bundles = []
    for d in (BASE_SND / 'player', PERSIST_SND / 'player'):
        if d.is_dir():
            for b in sorted(d.glob('*.ab')):
                bundles.append(b)
    # also root btl_snd / general bundles if any paths outside player appear
    for d in (BASE_SND, PERSIST_SND):
        for pat in ('btl_snd_*.ab', 'general_*.ab'):
            for b in sorted(d.glob(pat)):
                bundles.append(b)
    done = set()
    for b in bundles:
        if not need: break
        try:
            env, entries = bundle_index(b)
        except Exception as e:
            print('load fail', b.name, str(e)[:100]); continue
        match = []
        for name, path, ptr in entries:
            # container path dyn/audio/sound_beta_2/player/p_atk/x.wav -> player/p_atk/x
            p = path.lower()
            i = p.find('/sound_beta_2/')
            logical = p[i + len('/sound_beta_2/'):].rsplit('.', 1)[0] if i >= 0 else None
            if logical and logical in need and logical not in done:
                match.append((logical, path, ptr, name))
        if not match: continue
        have = {logical: (path, ptr, name) for logical, path, ptr, name in match}
        for o in env.objects:
            if o.type.name != 'AudioClip': continue
            try:
                d = o.read()
            except Exception:
                continue
            nm = str(getattr(d, 'm_Name', '')).lower()
            hit = [k for k, (path, ptr, name) in have.items() if name == nm or path.rsplit('/', 1)[-1].rsplit('.', 1)[0] == nm]
            if not hit: continue
            k = hit[0]
            wav = clip_samples(d)
            if not wav:
                print('  sfx no wav', k); continue
            for out in need[k]:
                if to_mp3(wav, out): done.add(k)
            print('sfx', k, 'from', b.name)
            have.pop(k, None)
            if not have: break
    for k in sorted(set(need) - done):
        print('  sfx NOT FOUND', k)
    print('SFX done', len(done), 'of', len(need))

def main():
    jobs = json.loads((Path(os.environ.get('TEMP', '.')) / 'sp-missing-audio/jobs.json').read_text(encoding='utf-8'))
    extract_sfx(jobs['missingSfx'])
    extract_voice(jobs['voiceJobs'])

if __name__ == '__main__':
    main()
