"""Crawl official outfit battle skins for the stardust roster's outfits.

For every official outfit (skin_table charSkins entry with '@') of an operator that has a
battle model (battleSkin.skinOrPrefabId != DefaultSkin), read the outfit's Character prefab
from the client's skinpack/<charId>.ab:
  - mount points (fx.skin_points, same as the defaultskin records)
  - the skin-specific effect prefab keys the prefab names (strings ending _<suffix>)
and write a JSON plan for the export step.
"""
import json
import os
import re
import sys
from pathlib import Path

APP = Path(r'D:\Stronghold-Protocol\上游\v0.4.2')
TOOLS = APP / 'tools' / 'local-extract'
sys.path.insert(0, str(TOOLS))
import bundle_paths  # noqa: E402
import fx  # noqa: E402
from bundles import client_bundles  # noqa: E402

AB = Path(os.environ.get('SP_AB_ROOT') or r'D:\Hypergryph\Hypergryph Launcher\games\Arknights\Arknights_Data\StreamingAssets\AB\Windows')
SKIN_TABLE = Path(r'D:\Stronghold-Protocol\工作区\解包\gamedata\skin_table.json')
OUT = Path(r'D:\Stronghold-Protocol\工作区\解包\stardust-outfits\outfit-fx-crawl.json')
ONLY = [a for a in sys.argv[1:] if not a.startswith('-')]


def stardust_chars():
    chess = json.loads((APP / 'data/versions/stardust-1/chess.json').read_text(encoding='utf-8'))
    out = set()
    for k, c in chess.items():
        if c and c.get('charId') and (k.endswith('_a') or k.endswith('_b')):
            out.add(c['charId'])
    return out


def safe_stem(prefab):
    return re.sub(r'[^A-Za-z0-9_]', '_', prefab)


def main():
    idx = json.loads((APP / 'public/assets/local/fx/index.json').read_text(encoding='utf-8'))
    table = json.loads(SKIN_TABLE.read_text(encoding='utf-8'))
    cache = json.loads((APP / '.cache/fx/effects.json').read_text(encoding='utf-8'))
    eff = {}
    for rel, rec in cache.items():
        for n in (rec.get('prefabs') or []):
            eff.setdefault(n.lower(), rel)
    chars = stardust_chars()
    if ONLY:
        chars = chars & set(ONLY)
    # outfits per operator, official order
    outfits = {}
    for sid, rec in table['charSkins'].items():
        if '@' not in sid or not isinstance(rec, dict):
            continue
        cid = rec.get('tmplId') or rec.get('charId')
        if cid not in chars:
            continue
        bs = (rec.get('battleSkin') or {}).get('skinOrPrefabId')
        if not bs or bs == 'DefaultSkin':
            continue
        outfits.setdefault(cid, []).append((sid, bs))

    result = {'outfits': {}, 'missing_bundle': [], 'errors': {}}
    total_keys = set()
    ctx = client_bundles(AB, log=lambda s: print(s, flush=True))
    root = ctx.__enter__()
    cabs = fx.scan_cabs(root)
    for cid in sorted(outfits):
        rel = f'skinpack/{cid}.ab'
        if bundle_paths.resolve(root, rel) is None:
            result['missing_bundle'].append(cid)
            continue
        env = fx.AssetEnv(root, cabs)
        try:
            env.load_rel(rel)
        except Exception as e:
            result['errors'][cid] = f'bundle: {e!r}'
            continue
        default_rec = idx['skins'].get(cid)
        if not default_rec:
            result['errors'][cid] = 'no default skin record'
            continue
        graphic = default_rec.get('graphic')
        try:
            prefab_ci = {k.lower(): k for k in env.prefabs(rel)}
        except Exception as e:
            result['errors'][cid] = f'prefabs: {e!r}'
            continue
        for sid, prefab in outfits[cid]:
            suffix = sid.split('@', 1)[1]
            actual = prefab_ci.get(prefab.lower())
            if not actual:
                result['errors'][sid] = 'prefab missing in skinpack'
                continue
            prefab = actual
            key = safe_stem(prefab)
            try:
                pts = fx.skin_points(env, rel, prefab, graphic)
                if not pts:
                    result['errors'][sid] = 'no points / prefab missing'
                    continue
                u = fx.parse_unit(env, rel, prefab, 'char')
                strings = u['_strings'] if u else set()
                low = sorted({s.lower() for s in strings if isinstance(s, str) and s.lower() in eff})
                suffixed = [k for k in low if k.endswith('_' + suffix.lower())]
                others = [k for k in low if not k.endswith('_' + suffix.lower())]
                rec = {'source': f'{rel} {prefab}', 'graphic': graphic, 'points': pts}
                if suffixed:
                    rec['fx'] = suffix
                result['outfits'][key] = {
                    'charId': cid, 'skinId': sid, 'suffix': suffix,
                    'record': rec, 'keys': suffixed, 'otherKeys': others,
                }
                total_keys.update(suffixed)
            except Exception as e:
                result['errors'][sid] = repr(e)
        del env
        print(f'{cid}: {len(outfits[cid])} outfits done', flush=True)
    result['keys'] = sorted(total_keys)
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(json.dumps(result, ensure_ascii=False, separators=(',', ':')), encoding='utf-8')
    print(f'outfits crawled {len(result["outfits"])}, keys {len(total_keys)}, errors {len(result["errors"])}', flush=True)
    sys.stdout.flush()
    os._exit(0)


if __name__ == '__main__':
    main()
