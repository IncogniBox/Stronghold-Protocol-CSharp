"""Export the outfit-specific battle fx prefabs crawled from the official client and register
the outfit skin records (mount points + fx suffix) into the local fx index.json."""
import json
import optparse
import os
import sys
import time
from pathlib import Path

APP = Path(r'D:\Stronghold-Protocol\上游\v0.4.2')
sys.path.insert(0, str(APP / 'tools' / 'local-extract'))
import fx  # noqa: E402

SCRATCH = Path(r'D:\Stronghold-Protocol\工作区\解包\stardust-outfits')
CRAWL = SCRATCH / 'outfit-fx-crawl.json'
AB = APP / 'public/assets/local'
IDX = AB / 'fx/index.json'
FX_MANIFEST = APP / 'data/local-fx.json'
MANIFEST = APP / 'data/local-assets.json'


def log(msg):
    print(msg, flush=True)


def main():
    args = sys.argv[1:]
    do_export = '--export' in args
    do_merge = '--merge' in args
    crawl = json.loads(CRAWL.read_text(encoding='utf-8'))
    outfits = crawl.get('outfits') or {}
    keys = crawl.get('keys') or []
    log(f'crawl: {len(outfits)} outfits, {len(keys)} keys, {len(crawl.get("errors") or {})} errors')
    if do_export and keys:
        ab_root = Path(os.environ.get('SP_AB_ROOT') or r'D:\Hypergryph\Hypergryph Launcher\games\Arknights\Arknights_Data\StreamingAssets\AB\Windows')
        t0 = time.time()
        n = fx.export_fx(ab_root, AB, MANIFEST, log, selection='keys', keys=keys, jobs=8,
                         root=APP, fx_manifest=FX_MANIFEST, texture_format='webp')
        log(f'export_fx wrote {n} files in {time.time() - t0:.1f}s')
    if do_merge:
        idx = json.loads(IDX.read_text(encoding='utf-8'))
        skins = idx.setdefault('skins', {})
        added = 0
        for stem, o in outfits.items():
            rec = o.get('record')
            if not rec:
                continue
            if not rec.get('points'):
                continue
            skins[stem] = rec
            added += 1
        IDX.write_text(json.dumps(idx, ensure_ascii=False, separators=(',', ':')), encoding='utf-8')
        prefabs = idx.get('prefabs') or {}
        missing = [k for k in keys if k not in prefabs]
        log(f'merged {added} outfit skin records into index.json; keys missing from index.prefabs: {len(missing)}')
        if missing:
            log('  missing sample: ' + ', '.join(missing[:20]))
        sys.stdout.flush()
        # update local-fx.json index prefabs count is written by export_fx; nothing else needed here
    sys.stdout.flush()
    os._exit(0)


if __name__ == '__main__':
    main()
