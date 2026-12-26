# tools/convert-fx-textures.py
#
# 把 local/fx/tex 里选定的 webp 转成同名 png（Unity 内置解码不支持 webp；资源包里没有 png 版本）。
# 只转 PortFxView 用到的通用贴图（smoke / circle / star / trail），不碰 6800 多张角色专用图。
#
# 用法：
#   python tools/convert-fx-textures.py                    # 默认集合（PortFxView 的通用图）
#   python tools/convert-fx-textures.py smoke_01 star_01   # 按前缀
#   python tools/convert-fx-textures.py --names fire_34 flow_110   # 精确名（官方特效 prefab 引用的 key）
#   python tools/convert-fx-textures.py --all              # 全部（跳过 half/；约 3950 张）
import sys
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
TEX = ROOT / "unity/Port/Assets/StreamingAssets/stronghold-assets/assets/local/fx/tex"

DEFAULT = ["smoke_01", "smoke_05", "circle_01", "star_01", "trail_01"]


def convert(hit: Path) -> bool:
    out = hit.with_suffix(".png")
    if out.exists():
        return True
    with Image.open(hit) as img:
        img.convert("RGBA").save(out)
    print("conv", hit.stem, "->", out.name, out.stat().st_size // 1024, "KB")
    return True


def main() -> int:
    args = sys.argv[1:]
    all_flag = "--all" in args
    names_flag = "--names" in args
    rest = [a for a in args if not a.startswith("--")]
    if not TEX.is_dir():
        print("missing", TEX, "(run tools/import-assets.ps1 first)")
        return 2
    files = sorted(f for f in TEX.rglob("*.webp") if f.parent == TEX)
    total = 0
    if all_flag:
        for f in files:
            if convert(f):
                total += 1
        print("converted", total, "of", len(files))
        return 0
    if names_flag:
        for name in rest:
            hit = next((f for f in files if f.stem == name), None) \
                or next((f for f in files if f.stem.startswith(name + "-")), None)
            if hit is None or not convert(hit):
                print("skip", name, "(no texture)")
                continue
            total += 1
        print("converted", total, "of", len(rest))
        return 0
    prefixes = rest or DEFAULT
    for prefix in prefixes:
        hit = next((f for f in files if f.name.startswith(prefix + "-")), None)
        if hit is None:
            print("skip", prefix, "(no texture)")
            continue
        if convert(hit):
            total += 1
    print("converted", total, "of", len(prefixes))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
